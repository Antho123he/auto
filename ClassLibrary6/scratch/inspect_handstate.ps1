$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$hs = $asm.GetTypes() | Where-Object { $_.Name -eq 'HandState' } | Select-Object -First 1
Write-Host "HandState Type: $($hs.FullName)"
$hs.GetFields([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
$hs.GetProperties([System.Reflection.BindingFlags]'Public,NonPublic,Instance') | ForEach-Object { "$($_.PropertyType.Name) $($_.Name)" }
