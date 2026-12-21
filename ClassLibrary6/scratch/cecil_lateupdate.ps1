Add-Type -Path 'C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\BepInEx\core\Mono.Cecil.dll'
$readerParams = New-Object Mono.Cecil.ReaderParameters
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll', $readerParams)
$type = $assembly.MainModule.GetType('GorillaLocomotion.GTPlayer')
$method = $type.Methods | Where-Object { $_.Name -eq 'LateUpdate' }
Write-Host "=== GTPlayer.LateUpdate IL ==="
foreach ($instr in $method.Body.Instructions) {
    if ($instr.OpCode.Name -match 'call|ldfld|stfld' -and $instr.Operand -match 'Hand|controller|Follower|Position|Move|rig') {
        Write-Host "$($instr.Offset): $($instr.OpCode.Name) $($instr.Operand)"
    }
}
