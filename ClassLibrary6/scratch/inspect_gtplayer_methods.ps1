$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
Write-Host "=== GTPlayer Methods containing Move / Update / Position / Hand / Physics ==="
foreach ($m in $gt.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance,Static")) {
    if ($m.Name -match 'Update|Physics|Move|Position|Hand|Step|Late|Fixed') {
        $params = ($m.GetParameters() | ForEach-Object { "$($_.ParameterType.Name) $($_.Name)" }) -join ', '
        Write-Host "$($m.ReturnType.Name) $($m.Name)($params)"
    }
}
