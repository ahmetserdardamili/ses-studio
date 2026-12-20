# Run from the existing Ses Studio project folder, after downloading model files.
# This script does not modify existing system Python or the Aalto environment.
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot
$py = Join-Path $PSScriptRoot 'sony\venv\Scripts\python.exe'
if (!(Test-Path -LiteralPath $py)) {
    throw 'Create ai_models/sony/venv using Python 3.11 first.'
}
& $py -m pip install --no-input 'torch==2.7.1' 'torchaudio==2.7.1' --index-url https://download.pytorch.org/whl/cu126
if ($LASTEXITCODE -ne 0) { throw 'CUDA package install failed.' }
& $py -m pip install --no-input --target sony\deps 'numpy>=2.2.6' scipy 'soundfile>=0.13.1' pyyaml 'einops>=0.8.2' 'einops-exts>=0.0.4' 'packaging>=26.0' 'safetensors>=0.7.0' 'tqdm>=4.67.3' 'huggingface-hub>=1.7.1' 'transformers>=5.8.0'
if ($LASTEXITCODE -ne 0) { throw 'Model dependency install failed.' }
& $py -m pip install --no-input --no-deps --target sony\deps auraloss
if ($LASTEXITCODE -ne 0) { throw 'auraloss install failed.' }
& $py -c "import torch; print(torch.__version__); assert torch.cuda.is_available(); print(torch.cuda.get_device_name(0))"
if ($LASTEXITCODE -ne 0) { throw 'CUDA is unavailable.' }
Write-Host 'Runtime installed. Test the actual model before creating verified.txt.'
