$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$hs = $asm.GetType('GorillaLocomotion.GTPlayer+HandState')
Write-Host "=== HandState Methods ==="
foreach ($m in $hs.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance,Static")) {
    $params = ($m.GetParameters() | ForEach-Object { "$($_.ParameterType.Name) $($_.Name)" }) -join ', '
    Write-Host "$($m.ReturnType.Name) $($m.Name)($params)"
}
