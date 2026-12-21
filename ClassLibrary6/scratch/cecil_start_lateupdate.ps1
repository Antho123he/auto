Add-Type -Path 'C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\BepInEx\core\Mono.Cecil.dll'
$readerParams = New-Object Mono.Cecil.ReaderParameters
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll', $readerParams)
$type = $assembly.MainModule.GetType('GorillaLocomotion.GTPlayer')
$method = $type.Methods | Where-Object { $_.Name -eq 'LateUpdate' }
Write-Host "=== GTPlayer.LateUpdate First 100 Instructions ==="
for ($i = 0; $i -lt [Math]::Min(100, $method.Body.Instructions.Count); $i++) {
    $instr = $method.Body.Instructions[$i]
    Write-Host "$($instr.Offset): $($instr.OpCode.Name) $($instr.Operand)"
}
