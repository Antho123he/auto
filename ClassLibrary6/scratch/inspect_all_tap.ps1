[Reflection.Assembly]::LoadFrom('C:\Program Files\Meta Horizon\Software\Software\another-axiom-gorilla-tag\Gorilla Tag_Data\Managed\Assembly-CSharp.dll') | Out-Null
$types = try { [GorillaTagger].Assembly.GetTypes() } catch [System.Reflection.ReflectionTypeLoadException] { $_.Exception.Types }
foreach ($t in $types) {
    if ($t -eq $null) { continue }
    foreach ($m in $t.GetMethods([System.Reflection.BindingFlags]'Public,NonPublic,Instance,Static')) {
        if ($m.Name -match 'PlayHandTap') {
            Write-Output "$($t.FullName).$($m.Name)"
        }
    }
}
