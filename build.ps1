$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$csc = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wpf = Join-Path (Split-Path $csc) 'WPF'
if (!(Test-Path $csc)) { throw '.NET Framework 4.x C# compiler not found.' }
& $csc /nologo /target:winexe /platform:x64 /optimize+ /out:SesStudio_v7.exe /reference:System.Windows.Forms.dll /reference:System.Drawing.dll "/reference:$wpf\PresentationCore.dll" "/reference:$wpf\WindowsBase.dll" SesStudio.cs StudioEngine.cs SpectralAnalysis.cs RestorationSettings.cs MusicDsp.cs OfflineTests.cs ReviewWindows.cs LocalAiAdapter.cs StudioV7Layout.cs
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
