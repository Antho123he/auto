$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$p = $asm.GetType('GorillaLocomotion.Player')
Write-Host "Base type of GTPlayer: $($asm.GetType('GorillaLocomotion.GTPlayer').BaseType.FullName)"
Write-Host "=== GorillaLocomotion.Player Methods ==="
foreach ($m in $p.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance,DeclaredOnly")) {
    if ($m.Name -match 'Update|Late|Fixed|Move|Hand|Position|Physics') {
        $params = ($m.GetParameters() | ForEach-Object { "$($_.ParameterType.Name) $($_.Name)" }) -join ', '
        Write-Host "$($m.ReturnType.Name) $($m.Name)($params)"
    }
}
