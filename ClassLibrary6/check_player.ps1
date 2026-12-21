$asm = [System.Reflection.Assembly]::LoadFrom("C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll")
$gtp = $asm.GetType("GorillaLocomotion.Player")
Write-Host "=== Fields ==="
$gtp.GetFields() | ForEach-Object { "$($_.Name) : $($_.FieldType.Name)" }
