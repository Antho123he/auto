[CmdletBinding()]
param([string] $BuildDir = '')
$ErrorActionPreference = 'Stop'
if (!$BuildDir) { $BuildDir = Join-Path $PSScriptRoot '..\bin\Release\net472' }
[void][Reflection.Assembly]::LoadFrom((Join-Path $BuildDir 'UnityEngine.SharedInternalsModule.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $BuildDir 'UnityEngine.CoreModule.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $BuildDir 'vynscastingmod.dll'))
$scale = [single]1
$zero = [UnityEngine.Vector3]::new(0,0,0)
$up = [UnityEngine.Vector3]::new(0,1,0)
$gravity = [UnityEngine.Vector3]::new(0,-9.81,0)
$farPalm = [UnityEngine.Vector3]::new(0,1.2,4.2) * $scale
$gaze = [UnityEngine.Vector3]::new(0,0.28,0.96).normalized
Write-Host "gaze = $gaze"
$out = $zero
[single]$flight = 0
$ok = [StupidTemplate.Patches.ContactStroke]::TryBallisticBranchLaunch($zero, $farPalm, $up, 0.95*$scale, 0.03*$scale, $gravity, 9.5*$scale, $up, $gaze, [ref]$out, [ref]$flight)
Write-Host "solved=$ok flight=$flight out=$out mag=$($out.magnitude)"
Write-Host "asm=$([StupidTemplate.Patches.ContactStroke].Assembly.Location)"
# Replicate the solver loop diagnostics
$reach = 0.95 * $scale
$radius = 0.03 * $scale
$arrival = $farPalm + $up * ($reach * 0.32)
for ($i = 0; $i -le 32; $i++) {
    $time = 0.16 + $i * 0.035
    $needed = ($arrival - $zero - $gravity * (0.5 * $time * $time)) / $time
    $mag = $needed.magnitude
    $why = ''
    if ($mag -le 0.1) { $why = 'too small' }
    elseif ($mag -gt 9.5*$scale) { $why = 'over limit' }
    else {
        $horiz = [UnityEngine.Vector3]::ProjectOnPlane($needed, $up)
        $heading = [UnityEngine.Vector3]::ProjectOnPlane($gaze, $up)
        if ($heading.sqrMagnitude -gt 0.04 -and $horiz.sqrMagnitude -gt 0.04 -and [UnityEngine.Vector3]::Dot($heading.normalized, $horiz.normalized) -lt 0.85) { $why = 'heading' }
        elseif ([UnityEngine.Vector3]::Dot($needed.normalized, $gaze) -lt 0.45) { $why = 'look dot' }
        else {
            $pred = $zero + $needed * $time + $gravity * (0.5 * $time * $time)
            $d = $pred - $farPalm
            if ($d.sqrMagnitude -gt $reach*$reach*0.64) { $why = "window dist $($d.magnitude)" }
            elseif ([UnityEngine.Vector3]::Dot($d, $up) -lt $radius) { $why = 'window side' }
            else { $why = 'OK' }
        }
    }
    if ($why -eq 'OK') { Write-Host "t=$([Math]::Round($time,3)) mag=$([Math]::Round($mag,3)) $why" }
    elseif ($i % 4 -eq 0) { Write-Host "t=$([Math]::Round($time,3)) mag=$([Math]::Round($mag,3)) $why" }
}
