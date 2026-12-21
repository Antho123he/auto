$dll = "C:\Program Files (x86)\Steam\steamapps\common\Gorilla Tag\BepInEx\plugins\vynscastingmod.dll"
try {
    $bytes = [System.IO.File]::ReadAllBytes($dll)
    $assembly = [System.Reflection.Assembly]::Load($bytes)
    Write-Host "Assembly loaded successfully: $($assembly.FullName)"
    $types = $assembly.GetTypes()
    Write-Host "Total Types: $($types.Length)"
} catch [System.Reflection.ReflectionTypeLoadException] {
    Write-Host "ReflectionTypeLoadException:"
    $_.Exception.LoaderExceptions | ForEach-Object { Write-Host $_.Message }
} catch {
    Write-Host "Error: $($_.Exception.ToString())"
}
