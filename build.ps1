param(
    [switch]$Deploy,
    [string]$GameDir,
    [switch]$Package
)

$ErrorActionPreference = 'Stop'
$options = @()
if ($GameDir) {
    $options += "-p:GameDir=$((Get-Item -LiteralPath $GameDir).FullName)"
}
if ($Deploy) {
    if (Get-Process -Name 'Caves of Lore' -ErrorAction SilentlyContinue) {
        throw 'Close Caves of Lore before deploying.'
    }
    $options += '-t:Deploy'
}
dotnet build "$PSScriptRoot\InventoryExpanded.csproj" -c Release @options
if ($LASTEXITCODE -ne 0) { throw 'Inventory Expanded build failed.' }
if ($Package) { & "$PSScriptRoot\package.ps1" }
