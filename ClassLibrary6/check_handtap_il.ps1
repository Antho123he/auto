$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$vr = $asm.GetType('VRRig')
$m = $vr.GetMethod('PlayHandTapLocal', [System.Reflection.BindingFlags]"Public,NonPublic,Instance")
foreach ($p in $m.GetParameters()) {
    Write-Host "$($p.ParameterType.Name) $($p.Name)"
}
