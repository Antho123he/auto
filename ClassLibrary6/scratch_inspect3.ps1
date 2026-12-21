$asmPath = "C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($asmPath)
$vrrig = $asm.GetType("VRRig")
$flags = [System.Reflection.BindingFlags]"Public,NonPublic,Instance"
foreach ($m in $vrrig.GetMethods($flags)) {
    $b = $m.GetMethodBody()
    if ($b -ne $null) {
        $il = $b.GetILAsByteArray()
        # look for calls or fields with leftHand
    }
}
Write-Host "VRRig base class: $($vrrig.BaseType.FullName)"
foreach ($m in $vrrig.BaseType.GetMethods($flags)) {
    if ($m.Name -match "Update|Tick") {
        Write-Host "Base class method: $($m.Name)"
    }
}
