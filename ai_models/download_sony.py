"""Fetch the public upstream research artifacts; no training data."""
from pathlib import Path
import urllib.request as url
import hashlib
import zipfile

base=Path(__file__).resolve().parent/'sony'
base.mkdir(exist_ok=True)
codec=base/'same_l'; codec.mkdir(exist_ok=True)
files=[(base/'repo.zip','https://codeload.github.com/SonyResearch/historical_music_restoration/zip/refs/heads/main',None),
       (base/'samecfm_40m_fos.pt','https://github.com/SonyResearch/historical_music_restoration/releases/download/v1.0.0/samecfm_40m_fos.pt', '2b13d250a66e3c640a52d3b5969951fd6d7a1336b5b5bd97770b28c5707f7ae3'),
       (base/'stable_audio_3.zip','https://codeload.github.com/Stability-AI/stable-audio-3/zip/refs/heads/main',None),
       (codec/'LICENSE.md','https://huggingface.co/stabilityai/SAME-L/resolve/main/LICENSE.md',None),
       (codec/'model_config.json','https://huggingface.co/stabilityai/SAME-L/resolve/main/model_config.json',None),
       (codec/'model.safetensors','https://huggingface.co/stabilityai/SAME-L/resolve/main/model.safetensors',None)]
for target,address,checksum in files:
    if not target.exists():
        print('Downloading',target.name,flush=True)
        part=target.with_suffix(target.suffix+'.part')
        with url.urlopen(address,timeout=120) as r, part.open('wb') as out:
            total=int(r.headers.get('Content-Length',0)); got=0
            while True:
                b=r.read(2*1024*1024)
                if not b: break
                got+=len(b);out.write(b)
                if got//(100*1024*1024)!=(got-len(b))//(100*1024*1024):print(f'{target.name}: {got/1e6:.0f} / {total/1e6:.0f} MB',flush=True)
            if total and got!=total: raise IOError('Incomplete model file')
        part.replace(target)
    with target.open('rb') as f: digest=hashlib.file_digest(f,'sha256').hexdigest()
    if checksum and digest!=checksum: raise ValueError('Sony published checksum mismatch')
    print(target.name,target.stat().st_size,digest,flush=True)
with zipfile.ZipFile(base/'stable_audio_3.zip') as z:
    dest=base/'stable_audio_source';dest.mkdir(exist_ok=True)
    if not all((dest/i.filename).resolve().is_relative_to(dest.resolve()) for i in z.infolist()):raise ValueError('Unsafe archive path')
    z.extractall(dest)

with zipfile.ZipFile(base/'repo.zip') as z:
    dest=base/'source';dest.mkdir(exist_ok=True)
    if not all((dest/i.filename).resolve().is_relative_to(dest.resolve()) for i in z.infolist()):raise ValueError('Unsafe archive path')
    z.extractall(dest)
