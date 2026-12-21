$asm = [System.Reflection.Assembly]::LoadFrom("C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll")
$vrmap = $asm.GetType("VRMap")
Write-Host "=== VRMap Fields ==="
$vrmap.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
