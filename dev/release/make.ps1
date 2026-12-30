param([string]$Version="0.1.3")
$ErrorActionPreference="Stop"
Set-Location -LiteralPath (Split-Path -Parent (Split-Path -Parent $PSScriptRoot))
if($Version -notmatch '^\d+\.\d+\.\d+$'){throw "Expected three version numbers"}
$work="build\distribution"
New-Item -ItemType Directory -Force $work,release|Out-Null
if(!(Test-Path "$work\toolchain.zip")){
    python -B dev/release/package.py tools
    if($LASTEXITCODE){throw 'Tool chain missing'}
}
$vs="C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe"
$cs=& $vs -latest -products '*' -find 'MSBuild\**\Bin\Roslyn\csc.exe'|Select-Object -First 1
$argsCommon=@('/nologo','/target:winexe','/platform:x64','/optimize+','/deterministic','/langversion:latest','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.IO.Compression.dll','/r:System.Net.Http.dll')
$pin='dev\release\TC3Public.cs'
Set-Content "$work\version.txt" -Encoding ASCII -Value $Version
Set-Content "$work\version.cs" -Encoding ASCII -Value ('[assembly:System.Reflection.AssemblyVersion("'+$Version+'.0")]')
Copy-Item dev/release/Readme.txt "$work\TC3 Readme.txt" -Force
& ./dev/launcher.ps1 -Distribution
& $cs @argsCommon "/out:$work\TC3 Updates.exe" dev/release/Channel.cs dev/release/Updates.cs $pin "$work\version.cs"
if($LASTEXITCODE){throw 'Updater failed'}
python -B dev/release/package.py pack
if($LASTEXITCODE){throw 'Payload failed'}
$setup="Time-Crisis-3-Windows-Setup.exe"
& $cs @argsCommon "/out:release\$setup" "/resource:$work\payload.zip,payload" dev/release/Setup.cs "$work\version.cs"
if($LASTEXITCODE){throw 'Setup failed'}
$digest=[Security.Cryptography.SHA256]::Create()
$stream=[IO.File]::OpenRead((Resolve-Path "release\$setup").Path)
try{$sha=[BitConverter]::ToString($digest.ComputeHash($stream)).Replace('-','').ToLowerInvariant()}
finally{$stream.Dispose();$digest.Dispose()}
Set-Content "release\$setup.sha256" -Encoding ASCII -Value "$sha  $setup"
Copy-Item dev/release/Readme.txt "release\Readme.txt" -Force

Write-Output "TC3 $Version  $sha"
