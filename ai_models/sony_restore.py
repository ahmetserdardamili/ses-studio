"""Local Sony Research SAMECFM-40M + Stability AI SAME-L inference adapter.
Requires upstream checkpoint, source and locally installed CUDA runtime.
A verified marker is created only after an actual output is tested.
"""
import argparse, os, sys, json, time, math
from pathlib import Path
os.environ["HF_HUB_OFFLINE"]="1"
os.environ["TRANSFORMERS_OFFLINE"]="1"
os.environ["HF_HUB_DISABLE_TELEMETRY"]="1"
os.environ["TOKENIZERS_PARALLELISM"]="false"

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--input", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--strength", type=float, default=.65)
    parser.add_argument("--chunk-sec", type=float, default=5)
    parser.add_argument("--offline", action="store_true")
    args=parser.parse_args()
    if not 0<=args.strength<=1 or not 2<=args.chunk_sec<=15:
        raise ValueError("Invalid mix or chunk length")
    root=Path(__file__).resolve().parent/"sony"
    repo=root/"source"/"historical_music_restoration-main"
    sa=root/"stable_audio_source"/"stable-audio-3-main"
    codec=root/"same_l"
    sys.path[:0]=[str(root/"deps"), str(repo), str(sa)]
    import numpy as np
    import soundfile as sf
    import scipy.signal as sig
    import torch
    import logging
    logging.getLogger("torch._dynamo").setLevel(logging.ERROR)
    if not torch.cuda.is_available():
        raise RuntimeError("Verified CUDA GPU required for this engine")
    torch.manual_seed(2026)
    torch.cuda.manual_seed_all(2026)
    device=torch.device("cuda")
    print("STATUS Loading local SAME-L and Sony CFM models on "+torch.cuda.get_device_name(0), flush=True)
    from stable_audio_3 import AutoencoderModel
    from stable_audio_3.loading_utils import load_autoencoder
    # Use the upstream local loader directly instead of triggering network access.
    def local_pretrained(name, device=None):
        if name!="same-l":
            raise ValueError("Only locally staged SAME-L is supported")
        cfg=codec/"model_config.json"
        weights=codec/"model.safetensors"
        rate=json.loads(cfg.read_text(encoding="utf-8"))["sample_rate"]
        model=load_autoencoder(str(cfg),str(weights),device="cpu")
        model.eval().requires_grad_(False)
        target=torch.device("cuda")
        model=model.to(target)
        return AutoencoderModel(model,rate,target)
    AutoencoderModel.from_pretrained=staticmethod(local_pretrained)
    from restor.inference import Inferencer
    with torch.inference_mode(), torch.autocast("cuda",dtype=torch.float16):
        infer=Inferencer(str(root/"samecfm_40m_fos.pt"),device=device)
    rate=infer.sample_rate
    if rate!=44100:
        raise ValueError("Unexpected model rate")
    audio,sr=sf.read(str(args.input),dtype="float32",always_2d=True)
    if sr!=48000 or len(audio)==0:
        raise ValueError("Expected nonempty 48 kHz PCM")
    frames=len(audio)
    mono=sig.resample_poly(audio.mean(axis=1),147,160).astype(np.float32)
    hop=infer.codec.hop_length
    chunk=math.ceil(args.chunk_sec*rate/hop)*hop
    overlap=max(hop,chunk//4//hop*hop)
    step=chunk-overlap
    # Overlap-add with normalized weights. Use the same correction on all source
    # channels; preserve the original stereo side signal; retain exact length.
    padded=np.pad(mono,(overlap,overlap),mode="reflect" if len(mono)>1 else "edge")
    out=np.zeros_like(padded); weight=np.zeros_like(padded)
    fade=np.sin(np.linspace(0,np.pi/2,overlap,dtype=np.float32))**2
    starts=[i*step for i in range(max(1,math.ceil(max(0,len(padded)-chunk)/step)+1))]
    begin=time.monotonic()
    with torch.inference_mode():
        for i,start in enumerate(starts):
            n=min(chunk,len(padded)-start)
            segment=np.zeros(chunk,np.float32); segment[:n]=padded[start:start+n]
            with torch.autocast("cuda",dtype=torch.float16):
                pred=infer.denoise_tensor(torch.from_numpy(segment)[None,None].to(device))
            clean=pred.detach().float().cpu().numpy().reshape(-1)[:n]
            if len(clean)!=n or not np.isfinite(clean).all():
                raise RuntimeError("Invalid Sony output")
            w=np.ones(n,np.float32)
            if i: w[:min(n,overlap)]*=fade[:min(n,overlap)]
            if i+1<len(starts): w[-overlap:]*=1-fade
            out[start:start+n]+=clean*w; weight[start:start+n]+=w
            print(f"PROGRESS {round(100*(i+1)/len(starts))}",flush=True)
    restored=out[overlap:overlap+len(mono)]/np.maximum(weight[overlap:overlap+len(mono)],1e-6)
    delta=sig.resample_poly(restored-mono,160,147)[:frames]
    if len(delta)<frames: delta=np.pad(delta,(0,frames-len(delta)))
    corrected=audio+args.strength*delta[:,None]
    clips=int(np.sum(np.abs(corrected)>=1))
    sf.write(str(args.output),np.clip(corrected,-1,32767/32768),sr,subtype="PCM_16")
    print(f"STATUS Complete: {frames} frames; {clips} clips; {time.monotonic()-begin:.1f} sec",flush=True)

if __name__=="__main__":
    main()
