param(
    [string]$GamePath = 'D:\Program Files\Steam\steamapps\common\Probably Stolen',
    [string]$OutputPath = (Join-Path $PSScriptRoot 'dist\ArtisanWorkshop')
)
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Core') {
    $installed = Get-Command pwsh.exe -ErrorAction SilentlyContinue
    $pwsh = if ($installed) { $installed.Source } else {
        Join-Path ([Environment]::GetFolderPath('UserProfile')) '.cache\codex-runtimes\codex-primary-runtime\dependencies\native\powershell\pwsh.exe'
    }
    if (!(Test-Path -LiteralPath $pwsh)) { throw 'PowerShell 7 is required.' }
    & $pwsh -NoProfile -File $PSCommandPath -GamePath $GamePath -OutputPath $OutputPath
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
    return
}

$managed = Join-Path $GamePath 'Probably Stolen_Data\Managed'
$output = $OutputPath
$textures = Join-Path $PSScriptRoot 'resources\Textures'
$table = Join-Path $PSScriptRoot 'resources\packaging.tsv'
$templates = Join-Path $PSScriptRoot 'resources\grid-packing-templates.tsv'
if (!(Test-Path -LiteralPath $templates -PathType Leaf)) { throw "Missing template table: $templates" }
$spriteFiles = @('packaging_machine.png', 'yellow_crystal_slag.png', 'coffee.png', 'slag_recovery_chip.png') + @(
    foreach ($line in [IO.File]::ReadLines($table)) {
        if ([string]::IsNullOrWhiteSpace($line) -or $line.TrimStart().StartsWith('#')) { continue }
        $fields = $line.Split("`t")
        if ($fields.Length -lt 11 -or $fields.Length -gt 14) { throw "Expected 11 to 14 columns in packaging.tsv: $line" }
        if ($fields[8]) { $fields[8] + '.png' }
    }
)
$spriteFiles = $spriteFiles | Select-Object -Unique
foreach ($sprite in $spriteFiles) {
    if (!(Test-Path -LiteralPath (Join-Path $textures $sprite) -PathType Leaf)) {
        throw "Missing texture: $sprite"
    }
}

Add-Type -AssemblyName Microsoft.CodeAnalysis.CSharp
$references = [System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
$refs = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'netstandard.dll',
    'Assembly-CSharp.dll', 'Assembly-CSharp-firstpass.dll', '0Harmony.dll', 'UnityEngine.InputLegacyModule.dll',
    'UnityEngine.dll', 'UnityEngine.CoreModule.dll', 'UnityEngine.UI.dll',
    'UnityEngine.UIModule.dll', 'UnityEngine.TextRenderingModule.dll', 'Unity.TextMeshPro.dll',
    'Unity.Localization.dll', 'Unity.ResourceManager.dll')
foreach ($ref in $refs) {
    $references.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Join-Path $managed $ref)))
}

$trees = [System.Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
foreach ($source in (Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | Sort-Object Name)) {
    $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText(
        [IO.File]::ReadAllText($source.FullName), $null, $source.FullName, [Text.Encoding]::UTF8))
}
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new(
    [Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$options = $options.WithOptimizationLevel([Microsoft.CodeAnalysis.OptimizationLevel]::Release).WithDeterministic($true)
$compilation = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('ArtisanWorkshop', $trees, $references, $options)
$binary = [IO.MemoryStream]::new()
try {
    $result = $compilation.Emit($binary)
    $result.Diagnostics |
        Where-Object Severity -GE ([Microsoft.CodeAnalysis.DiagnosticSeverity]::Warning) |
        ForEach-Object ToString |
        Select-Object -Unique
    if (!$result.Success) { throw 'Compilation failed' }
    $outputTextures = Join-Path $output 'Textures\Items'
    New-Item -ItemType Directory -Path $outputTextures -Force | Out-Null
    [IO.File]::WriteAllBytes((Join-Path $output 'ArtisanWorkshop.dll'), $binary.ToArray())
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'manifest.xml') -Destination $output -Force
    Copy-Item -LiteralPath $table -Destination $output -Force
    Copy-Item -LiteralPath $templates -Destination $output -Force
    foreach ($sprite in $spriteFiles) {
        Copy-Item -LiteralPath (Join-Path $textures $sprite) -Destination $outputTextures -Force
    }
} finally {
    $binary.Dispose()
}
Write-Output "Built: $output"
