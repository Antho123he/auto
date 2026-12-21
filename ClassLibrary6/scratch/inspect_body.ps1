[Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll') | Out-Null
$m = [VRRig].GetMethod('PlayHandTapLocal', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
$body = $m.GetMethodBody()
Write-Output "MaxStackSize: $($body.MaxStackSize)"
$il = $body.GetILAsByteArray()
Write-Output "IL length: $($il.Length)"
