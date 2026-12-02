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
$paperTextures = Join-Path $PSScriptRoot 'resources\Paper'
$langSource = Join-Path $PSScriptRoot 'resources\lang'
$table = Join-Path $PSScriptRoot 'resources\packaging.tsv'
$templates = Join-Path $PSScriptRoot 'resources\grid-packing-templates.tsv'
if (!(Test-Path -LiteralPath $templates -PathType Leaf)) { throw "Missing template table: $templates" }
if (!(Test-Path -LiteralPath $paperTextures -PathType Container)) { throw "Missing paper textures: $paperTextures" }
if (!(Test-Path -LiteralPath $langSource -PathType Container)) { throw "Missing lang resources: $langSource" }
$zhBook = Join-Path $langSource 'zh-cn\workshop_guide.json'
$enBook = Join-Path $langSource 'en-us\workshop_guide.json'
if (!(Test-Path -LiteralPath $zhBook -PathType Leaf)) { throw "Missing zh-cn book: $zhBook" }
if (!(Test-Path -LiteralPath $enBook -PathType Leaf)) { throw "Missing en-us book: $enBook" }
$spriteFiles = @(
    'packaging_machine.png', 'yellow_crystal_slag.png', 'coffee.png', 'slag_recovery_chip.png', 'workshop_guide.png',
    'large_precursor_bottle.png', 'large_reducing_agent_bottle.png',
    'large_acid_bottle.png', 'large_base_bottle.png', 'large_lipobond_bottle.png'
) + @(
    foreach ($line in [IO.File]::ReadLines($table)) {
        if ([string]::IsNullOrWhiteSpace($line) -or $line.TrimStart().StartsWith('#')) { continue }
        $fields = $line.Split("`t")
        if ($fields.Length -lt 11 -or $fields.Length -gt 15) { throw "Expected 11 to 15 columns in packaging.tsv: $line" }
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
    'Assembly-CSharp.dll', 'Assembly-CSharp-firstpass.dll', '0Harmony.dll', 'Newtonsoft.Json.dll',
    'UnityEngine.InputLegacyModule.dll', 'UnityEngine.IMGUIModule.dll', 'UnityEngine.dll', 'UnityEngine.CoreModule.dll',
    'UnityEngine.UI.dll', 'UnityEngine.UIModule.dll', 'UnityEngine.TextRenderingModule.dll',
    'Unity.TextMeshPro.dll', 'Unity.Localization.dll', 'Unity.ResourceManager.dll')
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
    $outputPaper = Join-Path $output 'Textures\Paper'
    $outputBooks = Join-Path $output 'Books'
    $outputLang = Join-Path $output 'lang'
    New-Item -ItemType Directory -Path $outputTextures, $outputPaper, $outputBooks, $outputLang -Force | Out-Null
    [IO.File]::WriteAllBytes((Join-Path $output 'ArtisanWorkshop.dll'), $binary.ToArray())
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'manifest.xml') -Destination $output -Force
    Copy-Item -LiteralPath $table -Destination $output -Force
    Copy-Item -LiteralPath $templates -Destination $output -Force
    foreach ($sprite in $spriteFiles) {
        Copy-Item -LiteralPath (Join-Path $textures $sprite) -Destination $outputTextures -Force
    }
    if (Test-Path -LiteralPath $outputPaper) {
        Get-ChildItem -LiteralPath $outputPaper -Filter '*.png' -File | Remove-Item -Force
    }
    foreach ($paperFile in (Get-ChildItem -LiteralPath $paperTextures -Filter '*.png' -File)) {
        Copy-Item -LiteralPath $paperFile.FullName -Destination $outputPaper -Force
    }
    if (Test-Path -LiteralPath $outputLang) {
        Get-ChildItem -LiteralPath $outputLang -Force | Remove-Item -Recurse -Force
    }
    foreach ($langDir in (Get-ChildItem -LiteralPath $langSource -Directory | Sort-Object Name)) {
        $destDir = Join-Path $outputLang $langDir.Name
        New-Item -ItemType Directory -Path $destDir -Force | Out-Null
        foreach ($langFile in (Get-ChildItem -LiteralPath $langDir.FullName -File)) {
            if ($langFile.Extension -notin '.json', '.md') {
                throw "Unsupported file extension in lang resources: $($langFile.FullName)"
            }
            Copy-Item -LiteralPath $langFile.FullName -Destination $destDir -Force
        }
    }
    Copy-Item -LiteralPath $zhBook -Destination (Join-Path $outputBooks 'workshop_guide.json') -Force
} finally {
    $binary.Dispose()
}
Write-Output "Built: $output"
