param([string]$GameDir = 'D:\SSD3Pelit\SSD3Steam\steamapps\common\Caves of Lore\CavesOfLore')
$ErrorActionPreference = 'Stop'
foreach ($file in 'netstandard','UnityEngine.CoreModule','UnityEngine','UnityEngine.UI','Assembly-CSharp') {
    [void][Reflection.Assembly]::LoadFrom("$GameDir\Caves of Lore_Data\Managed\$file.dll")
}
$mod = [Reflection.Assembly]::LoadFrom("$PSScriptRoot\bin\Release\netstandard2.1\InventoryExpanded.dll")
$plan = $mod.GetType('InventoryExpanded.StackPlanner', $true).GetMethod('Plan',[Reflection.BindingFlags]'Static,NonPublic')
# Stand-in for the Unity method, which logs through the engine.
$check = [Func[ItemBase,ItemBase,bool]]{
    param($left,$right)
    if ($left.numberInStack + $right.numberInStack -gt $left.stackMax) { throw 'Oversized probe' }
    return $left.itemAttributeModifiers.Count -eq $right.itemAttributeModifiers.Count
}
function New-TestStack([int]$amount) {
    $stack = [ItemBase]::new()
    $stack.m_ItemType = 'Ingredient'
    $stack.prefabName = 'herb'
    $stack.numberInStack = $amount
    return $stack
}
function Assert-StackPlan([ItemBase[]]$items, [int[]]$expected) {
    $before = $items.numberInStack -join ','
    $actual = $plan.Invoke($null,@($items,$check))
    if (($actual -join ',') -ne ($expected -join ',') -or ($items.numberInStack -join ',') -ne $before) {
        throw "Expected $expected from $before. Got $actual"
    }
    for($i=0;$i -lt $items.Length;$i++) { $items[$i].numberInStack = $actual[$i] }
    $again = $plan.Invoke($null,@($items,$check))
    if (($again -join ',') -ne ($expected -join ',')) {throw 'Not idempotent'}
}
Assert-StackPlan ((5,10,15) | ForEach-Object {New-TestStack $_}) @(30,0,0)
Assert-StackPlan ((70,50,40) | ForEach-Object {New-TestStack $_}) @(99,61,0)
Assert-StackPlan ((99,30,20) | ForEach-Object {New-TestStack $_}) @(99,50,0)
Assert-StackPlan ((99,99) | ForEach-Object {New-TestStack $_}) @(99,99)
Assert-StackPlan ((80,40) | ForEach-Object {New-TestStack $_}) @(99,21)
$a = New-TestStack 2
$b = New-TestStack 7
$b.statChangeBase.Add([StatChangeBase]::new())
Assert-StackPlan @($a,$b) @(2,7)
Assert-StackPlan @($b,$a) @(7,2)
$a.statChangeBase.Add([StatChangeBase]::new())
Assert-StackPlan @($a,$b) @(2,7)
$a = New-TestStack 2
$b = New-TestStack 7
$b.lastExchangedFor = 123
Assert-StackPlan @($a,$b) @(2,7)
$a.lastExchangedFor = 42
Assert-StackPlan @($a,$b) @(2,7)
$a.lastExchangedFor = 123
Assert-StackPlan @($a,$b) @(9,0)
foreach ($flag in 'locked','sellLock','markedForSale','identified','needsIdentification','hasBeenModified','unique','chest','used') {
    $b = New-TestStack 7
    $b.$flag = $true
    Assert-StackPlan @((New-TestStack 2),$b) @(2,7)
}
foreach($field in 'prefabName','engravedName','modifiedName','stackMax','m_MaterialType','itemAttributeModifiers') {
    $b = New-TestStack 7
    switch($field) {
        'stackMax' { $b.stackMax = 1 }
        'm_MaterialType' { $b.m_MaterialType = 'Iron' }
        'itemAttributeModifiers' { $b.itemAttributeModifiers.Add($null) }
        default { $b.$field = 'Different' }
    }
    Assert-StackPlan @((New-TestStack 2),$b) @(2,7)
}
$many = 1..480 | ForEach-Object {New-TestStack 99}
$many[0].numberInStack = 7
$many[479].numberInStack = 12
$expected = $many.numberInStack
$expected[0] = 19
$expected[479] = 0
Assert-StackPlan $many $expected
'Passed stacking limits, partial transfers, protected items, cross-page merges and repeat-click tests.'
