$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet publish src/PicoLink/PicoLink.csproj -c Release -f net10.0-windows10.0.19041.0 -p:RuntimeIdentifierOverride=win-x64 -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true --self-contained true -o artifacts/PicoLink
    if ($LASTEXITCODE -ne 0) { throw 'Publishing PicoLink failed.' }
    foreach ($file in 'PicoLink.exe', 'Resources/picolink.ico', 'Resources/picolink.png', 'coreclr.dll', 'Microsoft.UI.Xaml.dll') {
        if (!(Test-Path "artifacts/PicoLink/$file")) { throw "Missing $file" }
    }
} finally {
    Pop-Location
}
