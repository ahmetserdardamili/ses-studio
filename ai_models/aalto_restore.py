"""Ses Studio adapter for the authors' MIT-licensed TensorFlow U-Net.

Loads the upstream architecture and released checkpoint, not a substitute model.
Processing is local and no network calls are made. The network predicts the
44.1 kHz channel mean; the correction is mixed back into both source channels.
"""
import argparse
import os
from pathlib import Path
import sys
import time

os.environ.setdefault('TF_CPP_MIN_LOG_LEVEL', '2')
os.environ.setdefault('CUDA_VISIBLE_DEVICES', '-1')  # native Windows TF 2.15 CPU

def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--input', required=True, type=Path)
    parser.add_argument('--output', required=True, type=Path)
    parser.add_argument('--strength', type=float, default=0.85)
    parser.add_argument('--offline', action='store_true')
    parser.add_argument('--chunk-seconds', type=float, default=5.0)
    args = parser.parse_args()
    if args.input.resolve() == args.output.resolve() or args.output.exists():
        raise ValueError('Use a new separate output path')
    if not 0 <= args.strength <= 1 or not 1 <= args.chunk_seconds <= 5:
        raise ValueError('Invalid processing options')
    root = Path(__file__).resolve().parent / 'aalto'
    repo = root / 'source' / 'denoising-historical-recordings-master'
    checkpoint = root / 'weights' / 'checkpoint'
    for needed in (repo / 'unet.py', Path(str(checkpoint) + '.index'), Path(str(checkpoint) + '.data-00000-of-00001')):
        if not needed.is_file():
            raise FileNotFoundError(needed)
    print('STATUS Loading Aalto two-stage U-Net', flush=True)
    import numpy as np
    import scipy.signal as sig
    import soundfile as sf
    import tensorflow as tf
    from omegaconf import OmegaConf

    tf.config.threading.set_intra_op_parallelism_threads(min(8, os.cpu_count() or 4))
    tf.config.threading.set_inter_op_parallelism_threads(2)
    sys.path.insert(0, str(repo))
    import unet
    config = OmegaConf.load(str(repo / 'conf' / 'conf.yaml'))
    model = unet.build_model_denoise(unet_args=config.unet)
    checkpoint_status = model.load_weights(str(checkpoint))
    checkpoint_status.assert_existing_objects_matched()
    checkpoint_status.expect_partial()  # checkpoint may also contain training-state tensors

    audio, rate = sf.read(str(args.input), dtype='float32', always_2d=True)
    if rate != 48000 or audio.shape[1] != 2:
        raise ValueError('Ses Studio adapter expects stereo 48 kHz PCM')
    if not np.isfinite(audio).all() or not len(audio):
        raise ValueError('Invalid audio')
    frames = len(audio)
    mono = audio.mean(axis=1, dtype=np.float32)
    low = sig.resample_poly(mono, 147, 160).astype(np.float32)
    window, hop = int(config.stft.win_size), int(config.stft.hop_size)
    chunk = int(44100 * args.chunk_seconds)
    overlap = min(4096, chunk//4)
    stride = chunk-overlap
    pad = overlap
    padded = np.pad(low, (pad, pad), mode='reflect' if len(low)>1 else 'edge')
    result = np.zeros_like(padded)
    weight = np.zeros_like(padded)
    hann = np.sin(np.linspace(0, np.pi/2, overlap, dtype=np.float32))**2
    count = max(1, (len(padded)-chunk+stride-1)//stride+1)
    starts = [i*stride for i in range(count)]
    inverse_win = tf.signal.inverse_stft_window_fn(hop, forward_window_fn=tf.signal.hamming_window)
    begin = time.monotonic()
    print(f'STATUS CPU inference: {count} chunks', flush=True)

    @tf.function(reduce_retracing=True)
    def infer(samples):
        stft = tf.signal.stft(samples, frame_length=window, frame_step=hop, window_fn=tf.signal.hamming_window, pad_end=True)
        features = tf.stack((tf.math.real(stft), tf.math.imag(stft)), axis=-1)[None, ...]
        estimate = model(features, training=False)[0][0]
        spectrum = tf.complex(estimate[..., 0], estimate[..., 1])
        return tf.signal.inverse_stft(spectrum, frame_length=window, frame_step=hop, window_fn=inverse_win)

    for i, start in enumerate(starts):
        n = min(chunk, len(padded)-start)
        if n <= 0:
            break
        segment = np.zeros(chunk, dtype=np.float32)
        segment[:n] = padded[start:start+n]
        clean = infer(tf.convert_to_tensor(segment)).numpy()[:n]
        if len(clean) != n or not np.isfinite(clean).all():
            raise RuntimeError('Invalid model output')
        w = np.ones(n, dtype=np.float32)
        if i:
            w[:min(overlap,n)] *= hann[:min(overlap,n)]
        if i+1 < len(starts):
            w[-overlap:] *= 1-hann
        result[start:start+n] += clean*w
        weight[start:start+n] += w
        print(f'PROGRESS {round(100*(i+1)/len(starts))}', flush=True)
    reconstructed = result[pad:pad+len(low)] / np.maximum(weight[pad:pad+len(low)], 1e-6)
    # Resample the predicted correction rather than the entire signal, preserving
    # untouched stereo difference and source frequencies above model Nyquist.
    correction = sig.resample_poly(reconstructed-low, 160, 147)[:frames]
    if len(correction) < frames:
        correction = np.pad(correction, (0, frames-len(correction)))
    corrected = audio + args.strength * correction[:, None]
    clipped = int(np.sum(np.abs(corrected) >= 1.0))
    sf.write(str(args.output), np.clip(corrected, -1, 32767/32768), rate, subtype='PCM_16')
    print(f'STATUS Complete: {frames} frames; {clipped} pre-quantization clips; {time.monotonic()-begin:.1f} s inference', flush=True)

if __name__ == '__main__':
    main()
