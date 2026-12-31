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
