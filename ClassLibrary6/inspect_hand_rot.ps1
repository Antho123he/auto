$asm = [System.Reflection.Assembly]::LoadFrom("C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll")
$vr = $asm.GetType("VRRig")
Write-Host "=== VRRig Hand Fields ==="
$vr.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -match "hand|rot" } | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
