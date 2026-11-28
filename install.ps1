# Builds claudeshot.exe with the C# compiler built into Windows, adds it to startup and starts it.
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$exe = Join-Path $PSScriptRoot 'claudeshot.exe'

Get-Process claudeshot -ErrorAction SilentlyContinue | Stop-Process
& $csc /nologo /codepage:65001 /target:winexe /out:$exe /win32icon:"$PSScriptRoot\claudeshot.ico" /resource:"$PSScriptRoot\claudeshot.ico",claudeshot.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll (Join-Path $PSScriptRoot 'claudeshot.cs')
if ($LASTEXITCODE) { throw 'Build failed' }

$lnk = Join-Path ([Environment]::GetFolderPath('Startup')) 'claudeshot.lnk'
$s = (New-Object -ComObject WScript.Shell).CreateShortcut($lnk)
$s.TargetPath = $exe
$s.WorkingDirectory = $PSScriptRoot
$s.Save()

Start-Process $exe
Write-Host "claudeshot pornit si adaugat la startup ($lnk)"
