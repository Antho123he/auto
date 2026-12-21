$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$t = $asm.GetType('GorillaLocomotion.GTPlayer')
$hs = $t.GetNestedTypes() | Where-Object { $_.Name -like '*Hand*' }
foreach ($h in $hs) {
    Write-Host "TYPE: $($h.FullName)"
    $h.GetFields() | ForEach-Object { Write-Host "  Field: $($_.FieldType.Name) $($_.Name)" }
    $h.GetProperties() | ForEach-Object { Write-Host "  Prop: $($_.PropertyType.Name) $($_.Name)" }
}
Write-Host "GTPlayer Hand Members:"
$t.GetMembers() | Where-Object { $_.Name -like '*Hand*' } | ForEach-Object { Write-Host "  $($_.MemberType): $($_.Name)" }
