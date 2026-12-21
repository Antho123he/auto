[Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll') | Out-Null
$m = [GorillaTagger].GetMethod('ProcessHandTapping', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
if ($m -ne $null) {
    Write-Output "Found ProcessHandTapping:"
    foreach ($p in $m.GetParameters()) {
        Write-Output "$($p.ParameterType.Name) $($p.Name)"
    }
}
$m2 = [VRRig].GetMethod('PlayHandTapLocal', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
if ($m2 -ne $null) {
    Write-Output "Found PlayHandTapLocal"
}
