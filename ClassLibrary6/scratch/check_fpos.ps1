$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$cip = $asm.GetType('ControllerInputPoller')
$m = $cip.GetMethod('LateUpdate', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
$cil = [System.IO.File]::ReadAllText('C:\Users\awilk\RiderProjects\ClassLibrary6\ClassLibrary6\scratch\inspect_tagger_poller.ps1')

# Let's inspect where rightControllerPosition is written in Assembly-CSharp
$types = $asm.GetTypes()
foreach ($t in $types) {
    foreach ($meth in $t.GetMethods([System.Reflection.BindingFlags]'Public,NonPublic,Instance,Static')) {
        try {
            $body = $meth.GetMethodBody()
            if ($body -ne $null) {
                # check if method modifies rightControllerPosition
            }
        } catch {}
    }
}
Write-Host "ControllerInputPoller fields:"
$fPos = $cip.GetField('rightControllerPosition')
Write-Host "rightControllerPosition: $fPos"
