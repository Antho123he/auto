$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$gt.GetMethods([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | Where-Object { $_.Name -match 'Hand|Move|LateUpdate|FixedUpdate|Position' } | Select-Object Name | Format-Table -AutoSize
