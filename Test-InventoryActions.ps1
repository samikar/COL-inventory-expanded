param([string]$GameDir = 'D:\SSD3Pelit\SSD3Steam\steamapps\common\Caves of Lore\CavesOfLore')
$ErrorActionPreference = 'Stop'
foreach ($file in 'netstandard','UnityEngine.CoreModule','UnityEngine','UnityEngine.UI','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$GameDir\Caves of Lore_Data\Managed\$file.dll")
}
$mod = [Reflection.Assembly]::LoadFrom("$PSScriptRoot\bin\Release\netstandard2.1\InventoryExpanded.dll")
$blocked = $mod.GetType('InventoryExpanded.InventoryActions', $true).GetMethod('Blocked',[Reflection.BindingFlags]'Static,NonPublic')
# Supply panel visibility separately because Unity objects need the game engine.
$ui = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([UIController])
function Assert-ActionBlocked([bool]$expected, [switch]$dialog, [switch]$quantity, [switch]$split, [switch]$stacking) {
    $actual = $blocked.Invoke($null, @($ui, [bool]$dialog, [bool]$quantity, [bool]$split, [bool]$stacking))
    if ($actual -ne $expected) { throw "Expected blocked=$expected at $($MyInvocation.Line)" }
}
Assert-ActionBlocked $false
Assert-ActionBlocked $false -stacking
Assert-ActionBlocked $true -quantity
Assert-ActionBlocked $true -split
Assert-ActionBlocked $true -dialog
$ui.currentItemBase = [ItemBase]::new()
$ui.currentItemBase.numberInStack = 5
Assert-ActionBlocked $false -split -quantity
Assert-ActionBlocked $false -split
Assert-ActionBlocked $true -quantity
Assert-ActionBlocked $true -split -quantity -stacking
Assert-ActionBlocked $true -split -quantity -dialog
foreach ($flag in 'isDragging','equipping','identifying','talking','combatResolutionToggle','stashIsOpen','swappingCharacters') {
    $ui.$flag = $true
    Assert-ActionBlocked $true -split -quantity
    Assert-ActionBlocked $true -stacking
    $ui.$flag = $false
    Assert-ActionBlocked $false -split -quantity
}
'Passed inventory action, stack selection and recovery checks.'

$allows = $mod.GetType('InventoryExpanded.InventoryActions').GetMethod('AllowsFilter',[Reflection.BindingFlags]'Static,NonPublic')
function Assert-FilterContext([bool]$expected, [bool]$forge, [bool]$menu, [bool]$combat) {
    if ($allows.Invoke($null, @($ui,$forge,$menu,$combat)) -ne $expected) {
        throw "Unexpected filter availability at $($MyInvocation.Line)"
    }
}
$ui.inventoryToggle = $ui.displayInventory = $true
Assert-FilterContext $true $false $false $false
Assert-FilterContext $false $false $true $false
Assert-FilterContext $false $false $false $true
$combat = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([CombatCycler])
$ui.combatCycler = $combat
Assert-FilterContext $false $false $false $true
$combat.handlingInventory = $true
Assert-FilterContext $true $false $false $true
foreach ($flag in 'roundOver','roundOverPreEmpt') {
    $combat.$flag = $true
    Assert-FilterContext $false $false $false $true
    $combat.$flag = $false
}
$ui.combatResolutionToggle = $true
Assert-FilterContext $false $false $false $true
$ui.combatResolutionToggle = $false
$ui.displayInventory = $false
Assert-FilterContext $false $false $false $true
$ui.displayInventory = $true
Assert-FilterContext $true $false $false $true
$ui.inventoryToggle = $ui.displayInventory = $false
Assert-FilterContext $false $false $false $true
'Passed combat inventory, other tabs and post-combat checks.'
$ui.servicing = $ui.talking = $true
Assert-FilterContext $false $false $false $false
Assert-FilterContext $true $true $false $false
Assert-FilterContext $false $true $true $false
Assert-FilterContext $false $true $false $true
Assert-ActionBlocked $false
Assert-ActionBlocked $true -stacking
Assert-ActionBlocked $true -dialog
foreach ($flag in 'shopping','training','brewing','duplicateOpen','giveItemToggle','stashInventoryToggle') {
    $ui.$flag = $true
    Assert-FilterContext $false $true $false $false
    $ui.$flag = $false
}
$map = $mod.GetType('InventoryExpanded.ForgeFilters').GetMethod('NativeSlot',[Reflection.BindingFlags]'Static,NonPublic')
$items = [Collections.Generic.List[ItemBase]]::new()
foreach ($i in 0..119) { $items.Add([ItemBase]::new()) }
$chosen = $items[116]
foreach ($size in 15,40) {
    $slot = $map.Invoke($null,@($items,$chosen,116,$size))
    if ($slot -ne (116 % $size)) { throw "Wrong native forge slot for size $size" }
    foreach ($wrong in -1,0,120) {
        if ($map.Invoke($null,@($items,$chosen,$wrong,$size)) -ne -1) { throw "Accepted stale slot $wrong" }
    }
}
$items[116] = [ItemBase]::new()
if ($map.Invoke($null,@($items,$chosen,116,40)) -ne -1) { throw 'Accepted replaced forge item' }
'Passed forge availability, native slot and stale item checks.'
