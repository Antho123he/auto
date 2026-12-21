$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$prop = $gt.GetProperty('playerRigidBody', [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Host "playerRigidBody property: $($prop.PropertyType.FullName)"
$field = $gt.GetField('playerRigidBody', [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
if ($field) {
    Write-Host "playerRigidBody field: $($field.FieldType.FullName)"
}
