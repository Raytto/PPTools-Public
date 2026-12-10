[CmdletBinding()]
param(
    [string]$FlowDirectory = "$env:LOCALAPPDATA\ppTools\Flow\FlowLauncher\app-2.1.4",
    [Parameter(Mandatory)][string]$EverythingSdkDll,
    [string]$CompilerPath,
    [switch]$Install
)
$ErrorActionPreference = 'Stop'
$flow = (Resolve-Path -LiteralPath $FlowDirectory).Path
$dll = (Resolve-Path -LiteralPath $EverythingSdkDll).Path
if (-not (Test-Path -LiteralPath "$flow\Flow.Launcher.Plugin.dll")) { throw 'Select the app-2.1.4 folder of Flow Launcher.' }
$out = Join-Path $PSScriptRoot '.dist'
New-Item -ItemType Directory -Force $out | Out-Null
if ($CompilerPath) {
    $compiler = (Resolve-Path -LiteralPath $CompilerPath).Path
    $refs = foreach ($file in Get-ChildItem -LiteralPath $flow -Filter '*.dll') {
        if ($file.Name -notmatch '^(System\.|netstandard\.|mscorlib\.|Presentation(Core|Framework)\.|WindowsBase\.|Flow\.Launcher\.Plugin\.)') { continue }
        try { $null = [Reflection.AssemblyName]::GetAssemblyName($file.FullName) } catch { continue }
        '/r:"' + $file.FullName + '"'
    }
    $response = @('/nologo','/target:library','/nostdlib+','/langversion:latest','/platform:x64',('/out:"' + $out + '\ppTools.dll"')) + $refs
    $response += Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object { '"' + $_.FullName + '"' }
    foreach ($view in 'PanelTheme.xaml','ManagerView.xaml') {
        $response += '/resource:"' + (Join-Path "$PSScriptRoot\src" $view) + '",' + $view
    }
    $rsp = Join-Path $out 'build.rsp'
    [IO.File]::WriteAllLines($rsp,[string[]]$response)
    dotnet $compiler "@$rsp"
} else {
    dotnet build "$PSScriptRoot\src\ppTools.csproj" -c Release "-p:FlowDir=$flow" -o $out
}
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
Copy-Item "$PSScriptRoot\src\plugin.json","$PSScriptRoot\src\icon.png" -Destination $out -Force
Copy-Item -LiteralPath $dll -Destination "$out\ppTools.Everything64.dll" -Force
if ($Install) {
    $target = Join-Path $flow 'UserData\Plugins\ppTools-0.1.0'
    if (Get-Process Flow.Launcher -ErrorAction SilentlyContinue | Where-Object Path -eq "$flow\Flow.Launcher.exe") { throw 'Exit this instance of Flow Launcher before installing.' }
    New-Item -ItemType Directory -Force $target | Out-Null
    foreach ($name in 'ppTools.dll','ppTools.Everything64.dll','plugin.json','icon.png') {
        Copy-Item -LiteralPath (Join-Path $out $name) -Destination (Join-Path $target $name) -Force
    }
    $calculatorDir = Join-Path $flow 'UserData\Settings\Plugins\Flow.Launcher.Plugin.Calculator'
    $settingsPath = Join-Path $calculatorDir 'Settings.json'
    $settings = if (Test-Path -LiteralPath $settingsPath) {
        Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
    } else {
        [pscustomobject]@{}
    }
    if ($settings -isnot [pscustomobject]) { throw "Expected a JSON object in $settingsPath" }
    if ($settings.UseThousandsSeparator -isnot [bool] -or $settings.UseThousandsSeparator) {
        $settings | Add-Member -NotePropertyName UseThousandsSeparator -NotePropertyValue $false -Force
        New-Item -ItemType Directory -Force $calculatorDir | Out-Null
        $tempPath = Join-Path $calculatorDir ([IO.Path]::GetRandomFileName())
        try {
            [IO.File]::WriteAllText($tempPath, ($settings | ConvertTo-Json -Depth 100))
            if ([IO.File]::Exists($settingsPath)) {
                [IO.File]::Replace($tempPath, $settingsPath, [System.Management.Automation.Language.NullString]::Value)
            } else {
                [IO.File]::Move($tempPath, $settingsPath)
            }
        } finally {
            [IO.File]::Delete($tempPath)
        }
    }
    Write-Output $target
}
