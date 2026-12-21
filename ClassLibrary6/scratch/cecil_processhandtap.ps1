Add-Type -Path 'C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\BepInEx\core\Mono.Cecil.dll'
$readerParams = New-Object Mono.Cecil.ReaderParameters
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll', $readerParams)

$type = $assembly.MainModule.GetType('GorillaTagger')
$method = $type.Methods | Where-Object { $_.Name -eq 'ProcessHandTapping' }
Write-Host "=== GorillaTagger.ProcessHandTapping (first 50 instructions) ==="
$count = 0
foreach ($instr in $method.Body.Instructions) {
    if ($count -lt 60) {
        Write-Host "$($instr.Offset): $($instr.OpCode.Name) $($instr.Operand)"
        $count++
    }
}
