[CmdletBinding()]
param([string] $BuildDir = '')
$ErrorActionPreference = 'Stop'
if (!$BuildDir) { $BuildDir = Join-Path $PSScriptRoot '..\bin\Release\net472' }
[void][Reflection.Assembly]::LoadFrom((Join-Path $BuildDir 'UnityEngine.SharedInternalsModule.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $BuildDir 'UnityEngine.CoreModule.dll'))
[void][Reflection.Assembly]::LoadFrom((Join-Path $BuildDir 'vynscastingmod.dll'))
$zero = [UnityEngine.Vector3]::new(0,0,0)
$up = [UnityEngine.Vector3]::new(0,1,0)
$gravity = [UnityEngine.Vector3]::new(0,-9.81,0)
$gaze = [UnityEngine.Vector3]::new(0,0.28,0.96).normalized
foreach ($scale in @(0.5,1,2)) {
    $capSpeed = 9.5*$scale
    $gap = [single](0.4*$capSpeed*$capSpeed/9.81)
    $farPalm = [UnityEngine.Vector3]::new(0, 0.30*$scale, $gap)
    $out = $zero
    [single]$flight = 0
    $ok = [StupidTemplate.Patches.ContactStroke]::TryBallisticBranchLaunch($zero, $farPalm, $up, 0.95*$scale, 0.03*$scale, $gravity, $capSpeed, $up, $gaze, [ref]$out, [ref]$flight)
    Write-Host "scale=$scale gap=$([Math]::Round($gap,3)) palm=$farPalm solved=$ok flight=$([Math]::Round($flight,3)) mag=$([Math]::Round($out.magnitude,3)) limit=$([Math]::Round($capSpeed,3)) pass=$($ok -and $flight -gt 0.15 -and $out.magnitude -le $capSpeed + 0.0001)"
    # A gap beyond the native budget must be refused, not over-specced.
    $beyond = [UnityEngine.Vector3]::new(0, 0.30*$scale, 1.1*$capSpeed*$capSpeed/9.81)
    $out2 = $zero
    [single]$flight2 = 0
    $ok2 = [StupidTemplate.Patches.ContactStroke]::TryBallisticBranchLaunch($zero, $beyond, $up, 0.95*$scale, 0.03*$scale, $gravity, $capSpeed, $up, $gaze, [ref]$out2, [ref]$flight2)
    Write-Host "   beyond-cap gap=$([Math]::Round($beyond.z,3)) solved=$ok2 (expected False)"
}
