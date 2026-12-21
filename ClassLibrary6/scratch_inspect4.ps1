$asmPath = "C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll"
$asm = [System.Reflection.Assembly]::LoadFrom($asmPath)
$asm.GetTypes() | Where-Object { $_.Name -eq "GTPlayer" -or $_.Name -eq "Player" } | ForEach-Object { "$($_.FullName)" }
