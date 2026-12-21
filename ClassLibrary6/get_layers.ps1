$asm = [System.Reflection.Assembly]::LoadFrom("C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\UnityEngine.CoreModule.dll")
$lm = $asm.GetType("UnityEngine.LayerMask")
for ($i = 0; $i -le 31; $i++) {
    $n = $lm.GetMethod("LayerToName").Invoke($null, @($i))
    if ($n -ne "") {
        Write-Host "$i : $n"
    }
}
