$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
# Find all methods on GTPlayer that modify transform.position or velocity
$methods = $gt.GetMethods([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | Where-Object { $_.Name -match 'LateUpdate|FixedUpdate|Update' }
foreach ($m in $methods) {
    Write-Host "Method: $($m.Name)"
}
