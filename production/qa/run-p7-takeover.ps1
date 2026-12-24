param(
    [Parameter(Mandatory = $true)][string]$RunDirectory,
    [int]$Port = 18057
)
$ErrorActionPreference = 'Stop'
$p7Workspace = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$p7Executable = Join-Path $p7Workspace 'unity-game/Builds/NetworkLobby/MunchkinPC.exe'
$p7Run = [IO.Path]::GetFullPath($RunDirectory)
if (Test-Path -LiteralPath $p7Run) {
    if (@(Get-ChildItem -LiteralPath $p7Run -Force).Count -gt 0) { throw 'Use a fresh empty run directory.' }
}
New-Item -ItemType Directory -Force -Path $p7Run | Out-Null
if (Get-NetUDPEndpoint -LocalPort $Port -ErrorAction SilentlyContinue) { throw 'Test port is occupied.' }
$p7Processes = @()
try {
    foreach ($p7Role in @('host', 'client1', 'client2')) {
        $p7Log = Join-Path $p7Run ($p7Role + '.log')
        $p7Arguments = '--mpc-p7-takeover "' + $p7Run + '" --mpc-role ' + $p7Role +
            ' --mpc-port ' + $Port + ' -logFile "' + $p7Log + '"'
        $p7Processes += Start-Process -FilePath $p7Executable -ArgumentList $p7Arguments -WindowStyle Hidden -PassThru
        if ($p7Role -eq 'host') {
            $p7Startup = [Diagnostics.Stopwatch]::StartNew()
            while (-not (Get-NetUDPEndpoint -LocalPort $Port -ErrorAction SilentlyContinue)) {
                if ($p7Startup.Elapsed.TotalSeconds -gt 15) { throw 'Host startup timed out.' }
                Start-Sleep -Milliseconds 200
            }
        }
    }
    foreach ($p7Process in $p7Processes) {
        if (-not $p7Process.WaitForExit(180000)) { throw ('Takeover player timed out: ' + $p7Process.Id) }
        'pid=' + $p7Process.Id + ' exit=' + $p7Process.ExitCode
        if ($p7Process.ExitCode -ne 0) { throw 'Takeover player failed; inspect role logs.' }
    }
    foreach ($p7Result in Get-ChildItem -LiteralPath $p7Run -Filter '*.txt') {
        $p7Result.Name
        Get-Content -LiteralPath $p7Result.FullName
    }
}
finally {
    foreach ($p7Process in $p7Processes) {
        if (-not $p7Process.HasExited) { Stop-Process -Id $p7Process.Id -Force }
    }
}
