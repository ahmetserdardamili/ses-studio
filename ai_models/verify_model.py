"""Generate a synthetic stereo test; verify real model output before enabling UI."""
import math, random, struct, subprocess, sys, tempfile, wave
from pathlib import Path
model=sys.argv[1]
if model not in ('aalto','sony'):
    raise ValueError('Unknown model')
root=Path(__file__).resolve().parent
marker=root/model/'verified.txt'
# An existing marker should not survive a failed re-verification.
if marker.exists():
    marker.unlink()
rate=48000
frames=rate*3
random.seed(2026)
with tempfile.TemporaryDirectory() as d:
    a,b=Path(d)/'input.wav',Path(d)/'output.wav'
    with wave.open(str(a),'wb') as w:
        w.setparams((2,2,rate,frames,'NONE','not compressed'))
        data=bytearray()
        for i in range(frames):
            t=i/rate
            val=int(5000*math.sin(2*math.pi*440*t)+1500*math.sin(2*math.pi*880*t)+random.randint(-100,100))
            data.extend(struct.pack('<hh',val,val))
        w.writeframes(data)
    subprocess.run([sys.executable,str(root/f'{model}_restore.py'),'--input',str(a),'--output',str(b),'--strength','.65','--offline'],check=True)
    with wave.open(str(b),'rb') as w:
        assert (w.getnchannels(),w.getsampwidth(),w.getframerate(),w.getnframes())==(2,2,rate,frames)
        output=w.readframes(frames)
        assert output!=bytes(len(output)) and output!=bytes(data)
marker.write_text('Local synthetic inference verified: 3 s, stereo PCM16 48kHz.\n',encoding='utf-8')
print('Verified:',model)
