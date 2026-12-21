$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\UnityEngine.PhysicsModule.dll')
$rb = $asm.GetType('UnityEngine.Rigidbody')
foreach ($p in $rb.GetProperties()) {
    if ($p.Name -match 'velocity') {
        Write-Host "$($p.PropertyType.Name) $($p.Name)"
    }
}
