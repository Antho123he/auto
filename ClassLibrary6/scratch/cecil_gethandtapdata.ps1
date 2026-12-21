Add-Type -Path 'C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\BepInEx\core\Mono.Cecil.dll'
$readerParams = New-Object Mono.Cecil.ReaderParameters
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll', $readerParams)

$type = $assembly.MainModule.GetType('GorillaLocomotion.GTPlayer/HandState')
$method = $type.Methods | Where-Object { $_.Name -eq 'GetHandTapData' }
Write-Host "=== HandState.GetHandTapData ==="
foreach ($instr in $method.Body.Instructions) {
    Write-Host "$($instr.Offset): $($instr.OpCode.Name) $($instr.Operand)"
}
