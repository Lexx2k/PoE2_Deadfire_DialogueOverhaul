param(
    [Parameter(Mandatory)][string]$Original,
    [Parameter(Mandatory)][string]$Patched,
    [string]$ManagedDirectory
)
$ErrorActionPreference = 'Stop'
$inputs = @((Resolve-Path -LiteralPath $Original).Path, (Resolve-Path -LiteralPath $Patched).Path)
if ($ManagedDirectory) { $inputs += (Resolve-Path -LiteralPath $ManagedDirectory).Path }
& dotnet run --project (Join-Path $PSScriptRoot 'Verify.csproj') --configuration Release -- @inputs
if ($LASTEXITCODE -ne 0) { throw 'Direct game assembly verification failed.' }
