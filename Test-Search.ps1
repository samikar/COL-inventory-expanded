param([string]$GameDir = 'D:\SSD3Pelit\SSD3Steam\steamapps\common\Caves of Lore\CavesOfLore')
$ErrorActionPreference = 'Stop'
foreach ($file in 'netstandard','UnityEngine.CoreModule','UnityEngine','UnityEngine.UI','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$GameDir\Caves of Lore_Data\Managed\$file.dll")
}
$mod = [Reflection.Assembly]::LoadFrom("$PSScriptRoot\bin\Release\netstandard2.1\InventoryExpanded.dll")
$type = $mod.GetType('InventoryExpanded.ItemSearch', $true)
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$script:calls = 0
$equipment = [Func[ItemBase,string]]{param($item) '' }
$notes = [Func[string,string]]{param($key) if ($key -eq 'Ring_band') {'<color=#FF0000>Ancient</color> relic'} else {$key}}
$title = [Func[SkillBase,string]]{param($skill) 'Taikanuoli'}
$bonus = [Func[ItemAttributeModifier,ItemBase,string]]{
    param($copy,$context)
    $script:calls++
    $copy.attributesModifiedSoFar.Clear()
    $copy.attributeValuesModifiedSoFar.Clear()
    if ($copy.modResistFire -gt 0) {return '<color=#FFF>Resist Fire</color> +8%'}
    return ''
}
$index = $type.GetConstructors($flags)[0].Invoke(@($equipment,$notes,$title,$bonus))
$spell = [SkillBase]::new()
$spell.skillName = 'MagicMissile'
$spell.skill_Text = 'Magic Missile'
$null = $type.GetMethod('Register',$flags).Invoke($index, (,[SkillBase[]]@($spell)))
$match = $type.GetMethod('Matches',$flags)
$terms = $type.GetMethod('Terms',[Reflection.BindingFlags]'Static,NonPublic')
function Assert-SearchResult([ItemBase]$item,[string]$query,[bool]$expected) {
    $words = $terms.Invoke($null, @($query))
    if ($match.Invoke($index, @($item,$words)) -ne $expected) { throw "Wrong result for $query (expected $expected)" }
}
$ring = [ItemBase]::new()
$ring.m_ItemType = 'Ring'
$ring.m_BodyPlacement = 'Finger'
$ring.prefabName = 'band'
$ring.unidentifiedName = 'Plain Band'
$ring.identifiedName = 'Silver Band'
$ring.needsIdentification = $true
$ring.itemNotes = 'Moonlit path'
$modifier = [ItemAttributeModifier]::new()
$modifier.modExtraSpell = 'MagicMissile'
$modifier.modResistFire = 8
$modifier.attributesModifiedSoFar.Add('keep')
$modifier.attributeValuesModifiedSoFar.Add(7)
$ring.itemAttributeModifiers.Add($modifier)
Assert-SearchResult $ring 'Magic Missile' $false
Assert-SearchResult $ring 'ancient' $false
Assert-SearchResult $ring 'Plain Band' $true
$ring.identified = $true
foreach ($query in 'Magic Missile','missile','MAGIC   missile ring','Taikanuoli','spell +1','resist fire','relic moonlit','silver ancient') {
    Assert-SearchResult $ring $query $true
}
Assert-SearchResult $ring 'color' $false
Assert-SearchResult $ring 'magic frost' $false
if ($script:calls -ne 1 -or $modifier.attributesModifiedSoFar[0] -ne 'keep' -or
    $modifier.attributeValuesModifiedSoFar[0] -ne 7 -or $modifier.modExtraSpell -ne 'MagicMissile') {throw 'Cache or live modifier changed'}
$ring.identified = $false
Assert-SearchResult $ring 'missile' $false
$ring.identified = $true
$ring.itemAttributeModifiers.Clear()
$null = $type.GetMethod('Clear',$flags).Invoke($index,@())
Assert-SearchResult $ring 'missile' $false
$book = [ItemBase]::new()
$book.m_ItemType = 'SpellBook'
$book.attributeList.Add('Magic Missile')
Assert-SearchResult $book 'Magic Missile' $true
$book.m_MaterialType = 'Chitin'
$book.m_BodyPlacement = 'Hands'
$null = $type.GetMethod('Clear',$flags).Invoke($index,@())
Assert-SearchResult $book 'chitin gloves' $true
'Passed descriptions, spell bonuses, localization, identification, modifier isolation and cache checks.'
