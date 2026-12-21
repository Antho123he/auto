$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$cip = $asm.GetType('ControllerInputPoller')
$m = $cip.GetMethod('Update', [System.Reflection.BindingFlags]'Public,NonPublic,Instance')
if ($m -ne $null) {
    Write-Host "Method Update found"
}
$m2 = $cip.GetMethods([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | Where-Object { $_.Name -match 'Position|Transform|Controller|Update' } | ForEach-Object { "$($_.ReturnType.Name) $($_.Name)" }
Write-Host "Methods: $m2"
