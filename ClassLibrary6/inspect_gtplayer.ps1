$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$gt.GetMembers() | Where-Object { $_.Name -match 'ground|touch|wasInAir|jump' } | ForEach-Object { "$($_.MemberType): $($_.Name)" }
