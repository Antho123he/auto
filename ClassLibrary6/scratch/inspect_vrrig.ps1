[Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll') | Out-Null
$m = [VRRig].GetMethod('PlayHandTapLocal', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
Write-Output "VRRig.PlayHandTapLocal:"
foreach ($p in $m.GetParameters()) {
    Write-Output "$($p.ParameterType.Name) $($p.Name)"
}

Write-Output "--- GorillaTagger tap/sound methods ---"
foreach ($m in [GorillaTagger].GetMethods([System.Reflection.BindingFlags]'Public,NonPublic,Instance,Static')) {
    if ($m.Name -match 'Tap|RPC|Sound|Play') {
        Write-Output $m.Name
    }
}
