$asm = [System.Reflection.Assembly]::LoadFrom("C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll")
$vrrig = $asm.GetType("VRRig")
$m = $vrrig.GetMethod("LateUpdate", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Host "VRRig.LateUpdate exists: $($m -ne $null)"

$vrmap = $asm.GetType("VRMap")
$mm = $vrmap.GetMethod("MapMine", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
Write-Host "VRMap.MapMine exists: $($mm -ne $null)"
