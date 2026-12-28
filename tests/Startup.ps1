# Launch only the newly built application on an isolated Windows runner.
$ErrorActionPreference = 'Stop'
$app = Start-Process -FilePath "$PSScriptRoot/../artifacts/PicoLink/PicoLink.exe" -PassThru
try {
    for ($i = 0; $i -lt 40; $i++) {
        Start-Sleep -Seconds 1
        $app.Refresh()
        if ($app.HasExited) { throw "PicoLink exited during startup ($($app.ExitCode))." }
        if ($app.MainWindowHandle -ne 0 -and $app.Responding -and $app.MainWindowTitle -like '*PicoLink*') { break }
    }
    Start-Sleep -Seconds 3
    $app.Refresh()
    if ($app.HasExited -or !$app.Responding -or $app.MainWindowHandle -eq 0) { throw 'No responsive application window.' }
    Write-Output "Responsive window $($app.MainWindowTitle)"
    Add-Type -AssemblyName UIAutomationTypes,UIAutomationClient
    $root = [System.Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
    $children = $root.FindAll([System.Windows.Automation.TreeScope]::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
    $names = @($children | ForEach-Object { $_.Current.Name } | Where-Object { $_ })
    Write-Output ($names -join ' | ')
    foreach ($name in 'Connect', 'Scan', 'Pico Info', 'Send') {
        if ($names -notcontains $name) { throw "Missing control $name" }
    }
} catch {
    Get-WinEvent -FilterHashtable @{LogName='Application'; StartTime=(Get-Date).AddMinutes(-2)} -ErrorAction SilentlyContinue |
        Where-Object { $_.Message -like '*PicoLink.exe*' } | Select-Object -First 3 -ExpandProperty Message
    throw
} finally {
    if (!$app.HasExited) {
        $null = $app.CloseMainWindow()
        if (!$app.WaitForExit(5000)) { $app.Kill() }
    }
}
