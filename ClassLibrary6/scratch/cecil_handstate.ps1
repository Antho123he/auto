Add-Type -Path 'C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\BepInEx\core\Mono.Cecil.dll'
$readerParams = New-Object Mono.Cecil.ReaderParameters
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll', $readerParams)
$type = $assembly.MainModule.GetType('GorillaLocomotion.GTPlayer/HandState')
Write-Host "=== HandState.GetCurrentHandPosition IL ==="
$m = $type.Methods | Where-Object { $_.Name -eq 'GetCurrentHandPosition' }
foreach ($i in $m.Body.Instructions) {
    Write-Host "$($i.Offset): $($i.OpCode.Name) $($i.Operand)"
}

Write-Host "`n=== HandState.PositionHandFollower IL ==="
$m2 = $type.Methods | Where-Object { $_.Name -eq 'PositionHandFollower' }
foreach ($i in $m2.Body.Instructions) {
    Write-Host "$($i.Offset): $($i.OpCode.Name) $($i.Operand)"
}
