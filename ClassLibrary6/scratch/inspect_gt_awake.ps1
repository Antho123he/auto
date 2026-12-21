$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$m = $gt.GetMethod('Awake', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
Write-Host "Awake method: $m"
$m2 = $gt.GetMethod('InitializeValues', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
Write-Host "InitializeValues: $m2"
