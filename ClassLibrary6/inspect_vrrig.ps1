$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$rig = $asm.GetType('VRRig')
Write-Host "VRRig members:"
$rig.GetMembers() | Where-Object { $_.Name -like '*Hand*' } | ForEach-Object { Write-Host "  $($_.MemberType): $($_.Name)" }
