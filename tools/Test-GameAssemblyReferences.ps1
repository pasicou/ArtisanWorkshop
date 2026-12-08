param(
    [Parameter(Mandatory)][string]$GamePath,
    [Parameter(Mandatory)][string]$ModDll
)

$ErrorActionPreference = 'Stop'
$managed = (Resolve-Path -LiteralPath (Join-Path $GamePath 'Probably Stolen_Data/Managed')).Path
$candidatePath = (Resolve-Path -LiteralPath $ModDll).Path
Add-Type -Path (Join-Path $managed 'DseCecil.dll')

# Read metadata only. Resolve references against the selected installation.
$resolver = [DseCecil.DefaultAssemblyResolver]::new()
$module = $null
try {
    $resolver.AddSearchDirectory($managed)
    $parameters = [DseCecil.ReaderParameters]::new()
    $parameters.AssemblyResolver = $resolver
    $module = [DseCecil.ModuleDefinition]::ReadModule($candidatePath, $parameters)
    $gameReference = @($module.AssemblyReferences | Where-Object Name -CEQ 'Assembly-CSharp')
    if ($gameReference.Count -ne 1) { throw 'Expected one Assembly-CSharp reference in the mod DLL.' }
    $gameBinary = $resolver.Resolve($gameReference[0]).MainModule.FileName
    if ((Resolve-Path -LiteralPath $gameBinary).Path -ne (Join-Path $managed 'Assembly-CSharp.dll')) {
        throw "Assembly-CSharp resolved outside the selected installation: $gameBinary"
    }
    $types = @($module.GetTypeReferences() | Where-Object { $_.Scope.Name -ceq 'Assembly-CSharp' })
    $members = @($module.GetMemberReferences() | Where-Object { $_.DeclaringType.Scope.Name -ceq 'Assembly-CSharp' })
    $missing = @(foreach ($reference in ($types + $members)) {
        if ($null -eq $reference.Resolve()) { $reference.FullName }
    })
    if ($missing.Count) { throw ("Unresolved game references in {0}:`n{1}" -f $candidatePath, ($missing -join "`n")) }
    [pscustomobject]@{
        ModSha256 = (Get-FileHash -LiteralPath $candidatePath).Hash
        GameSha256 = (Get-FileHash -LiteralPath $gameBinary).Hash
        DirectGameTypes = $types.Count
        DirectGameMembers = $members.Count
    }
}
finally {
    if ($module) { $module.Dispose() }
    $resolver.Dispose()
}
