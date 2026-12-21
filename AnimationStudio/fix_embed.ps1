# Read the embedded JSON and the HTML
$grappleJson = [System.IO.File]::ReadAllText('C:\Users\awilk\RiderProjects\ClassLibrary6\AnimationStudio\wwwroot\grapple_embedded.json')
$html = [System.IO.File]::ReadAllText('C:\Users\awilk\RiderProjects\ClassLibrary6\AnimationStudio\wwwroot\index.html')

# Find and replace the EMBEDDED_GRAPPLE line
$pattern = 'const EMBEDDED_GRAPPLE = \[.*?\];'
$replacement = 'const EMBEDDED_GRAPPLE = ' + $grappleJson + ';'
$html = [regex]::Replace($html, $pattern, $replacement)

[System.IO.File]::WriteAllText('C:\Users\awilk\RiderProjects\ClassLibrary6\AnimationStudio\wwwroot\index.html', $html)
Write-Output "Done. Grapple points embedded: $($grappleJson.Length) bytes"
