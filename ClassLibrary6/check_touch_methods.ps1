$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaLocomotion.GTPlayer')
$gt.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -match 'IsHandTouching|GetTouchHitInfo' } | ForEach-Object { 
    $m = $_
    "$($m.ReturnType.Name) $($m.Name)(" + ($m.GetParameters() | ForEach-Object { "$($_.ParameterType.Name) $($_.Name)" }) -join ", " + ")"
}
