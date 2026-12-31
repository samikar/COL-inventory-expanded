param([string]$GameDir = 'D:\SSD3Pelit\SSD3Steam\steamapps\common\Caves of Lore\CavesOfLore')
$ErrorActionPreference = 'Stop'
$managed = Join-Path $GameDir 'Caves of Lore_Data\Managed'
foreach ($file in 'netstandard','UnityEngine.CoreModule','UnityEngine','UnityEngine.UI','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$managed\$file.dll")
}
$mod = [Reflection.Assembly]::LoadFrom("$PSScriptRoot\bin\Release\netstandard2.1\InventoryExpanded.dll")
$rules = $mod.GetType('InventoryExpanded.InventoryCategories', $true)
$flags = [Reflection.BindingFlags]'Static,NonPublic'
$choices = $rules.GetField('Choices', $flags).GetValue($null)
$matchesItem = $rules.GetMethod('Matches', $flags)
$ids = @{}
for ($i = 0; $i -lt $choices.Length; $i++) { $ids.Add($choices[$i].Item1, $i) }
$item = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([ItemBase])
$item.canBeSold = $true

function Assert-CategoryMatch([string]$Label, [bool]$Expected, [bool]$Unknown = $false, [bool]$Sellable = $false) {
    if (!$ids.ContainsKey($Label)) { throw "Missing $Label" }
    if ($matchesItem.Invoke($null, @($item, $ids[$Label], $Unknown, $Sellable)) -ne $Expected) {
        throw "$Label for $($item.m_ItemType) $($item.identifiedName) expected $Expected"
    }
}

$groups = @{
    Weapons = 'Weapon','WeaponShield'
    Armor = 'Armor'
    Clothing = 'Clothing'
    Shields = 'Shield','WeaponShield'
    Archery = 'Arrow','Quiver'
    Books = 'Book','SpellBook','LoreBook'
    Instruments = 'Instrument'
    Notes = 'Note'
    Chests = 'Chest'
    Charms = 'Charm'
    Orbs = 'Orb'
    Food = 'Food'
    Potions = 'Potion'
    Ingredients = 'Ingredient'
    'Gems & Ore' = 'Gem'
    'Rings & Necklaces' = 'Ring','Necklace'
}
$types = [Enum]::GetNames([ItemBase+ItemType])
foreach ($type in $types) {
    $item.m_ItemType = $type
    $item.m_BodyPlacement = 'Shield'
    Assert-CategoryMatch 'All' ($type -ne 'Blank')
    foreach ($group in $groups.Keys) { Assert-CategoryMatch $group ($type -in $groups[$group]) }
}
$item.m_ItemType = 'Special'
$item.unidentifiedName = 'Codex'
Assert-CategoryMatch Books $true
$item.unidentifiedName = ''
$item.m_ItemType = 'Ingredient'
foreach ($ore in 'Iron Ore','Silver Ore','Corundum Ore','Manatite','Elder Stone') {
    $item.identifiedName = $ore
    Assert-CategoryMatch 'Gems & Ore' $true
    Assert-CategoryMatch Ingredients $false
}
$item.m_ItemType = 'Armor'
$item.identifiedName = ''
$item.m_BodyPlacement = 'Hands'
Assert-CategoryMatch Gloves $true
Assert-CategoryMatch Helmets $false
$item.needsIdentification = $true
Assert-CategoryMatch Armor $true $true $true
$item.identified = $true
Assert-CategoryMatch Armor $false $true
$item.locked = $true
Assert-CategoryMatch Armor $false $false $true
$item.locked = $false
$item.sellLock = $true
Assert-CategoryMatch Armor $false $false $true
Assert-CategoryMatch Armor $true
$item.sellLock = $false
Assert-CategoryMatch Armor $true $false $true
$item.canBeSold = $false
Assert-CategoryMatch Armor $false $false $true
"Passed $($groups.Count) groups across $($types.Length) item types, special cases, equipment and status filters."
