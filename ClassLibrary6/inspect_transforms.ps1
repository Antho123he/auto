$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
Write-Host "Base: $($gt.BaseType.FullName)"
$curr = $gt
while ($curr) {
    Write-Host "TYPE: $($curr.FullName)"
    $curr.GetFields([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | Where-Object { $_.FieldType.Name -match 'Transform|GameObject' } | ForEach-Object { Write-Host "  Field: $($_.FieldType.Name) $($_.Name)" }
    $curr = $curr.BaseType
}
