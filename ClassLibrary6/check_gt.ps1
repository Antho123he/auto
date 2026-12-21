$asm = [System.Reflection.Assembly]::LoadFrom("C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll")
$gt = $asm.GetType("GorillaTagger")
Write-Host "=== GorillaTagger Methods ==="
$gt.GetMethods([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -match "Update" } | ForEach-Object { $_.Name }
