"""Download the official upstream repository and model, with HTTPS verification."""
from pathlib import Path
import urllib.request
import hashlib
import zipfile
import shutil

ROOT = Path(__file__).resolve().parent / 'aalto'
ROOT.mkdir(parents=True, exist_ok=True)
FILES = {
    'repo.zip': 'https://codeload.github.com/eloimoliner/denoising-historical-recordings/zip/refs/heads/master',
    'checkpoint.zip': 'https://github.com/eloimoliner/denoising-historical-recordings/releases/download/v0.0/checkpoint.zip',
}

for name, url in FILES.items():
    p = ROOT / name
    if not p.exists():
        temp = p.with_suffix(p.suffix + '.part')
        print('Downloading', name, flush=True)
        with urllib.request.urlopen(url, timeout=90) as response, temp.open('wb') as out:
            total = int(response.headers.get('Content-Length', 0))
            done = 0
            while True:
                block = response.read(1024 * 1024)
                if not block:
                    break
                out.write(block)
                done += len(block)
                if done // (20*1024*1024) != (done-len(block)) // (20*1024*1024):
                    print(f'{done/1e6:.1f} / {total/1e6:.1f} MB', flush=True)
            if total and done != total:
                raise IOError('Incomplete HTTPS download')
        temp.replace(p)
    print(name, p.stat().st_size, 'SHA256', hashlib.file_digest(p.open('rb'), 'sha256').hexdigest(), flush=True)

def extract(archive, destination):
    destination.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(archive) as z:
        for item in z.infolist():
            target = (destination / item.filename).resolve()
            if not target.is_relative_to(destination.resolve()):
                raise ValueError('Unexpected archive path')
        z.extractall(destination)

extract(ROOT / 'repo.zip', ROOT / 'source')
extract(ROOT / 'checkpoint.zip', ROOT / 'weights')
print('Downloaded and extracted official release', flush=True)
