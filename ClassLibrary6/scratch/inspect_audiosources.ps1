[Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll') | Out-Null
foreach ($f in [VRRig].GetFields([System.Reflection.BindingFlags]'Public,NonPublic,Instance')) {
    if ($f.FieldType.Name -match 'AudioSource') {
        Write-Output "$($f.FieldType.Name) $($f.Name) (IsPublic=$($f.IsPublic))"
    }
}
