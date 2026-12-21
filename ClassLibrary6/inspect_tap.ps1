[Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll') | Out-Null
[VRRig].GetMethods() | Where-Object { .Name -like '*Tap*' -or .Name -like '*RPC*' } | Select-Object -ExpandProperty Name -Unique
