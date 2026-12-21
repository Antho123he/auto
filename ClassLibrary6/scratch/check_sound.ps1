$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$asm.GetTypes() | Where-Object { $_.Name -match 'MaterialData|Surface' } | ForEach-Object { $_.FullName }
