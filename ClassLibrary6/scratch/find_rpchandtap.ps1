[Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\BepInEx\core\Mono.Cecil.dll') | Out-Null
$reader = [Mono.Cecil.AssemblyDefinition]::ReadAssembly('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
foreach ($t in $reader.MainModule.Types) {
    if ($t.Name -eq 'VRRigSerializer') {
        Write-Output "FullName: $($t.FullName)"
        $m = $t.Methods | Where-Object { $_.Name -eq 'OnHandTapRPC' }
        if ($m -ne $null) {
            Write-Output "Method found! Parameters:"
            foreach ($p in $m.Parameters) {
                Write-Output "$($p.ParameterType.FullName) $($p.Name)"
            }
        }
    }
}
