$asmPath = "C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($asmPath)
$vrrig = $asm.GetType("VRRig")
$m = $vrrig.GetMethod("LateUpdate", [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
if ($m -ne $null) {
    Write-Host "VRRig has LateUpdate!"
} else {
    Write-Host "VRRig DOES NOT have LateUpdate. Searching methods:"
    $vrrig.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -match "Update" } | ForEach-Object { $_.Name }
}
