param([string]$GameDir = 'D:\SSD3Pelit\SSD3Steam\steamapps\common\Caves of Lore\CavesOfLore')
$ErrorActionPreference = 'Stop'
foreach ($file in 'netstandard','UnityEngine.CoreModule','UnityEngine','UnityEngine.UI','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$GameDir\Caves of Lore_Data\Managed\$file.dll")
}
$mod = [Reflection.Assembly]::LoadFrom("$PSScriptRoot\bin\Release\netstandard2.1\InventoryExpanded.dll")
$prefix = $mod.GetType('InventoryExpanded.EquipmentSpellLocks', $true).GetMethod('Prefix',[Reflection.BindingFlags]'Static,NonPublic')

# Bypass Unity constructors. ReassessLocks only reads managed equipment and spell fields.
function New-TestCaster {
    $actor = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([EntityStats])
    $actor.skillsHolder = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([SkillsHolder])
    $actor.myWornEquipmentIB = [Collections.Generic.List[ItemBase]]::new()
    for ($i = 0; $i -lt 12; $i++) { $actor.myWornEquipmentIB.Add([ItemBase]::new()) }
    $actor.skillsHolder.mySpells = [Collections.Generic.List[SpellBase]]::new()
    $actor.skillsHolder.mySpells.Add([SpellBase]@{skillName='IcyGrip'; lockedBy=''})
    $actor.skillsHolder.mySpells.Add([SpellBase]@{skillName='IceBlock'; lockedBy='IcyGrip'; inSpellBook=$true})
    return $actor
}

$leveler = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([Leveler])
function Assert-LockTarget($actor, $incoming, $expected) {
    $arguments = [object[]]@($actor, $incoming)
    $run = $prefix.Invoke($null, $arguments)
    if ($null -eq $expected) {
        if ($run) { throw 'Reassessment should skip missing owner data' }
        return
    }
    if (!$run -or ![object]::ReferenceEquals($arguments[1], $expected)) { throw 'Wrong spell list selected' }
    $leveler.ReassessLocks($actor, $arguments[1])
}

$caster = New-TestCaster
$ally = New-TestCaster
$staff = $caster.myWornEquipmentIB[3]
$staff.itemAttributeModifiers.Add([ItemAttributeModifier]@{modExtraSpell='IceBlock'})
$spells = $caster.skillsHolder.mySpells
$other = $ally.skillsHolder.mySpells
$leveler.ReassessLocks($ally, $spells)
if (!$spells[1].isLocked) { throw 'Control failed to reproduce the incorrect lock' }
Assert-LockTarget $caster $spells $spells
Assert-LockTarget $ally $spells $other
if ($spells[1].isLocked -or !$other[1].isLocked) { throw 'Equipment effects crossed between casters' }
$staff.itemAttributeModifiers.Clear()
Assert-LockTarget $caster $spells $spells
if (!$spells[1].isLocked) { throw 'Missing prerequisite ignored after removing staff bonus' }
$spells[0].percentLearned = 0.5
Assert-LockTarget $caster $null $spells
if ($spells[1].isLocked) { throw 'Normal prerequisite progression failed' }

$ally.heroBase = [Runtime.Serialization.FormatterServices]::GetUninitializedObject([HeroBase])
$ally.heroBase.mySpells = $other
$ally.skillsHolder.mySpells = [Collections.Generic.List[SpellBase]]::new()
Assert-LockTarget $ally $spells $other
$ally.skillsHolder = $null
Assert-LockTarget $ally $spells $other
$ally.heroBase = $null
Assert-LockTarget $ally $spells $null
Assert-LockTarget $null $spells $null
Write-Output 'Equipment spell lock tests passed.'
