param([string]$UnityEditor = 'C:/Program Files/Unity/Hub/Editor/6000.5.0f1/Editor')
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$mono = Join-Path $UnityEditor 'Data/MonoBleedingEdge/bin/mono.exe'
$csc = Join-Path $UnityEditor 'Data/MonoBleedingEdge/lib/mono/4.5/csc.exe'
$nunit = Get-ChildItem (Join-Path $project 'Library/PackageCache') -Recurse -Filter nunit.framework.dll | Select-Object -First 1
if (!$nunit) { throw 'Open the project in Unity once to restore NUnit dependencies.' }
$out = Join-Path $project 'Logs/IndependentChecks'
New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item $nunit.FullName (Join-Path $out 'nunit.framework.dll') -Force
$src = @(Get-ChildItem (Join-Path $project 'Assets/Nobet/Core') -Recurse -Filter '*.cs' | ForEach-Object FullName)
& $mono $csc /nologo ('/out:' + (Join-Path $out 'CoreChecks.exe')) ('/r:' + $nunit.FullName) $src (Join-Path $project 'Assets/Nobet/Tests/CoreTests.cs') (Join-Path $PSScriptRoot 'CheckRunner.cs')
if ($LASTEXITCODE -ne 0) { throw 'Core test compilation failed.' }
& $mono (Join-Path $out 'CoreChecks.exe')
if ($LASTEXITCODE -ne 0) { throw 'Core tests failed.' }
& $mono $csc /nologo ('/out:' + (Join-Path $out 'CampaignChecks.exe')) /r:System.Web.Extensions.dll $src (Join-Path $PSScriptRoot 'CampaignChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Campaign check compilation failed.' }
& $mono (Join-Path $out 'CampaignChecks.exe') $project
if ($LASTEXITCODE -ne 0) { throw 'Campaign checks failed.' }

& $mono $csc /nologo ('/out:' + (Join-Path $out 'CheckpointJsonChecks.exe')) /r:System.Web.Extensions.dll $src (Join-Path $PSScriptRoot 'CheckpointJsonChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Checkpoint serialization compilation failed.' }
& $mono (Join-Path $out 'CheckpointJsonChecks.exe') $project
if ($LASTEXITCODE -ne 0) { throw 'Checkpoint serialization failed.' }

& $mono $csc /nologo ('/out:' + (Join-Path $out 'LocalizationChecks.exe')) /r:System.Web.Extensions.dll (Join-Path $project 'Assets/Nobet/UnityAdapter/UI/Localization.cs') (Join-Path $PSScriptRoot 'LocalizationChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Localization verification compilation failed.' }
& $mono (Join-Path $out 'LocalizationChecks.exe') $project
if ($LASTEXITCODE -ne 0) { throw 'Localization checks failed.' }

& $mono $csc /nologo ('/out:' + (Join-Path $out 'StorageChecks.exe')) /r:System.Web.Extensions.dll $src (Join-Path $project 'Assets/Nobet/UnityAdapter/CheckpointStore.cs') (Join-Path $PSScriptRoot 'StorageChecks.cs')
if ($LASTEXITCODE -ne 0) { throw 'Save store verification compilation failed.' }
& $mono (Join-Path $out 'StorageChecks.exe') $project
if ($LASTEXITCODE -ne 0) { throw 'Save store checks failed.' }
