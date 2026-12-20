param(
    [Parameter(Mandatory=$true)][ValidateSet('aalto','sony')][string]$Model,
    [string]$Python='python'
)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
& $Python -c "import sys; assert sys.version_info[:2]==(3,11), 'Python 3.11 required'"
if ($LASTEXITCODE -ne 0) { throw 'Python 3.11 is required.' }
$root = Join-Path $PSScriptRoot "ai_models\$Model"
New-Item -ItemType Directory -Force -Path $root | Out-Null
& $Python -m venv (Join-Path $root 'venv')
if ($LASTEXITCODE -ne 0) { throw 'Virtual environment creation failed.' }
$py = Join-Path $root 'venv\Scripts\python.exe'
if ($Model -eq 'aalto') {
    & $py -m pip install --no-input 'tensorflow==2.15.1' 'numpy==1.26.4' 'scipy==1.11.4' 'soundfile==0.12.1' 'omegaconf==2.3.0'
    if ($LASTEXITCODE -ne 0) {throw 'Aalto dependencies failed.'}
} else {
    & (Join-Path $PSScriptRoot 'ai_models\install_sony_runtime.ps1')
    Set-Location $PSScriptRoot
}
& $py "ai_models\download_$Model.py"
if ($LASTEXITCODE -ne 0) { throw 'Model download failed.' }
& $py 'ai_models\verify_model.py' $Model
if ($LASTEXITCODE -ne 0) { throw 'Model verification failed.' }
Write-Host 'Model verified. Refresh model status inside Ses Studio.'
