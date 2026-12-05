param(
    [Parameter(Mandatory)]
    [string]$GamePath,
    [string]$PythonPath
)

$ErrorActionPreference = 'Stop'
if (!$PythonPath) {
    $profilePath = [Environment]::GetFolderPath('UserProfile')
    $PythonPath = @(
        (Join-Path $profilePath '.cache\codex-runtimes\codex-primary-runtime\dependencies\python\python.exe')
        (Join-Path $profilePath '.dsh\dsh-runtimes\dsh-primary-runtime\dependencies\python\python.exe')
    ) | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    if (!$PythonPath) { $PythonPath = 'python.exe' }
}
$assets = Join-Path $GamePath 'Probably Stolen_Data\resources.assets'
& $PythonPath -B (Join-Path $PSScriptRoot 'test_release_inputs.py') --assets $assets
if ($LASTEXITCODE -ne 0) { throw "Artisan Workshop release input checks failed (Python exit $LASTEXITCODE)." }
& (Join-Path $PSScriptRoot 'Test-NativeAnchors.ps1') -ManagedPath (Join-Path $GamePath 'Probably Stolen_Data\Managed')
