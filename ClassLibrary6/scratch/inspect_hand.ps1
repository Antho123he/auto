$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$gt.GetMethods([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | Where-Object { $_.Name -match 'PositionWithOffset|CurrentHandPosition|FirstIteration' } | ForEach-Object { $_.ToString() }
$hs = $gt.GetNestedType('HandState', [System.Reflection.BindingFlags]'Public,NonPublic')
if ($hs) {
    $hs.GetMethods([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | ForEach-Object { $_.ToString() }
}
