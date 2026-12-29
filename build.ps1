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
$manifestPath = Join-Path $PSScriptRoot 'manifest.xml'
$version = ([xml]([IO.File]::ReadAllText($manifestPath))).Manifest.ModVersion

function Read-Changelog([string]$Path, [string]$LogVersion) {
    $sections = [IO.File]::ReadAllText($Path).Trim() -csplit '(?m)^\[h2\]English\[/h2\][ \t]*\r?$', 2
    $heading = "[h2]$LogVersion[/h2]"
    if ($sections.Count -ne 2 -or ($sections[0] -split '\r?\n', 2)[0] -cne $heading -or
        [string]::IsNullOrWhiteSpace($sections[1])) {
        throw "Expected a changelog for version $LogVersion with an English section in $Path."
    }
    [PSCustomObject]@{
        'zh-cn' = $sections[0].Trim()
        'en-us' = $heading + [Environment]::NewLine + $sections[1].Trim()
    }
}

$changelogs = @(
    Read-Changelog (Join-Path $PSScriptRoot '更新日志.txt') $version
    $historyPath = Join-Path $PSScriptRoot 'resources\changelog'
    foreach ($entry in Get-ChildItem -LiteralPath $historyPath -Filter '*.txt' -File |
        Sort-Object { [version]$_.BaseName } -Descending) {
        if ([version]$entry.BaseName -ge [version]$version) {
            throw "Historical changelog $($entry.Name) must precede version $version."
        }
        Read-Changelog $entry.FullName $entry.BaseName
    }
)
if (!(Test-Path -LiteralPath $templates -PathType Leaf)) { throw "Missing template table: $templates" }
if (!(Test-Path -LiteralPath $paperTextures -PathType Container)) { throw "Missing paper textures: $paperTextures" }
if (!(Test-Path -LiteralPath $langSource -PathType Container)) { throw "Missing lang resources: $langSource" }
$zhBook = Join-Path $langSource 'zh-cn\workshop_guide.json'
$enBook = Join-Path $langSource 'en-us\workshop_guide.json'
if (!(Test-Path -LiteralPath $zhBook -PathType Leaf)) { throw "Missing zh-cn book: $zhBook" }
if (!(Test-Path -LiteralPath $enBook -PathType Leaf)) { throw "Missing en-us book: $enBook" }
$locales = @('zh-cn', 'en-us', 'fr', 'de', 'ja', 'pl', 'ru', 'es', 'ptbr')
$translationGroups = @('ui.json', 'items.json', 'packs.json', 'settings.json', 'guide.json')
$nativeTables = @{}
foreach ($locale in $locales) {
    $keys = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $rows = foreach ($group in $translationGroups) {
        $source = Join-Path $langSource (Join-Path $locale $group)
        $translations = [IO.File]::ReadAllText($source) | ConvertFrom-Json
        foreach ($entry in $translations.strings) {
            $key = $entry.key
            $text = $entry.text
            if ($key -cnotmatch '^[A-Za-z0-9_.-]+$' -or !$keys.Add($key) -or
                [string]::IsNullOrEmpty($text) -or $text.Contains("`r") -or $text.Contains('\n')) {
                throw "Invalid or duplicate native localization entry in ${source}: $key"
            }
            # The game's loader splits each row at its first comma and decodes literal \n.
            $escaped = $text.Replace('"', '""').Replace("`n", '\n')
            '{0},"{1}"' -f $key, $escaped
        }
    }
    $nativeLocale = if ($locale -eq 'en-us') { 'en' } elseif ($locale -eq 'ptbr') { 'ptBR' } else { $locale }
    $nativeTables[$nativeLocale] = [string[]]$rows
}
$spriteFiles = @(
    'water_ration_pure.png', 'water_ration_high.png', 'water_ration_base.png', 'water_ration_ghost.png', 'water_ration_rust.png', 'water_ration_gutter.png',
    'packaging_machine.png', 'yellow_crystal_slag.png', 'coffee.png', 'slag_recovery_chip.png', 'workshop_guide.png',
    'large_precursor_bottle.png', 'large_reducing_agent_bottle.png',
    'large_sulfur_bottle.png', 'large_catalytic_culture_bottle.png', 'large_saltpeter_bottle.png',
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

# Width and height from a PNG header (big-endian at bytes 16 and 20).
function Get-PngSize([string]$Path) {
    $bytes = [IO.File]::ReadAllBytes($Path)
    $width = [int]$bytes[16] * 16777216 + [int]$bytes[17] * 65536 + [int]$bytes[18] * 256 + [int]$bytes[19]
    $height = [int]$bytes[20] * 16777216 + [int]$bytes[21] * 65536 + [int]$bytes[22] * 256 + [int]$bytes[23]
    "${width}x${height}"
}

# A pack's fill pictures: <sprite>_fill0.png for the empty pack and <sprite>_fill1.png to _fill99.png, emptier
# first, for the pack in between, as many as the artist has drawn. The pack takes its shape from the full
# picture's size, so each must have that size.
$fillFiles = @(
    foreach ($texture in (Get-ChildItem -LiteralPath $textures -Filter '*_fill*.png' -File)) {
        if ($texture.Name -cnotmatch '^(.+)_fill(\d+)\.png$') { continue }
        $sprite = $Matches[1] + '.png'
        if ($Matches[2] -cnotmatch '^(0|[1-9]\d?)$') {
            throw "Fill picture $($texture.Name): the level is a number from 0 to 99, without leading zeros."
        }
        if ($spriteFiles -notcontains $sprite) { throw "Fill picture $($texture.Name) belongs to no pack picture." }
        $size = Get-PngSize $texture.FullName
        $fullSize = Get-PngSize (Join-Path $textures $sprite)
        if ($size -ne $fullSize) { throw "Fill picture $($texture.Name) is $size, but $sprite is $fullSize." }
        $texture.Name
    }
)
$spriteFiles = @($spriteFiles) + $fillFiles

Add-Type -AssemblyName Microsoft.CodeAnalysis.CSharp
$references = [System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
$refs = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'netstandard.dll',
    'Assembly-CSharp.dll', 'Assembly-CSharp-firstpass.dll', '0Harmony.dll', 'Newtonsoft.Json.dll',
    'UnityEngine.InputLegacyModule.dll', 'UnityEngine.IMGUIModule.dll', 'UnityEngine.dll', 'UnityEngine.CoreModule.dll',
    'UnityEngine.UI.dll', 'UnityEngine.UIModule.dll', 'UnityEngine.AudioModule.dll', 'UnityEngine.TextRenderingModule.dll',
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
    $outputLocalization = Join-Path $output 'Localization'
    $outputChangelog = Join-Path $output 'changelog'
    New-Item -ItemType Directory -Path $outputTextures, $outputPaper, $outputBooks, $outputLang, $outputLocalization -Force | Out-Null
    New-Item -ItemType Directory -Path $outputChangelog -Force | Out-Null
    [IO.File]::WriteAllBytes((Join-Path $output 'ArtisanWorkshop.dll'), $binary.ToArray())
    Copy-Item -LiteralPath $manifestPath -Destination $output -Force
    foreach ($locale in 'zh-cn', 'en-us') {
        $localized = ($changelogs | ForEach-Object { $_.$locale }) -join ([Environment]::NewLine * 2)
        $plain = $localized -creplace '(?m)^\[/?list\][ \t]*(?:\r?\n|\z)', ''
        $plain = $plain -creplace '(?m)^\[h[23]\](.*?)\[/h[23]\][ \t]*(?=\r?$)', '$1'
        $plain = $plain -creplace '(?m)^\[\*\]', '• '
        [IO.File]::WriteAllText((Join-Path $outputChangelog ($locale + '.txt')),
            $plain.Trim(), [Text.UTF8Encoding]::new($false))
    }
    Copy-Item -LiteralPath $table -Destination $output -Force
    Copy-Item -LiteralPath $templates -Destination $output -Force
    foreach ($sprite in $spriteFiles) {
        Copy-Item -LiteralPath (Join-Path $textures $sprite) -Destination $outputTextures -Force
    }
    # The game discovers levels from the output directory. Retired levels would
    # otherwise change the fill thresholds even after rebuilding the mod.
    foreach ($old in (Get-ChildItem -LiteralPath $outputTextures -Filter '*_fill*.png' -File)) {
        if ($old.Name -cmatch '^(.+)_fill(?:0|[1-9][0-9]?)\.png$' -and
            $spriteFiles -contains ($Matches[1] + '.png') -and $spriteFiles -notcontains $old.Name) {
            Remove-Item -LiteralPath $old.FullName -Force
        }
    }
    foreach ($texture in (Get-ChildItem -LiteralPath $textures -Filter 'withdraw_*.png' -File)) {
        Copy-Item -LiteralPath $texture.FullName -Destination (Join-Path $output 'Textures') -Force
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
    foreach ($locale in $locales) {
        $destDir = Join-Path $outputLang $locale
        New-Item -ItemType Directory -Path $destDir -Force | Out-Null
        $guide = Join-Path $langSource (Join-Path $locale 'workshop_guide.json')
        Copy-Item -LiteralPath $guide -Destination $destDir -Force
    }
    Copy-Item -LiteralPath (Join-Path $langSource 'template') -Destination $outputLang -Recurse -Force
    foreach ($nativeLocale in $nativeTables.Keys) {
        $csv = Join-Path $outputLocalization ($nativeLocale + '.csv')
        [IO.File]::WriteAllLines($csv, $nativeTables[$nativeLocale], [Text.UTF8Encoding]::new($false))
    }
    Copy-Item -LiteralPath $zhBook -Destination (Join-Path $outputBooks 'workshop_guide.json') -Force
} finally {
    $binary.Dispose()
}
Write-Output "Built: $output"
