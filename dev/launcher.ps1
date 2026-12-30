param([switch]$TestBuild,[switch]$Distribution)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
$vs="C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe"
$cs=& $vs -latest -products '*' -find 'MSBuild\**\Bin\Roslyn\csc.exe'|Select-Object -First 1
if(!$cs){throw 'Visual Studio Build Tools with Roslyn required'}
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs='WindowsBase','PresentationCore','PresentationFramework'|ForEach-Object{"/r:$fx\WPF\$_.dll"}
$output=if($TestBuild){'tc3-launcher-test.exe'}else{'Play Time Crisis 3.exe'}
if($Distribution){$output="build\distribution\Play Time Crisis 3.exe"}
& $cs /nologo /target:winexe /platform:x64 /optimize+ /deterministic /langversion:latest /codepage:65001 "/out:$output" /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll $refs dev\Launcher.cs dev\Home.cs dev\CabinetPair.cs dev\LinkPanel.cs dev\Profiles.cs dev\Arcade.cs
if($LASTEXITCODE){throw 'TC3 launcher compilation failed'}
