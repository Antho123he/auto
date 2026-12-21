$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
# Let's inspect Resources.FindObjectsOfTypeAll<Collider>() if we could, or inspect the layer mask.
Write-Host "Checking layer mask..."
$layerMask = [UnityEngine.LayerMask]::GetMask("Default")
Write-Host "Default layer: $layerMask"
