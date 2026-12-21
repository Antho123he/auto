$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gso = $asm.GetType('GorillaSurfaceOverride')
if ($gso) {
    $gso.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance,Static") | ForEach-Object {
        $_.Name + ": " + $_.FieldType.Name
    }
}


