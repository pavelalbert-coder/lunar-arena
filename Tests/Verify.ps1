#requires -Version 7.0
param([string]$Python = 'python', [switch]$Full,
      [string]$Data = 'C:/Program Files/Unity/Hub/Editor/6000.7.1f1/Editor/Data')
$ErrorActionPreference = 'Stop'
# Allow room for Unity's generated PackageCache paths on Windows.
$project = [IO.Path]::GetFullPath("$PSScriptRoot/../LunarArena")
$probe = Join-Path $project 'Library/PackageCache/com.unity.render-pipelines.core@000000000000/Runtime/PathTracing/Shaders/ProbeIntegrationDirectDirectionalAndEnvironment.urtshader'
if ($IsWindows -and $probe.Length -ge 260) {
    Write-Warning "Unity import path may reach $($probe.Length) characters. Use a short clone path such as C:\Dev\lunar-arena."
}
foreach ($script in 'source_check.py','test_source_check.py') {
    & $Python -B "$PSScriptRoot/$script"
    if ($LASTEXITCODE -ne 0) { throw "$script failed" }
}
& "$PSScriptRoot/Modules.ps1"
# Check the headless source inventory even on machines without Unity.
$null = & "$PSScriptRoot/SimulationSources.ps1" -Assets "$project/Assets"
if ($Full) { & "$PSScriptRoot/Run.ps1" -Data $Data -Stress }
