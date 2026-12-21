$asm = [System.Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll')
$gt = $asm.GetType('GorillaTagger')
$gt.GetFields([System.Reflection.BindingFlags]"Public,NonPublic,Instance") | Where-Object { $_.Name -match 'Hand|hand|Transform|rig' } | ForEach-Object { "$($_.FieldType.Name) $($_.Name)" }
