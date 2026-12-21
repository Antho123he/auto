[Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\BepInEx\core\Mono.Cecil.dll') | Out-Null
$reader = [Mono.Cecil.AssemblyDefinition]::ReadAssembly('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$method = $reader.MainModule.GetType('GorillaTagger').Methods | Where-Object { $_.Name -eq 'ProcessHandTapping' }
foreach ($i in $method.Body.Instructions) {
    if ($i.OpCode.ToString() -match 'call') {
        Write-Output "$($i.OpCode) $($i.Operand)"
    }
}
