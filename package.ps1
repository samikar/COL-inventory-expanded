# Called after the Release build by build.ps1 -Package.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$dll = Get-Item "$PSScriptRoot\bin\Release\netstandard2.1\InventoryExpanded.dll"
$version = ([version]$dll.VersionInfo.FileVersion).ToString(3)
$name = "InventoryExpanded-$version"
$output = New-Item -ItemType Directory -Force "$PSScriptRoot\dist"
$cache = New-Item -ItemType Directory -Force "$PSScriptRoot\obj\package-cache"
$stage = New-Item -ItemType Directory "$cache\$([guid]::NewGuid())"

function Get-VerifiedFile($file, $url, $hash) {
    $path = Join-Path $cache $file
    if (!(Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path).Hash -ne $hash) {
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $path
        if ((Get-FileHash -LiteralPath $path).Hash -ne $hash) { throw "Checksum mismatch for $url" }
    }
    return $path
}

function Export-InstallZip($edition, $setup) {
    $help = @"
CAVES OF LORE  /  Inventory Expanded $version  /  $edition
Windows x64, Steam, BepInEx 5.4.23.6

$setup

1. Close the game and back up your saves.
2. In Steam, right-click Caves of Lore and choose Manage > Browse local files.
   Open the CavesOfLore folder if needed. Find Caves of Lore.exe.
3. Open this ZIP, select everything inside it and copy it beside the EXE.
   Merge the BepInEx folders. Do not copy the outer ZIP folder.
4. Start the game normally. Open the party inventory outside combat.
   Press F6 to filter. Stack All works on every page, including hidden items.

Check that BepInEx\plugins\InventoryExpanded\InventoryExpanded.dll exists
beside the game under the path shown. BepInEx\LogOutput.log should contain
"Loading [Inventory Expanded $version]". Keep only one copy of the mod DLL.

For updates, close the game and install PluginOnly over the previous version.
To uninstall, close the game and remove BepInEx\plugins\InventoryExpanded.
Leave the shared loader in place for other mods.
"@
    Set-Content -LiteralPath "$stage\InventoryExpanded-Install.txt" -Value $help -Encoding UTF8
    $zip = "$stage-$edition.zip"
    $archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
    try {
        foreach ($file in Get-ChildItem -LiteralPath $stage -Recurse -File -Force) {
            $entry = $file.FullName.Substring($stage.FullName.Length + 1).Replace('\','/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entry)
        }
    } finally { $archive.Dispose() }
    $dest = "$output\$name-$edition.zip"
    Copy-Item -LiteralPath $zip -Destination $dest -Force
    Write-Host "Created $dest"
}

try {
    $plugin = New-Item -ItemType Directory -Force "$stage\BepInEx\plugins\InventoryExpanded"
    Copy-Item -LiteralPath $dll.FullName -Destination $plugin.FullName
    Export-InstallZip 'PluginOnly' 'Requires BepInEx 5 for Windows x64. For a clean installation use Full.'

    $loader = Get-VerifiedFile 'loader.zip' 'https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip' '6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755'
    [IO.Compression.ZipFile]::ExtractToDirectory($loader, $stage.FullName)
    $notices = New-Item -ItemType Directory "$stage\BepInEx\InventoryExpanded-Notices"
    $doorstop = '1c3ece1f1e6c20f4aa74d5402baabf8a0098d282'
    $source = Get-VerifiedFile 'DoorstopSource.zip' "https://codeload.github.com/NeighTools/UnityDoorstop/zip/$doorstop" '50BA7C659284F3AEA765AC98B6283C6CD8B242A1886BA53F84A109FE108AA052'
    Copy-Item -LiteralPath $source -Destination "$notices\UnityDoorstop-4.6.0-source.zip"
    $licenses = @(
        @('BepInEx','BepInEx/BepInEx/v5.4.23.6/LICENSE','E6E534EF6F4347B6449407EE046A3D09CB0174C6F688C996AD0BED94B74B3933'),
        @('Interop','BepInEx/BepInEx.Harmony/d4cdcb4cdeac14a0b77012165f5f5a9f5032a9fa/LICENSE','FEB87A2E0C305DE3464CC44077DA5393C52D8CA6362D37427157D04EC6F4510D'),
        @('UnityDoorstop',"NeighTools/UnityDoorstop/$doorstop/LICENSE",'20C17D8B8C48A600800DFD14F95D5CB9FF47066A9641DDEAB48DC54AEC96E331'),
        @('HarmonyX','BepInEx/HarmonyX/31d794f3affce55fa87c99efac7dae23a126cf52/LICENSE','7E54AB4766EF78637A05FB3454663A66DE6BB960DBD4C7088890ED76B0844F36'),
        @('Harmony','pardeike/Harmony/v2.0.0.10/LICENSE','A5883D0C45EB7E176D3D1631220E7F96E958E37064773D40245AE6DB560BBD6D'),
        @('MonoMod','MonoMod/MonoMod/v22.01.29.01/LICENSE','0B64833222E3C6A426AD29362D26334619FE02EAF2B89EA9C37805521896C920'),
        @('cecil','jbevain/cecil/98ec890d44643ad88d573e97be0e120435eda732/LICENSE.txt','13D58ECBED676511C0C4C4009BFF107025E50007FF5E7901DC562700EC62509E')
    )
    foreach ($license in $licenses) {
        $file = Get-VerifiedFile "$($license[0]).txt" "https://raw.githubusercontent.com/$($license[1])" $license[2]
        Copy-Item -LiteralPath $file -Destination $notices.FullName
    }
    Export-InstallZip 'Full' @'
For a clean installation. Includes BepInEx and Unity Doorstop (winhttp.dll).
If BepInEx is already installed, use PluginOnly. If you already have another
winhttp.dll or doorstop_config.ini, stop before overwriting any loader files.
See BepInEx\InventoryExpanded-Notices for licenses and Doorstop source.
'@
} finally {
    foreach ($path in $stage.FullName, "$stage-Full.zip", "$stage-PluginOnly.zip") {
        if ((Split-Path -Parent $path) -ne $cache.FullName) { throw "Unexpected staging path $path" }
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path -Recurse -Force }
    }
}
