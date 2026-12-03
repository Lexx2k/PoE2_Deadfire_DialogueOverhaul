param(
    [string]$GameRoot = 'C:\Steam\steamapps\common\Pillars of Eternity II',
    [string]$PackageRoot = (Split-Path $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'tools\Set-BuildErrorMode.ps1')
$assembly = 'PillarsOfEternityII_Data\Managed\Assembly-CSharp.dll'
$original = Join-Path $PackageRoot "Backup\$assembly"
$patched = Join-Path $PackageRoot $assembly
$expectedStock = 'D35BBA8DC6B6F2579FAD9ECAE076ACA644AFDB68C4374C4D655938192EA912AF'
if ((Get-FileHash -LiteralPath $original).Hash -ne $expectedStock) {
    throw 'The packaged backup does not match the stock DLL for Steam build 26326487.'
}
foreach ($folder in @('PillarsOfEternityII_Data', 'Backup')) {
    $files = @(Get-ChildItem -LiteralPath (Join-Path $PackageRoot $folder) -Recurse -File)
    $expected = if ($folder -eq 'Backup') { $original } else { $patched }
    if ($files.Count -ne 1 -or $files[0].FullName -ne [IO.Path]::GetFullPath($expected)) {
        throw "Expected only the game assembly in $folder."
    }
}
& dotnet run --project (Join-Path $PSScriptRoot 'tests\Tests.csproj') --configuration Release
if ($LASTEXITCODE -ne 0) { throw 'Dialogue formatting, layout or camera tests failed.' }

& dotnet run --project (Join-Path $PSScriptRoot 'tests\pointer\PointerTests.csproj') --configuration Release
if ($LASTEXITCODE -ne 0) { throw 'Controller inspection cursor tests failed.' }

& (Join-Path $PSScriptRoot 'verification\Verify.ps1') -Original $original -Patched $patched `
    -ManagedDirectory (Join-Path $GameRoot 'PillarsOfEternityII_Data\Managed')
