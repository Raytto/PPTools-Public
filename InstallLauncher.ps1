[CmdletBinding()]
param([switch]$StartAtLogin)
$ErrorActionPreference = 'Stop'
$dir = Join-Path $env:LOCALAPPDATA 'ppTools'
if (-not (Test-Path "$dir\Flow\FlowLauncher\Flow.Launcher.exe")) { throw 'Install the Flow Launcher portable host inside %LOCALAPPDATA%\ppTools\Flow\FlowLauncher first.' }
$csc = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$exe = Join-Path $dir 'ppTools.exe'
& $csc /nologo /target:winexe /platform:x64 /codepage:65001 /r:System.Windows.Forms.dll "/win32icon:$PSScriptRoot\launcher\ppTools.ico" "/out:$exe" "$PSScriptRoot\launcher\Program.cs"
if ($LASTEXITCODE -ne 0) { throw 'Could not build ppTools.exe.' }
$shell = New-Object -ComObject WScript.Shell
foreach ($folder in @([Environment]::GetFolderPath('DesktopDirectory'),[Environment]::GetFolderPath('Programs'))) {
    $linkPath = Join-Path $folder 'ppTools.lnk'
    $link = $shell.CreateShortcut($linkPath)
    $link.TargetPath = $exe
    $link.WorkingDirectory = $dir
    $link.IconLocation = "$exe,0"
    $link.Description = 'ppTools · Alt + Space'
    $link.Save()
    $readback = $shell.CreateShortcut($linkPath)
    if ($readback.TargetPath -ne $exe -or $readback.IconLocation -notlike '*ppTools.exe,0') { throw "Shortcut validation failed: $linkPath" }
    Write-Output $linkPath
}
if ($StartAtLogin) {
    Set-ItemProperty -LiteralPath 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name 'ppTools' -Value ('"' + $exe + '" --background')
}
