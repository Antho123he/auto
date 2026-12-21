$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
# Let's see what fields GTPlayer has related to velocity, movement, or hands
$gt.GetFields([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | Where-Object { $_.Name -match 'velocity|speed|jump|hand|physic' } | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
