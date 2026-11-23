param(
    [string]$GameRoot = 'C:\Steam\steamapps\common\Pillars of Eternity II',
    [string]$OutputDirectory = (Split-Path $PSScriptRoot)
)

$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'tools\Set-BuildErrorMode.ps1')
$managedPath = 'PillarsOfEternityII_Data\Managed'
$managed = (Resolve-Path -LiteralPath (Join-Path $GameRoot $managedPath)).Path
$stock = Join-Path $managed 'Assembly-CSharp.dll'
$stockHash = 'D35BBA8DC6B6F2579FAD9ECAE076ACA644AFDB68C4374C4D655938192EA912AF'
if ((Get-FileHash -LiteralPath $stock).Hash -ne $stockHash) {
    throw 'Build requires an unmodified Assembly-CSharp.dll from Windows Steam build 26326487.'
}
$root = [IO.Path]::GetFullPath($OutputDirectory)
$gameDirectory = (Resolve-Path -LiteralPath $GameRoot).Path.TrimEnd('\') + '\'
if (($root.TrimEnd('\') + '\').StartsWith($gameDirectory, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Choose an output folder outside the game installation.'
}

$scratch = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ('deadfire-build-' + [guid]::NewGuid()))
try {
    $compiler = & dotnet --list-sdks | Where-Object { $_ -match '^10\.\d+\.\d+ ' } | Select-Object -Last 1
    if (-not $compiler) { throw 'Install the .NET 10 SDK to build this mod.' }
    $sdkPath = $compiler -replace '^([^ ]+) \[([^\]]+)\]$', '$2\$1'
    $csc = Join-Path $sdkPath 'Roslyn\bincore\csc.dll'
    $ui = Join-Path $scratch.FullName 'Deadfire.DialogOverhaul.dll'
    $references = @('mscorlib.dll', 'System.dll', 'System.Core.dll', 'UnityEngine.dll', 'UnityEngine.UI.dll')
    $references += @(Get-ChildItem -LiteralPath $managed -Filter 'UnityEngine.*Module.dll' -Name)
    $refs = @($references | ForEach-Object { '/r:' + (Join-Path $managed $_) })
    $sources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
    & dotnet $csc /nologo /target:library /langversion:5 /nostdlib+ /noconfig /optimize+ /debug- /deterministic+ @refs ('/out:' + $ui) @sources
    if ($LASTEXITCODE -ne 0) { throw 'Dialogue interface compilation failed.' }

    $project = Join-Path $PSScriptRoot 'patcher\Patcher.csproj'
    $tool = Join-Path $scratch.FullName 'tool'
    & dotnet build $project --configuration Release --output $tool --artifacts-path (Join-Path $scratch.FullName 'artifacts') --configfile (Join-Path $PSScriptRoot 'NuGet.Config') --nologo
    if ($LASTEXITCODE -ne 0) { throw 'DLL patcher compilation failed.' }

    $patched = Join-Path $scratch.FullName 'Assembly-CSharp.dll'
    & dotnet (Join-Path $tool 'Patcher.dll') $stock $ui $patched
    if ($LASTEXITCODE -ne 0) { throw 'Embedding the dialogue interface failed.' }
    & (Join-Path $PSScriptRoot 'verification\Verify.ps1') -Original $stock -Patched $patched -ManagedDirectory $managed

    $backupDir = Join-Path $root "Backup\$managedPath"
    $installDir = Join-Path $root $managedPath
    New-Item -ItemType Directory -Force -Path $backupDir, $installDir | Out-Null
    Copy-Item -LiteralPath $stock -Destination $backupDir -Force
    if ((Get-FileHash -LiteralPath (Join-Path $backupDir 'Assembly-CSharp.dll')).Hash -ne $stockHash) {
        throw 'Copied stock backup did not verify.'
    }
    Copy-Item -LiteralPath $patched -Destination $installDir -Force
    Write-Host "Built the standalone game DLL and its stock backup in $root."
}
finally {
    $tempRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd('\') + '\'
    if ($scratch.FullName.StartsWith($tempRoot, [StringComparison]::OrdinalIgnoreCase) -and
        $scratch.Name -match '^deadfire-build-[0-9a-f-]{36}$') {
        Remove-Item -LiteralPath $scratch.FullName -Recurse -Force
    }
}
