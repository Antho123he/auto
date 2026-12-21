$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$cip = $asm.GetType('ControllerInputPoller')
$m = $cip.GetMethod('LateUpdate', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
$bytes = $m.GetMethodBody().GetILAsByteArray()

# Check tokens in Assembly-CSharp
$mod = $asm.GetModules()[0]
for ($i = 0; $i -lt $bytes.Length - 4; $i++) {
    if ($bytes[$i] -eq 0x7b -or $bytes[$i] -eq 0x80) { # ldfld or stfld
        $tok = [System.BitConverter]::ToInt32($bytes, $i + 1)
        try {
            $f = $mod.ResolveField($tok)
            if ($f.Name -match 'leftControllerPosition|rightControllerPosition') {
                Write-Host "Found $($f.Name) at IL offset $i"
            }
        } catch {}
    }
}
