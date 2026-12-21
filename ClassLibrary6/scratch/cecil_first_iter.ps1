Add-Type -Path 'C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\BepInEx\core\Mono.Cecil.dll'
$readerParams = New-Object Mono.Cecil.ReaderParameters
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll', $readerParams)
$type = $assembly.MainModule.GetType('GorillaLocomotion.GTPlayer')
$method = $type.Methods | Where-Object { $_.Name -eq 'LateUpdate' }
Write-Host "=== Calls to FirstIteration in LateUpdate ==="
foreach ($i in $method.Body.Instructions) {
    if ($i.Operand -match 'FirstIteration') {
        Write-Host "$($i.Offset): $($i.OpCode.Name) $($i.Operand)"
    }
}
