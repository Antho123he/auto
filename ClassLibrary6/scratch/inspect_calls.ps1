$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$cip = $asm.GetType('ControllerInputPoller')
$m = $cip.GetMethod('LateUpdate', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
$bytes = $m.GetMethodBody().GetILAsByteArray()
$mod = $asm.GetModules()[0]

for ($i = 1250; $i -lt 1650; $i++) {
    if ($bytes[$i] -eq 0x28 -or $bytes[$i] -eq 0x6f) { # call or callvirt
        $tok = [System.BitConverter]::ToInt32($bytes, $i + 1)
        try {
            $called = $mod.ResolveMethod($tok)
            Write-Host ("Offset " + $i + ": " + $called.DeclaringType.Name + "." + $called.Name)
        } catch {}
    }
}
