param([string]$Compiler = "$env:WINDIR/Microsoft.NET/Framework64/v4.0.30319/csc.exe")
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path $PSScriptRoot -Parent
$outputDirectory = Join-Path $projectRoot 'TestResults'
New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
if (-not (Test-Path -LiteralPath $Compiler)) { throw "C# compiler not found: $Compiler" }
$sourceFiles = @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'Assets/Orcs/Core') -Filter '*.cs' | ForEach-Object { $_.FullName })
$sourceFiles += Join-Path $projectRoot 'Tests/CoreChecks.cs'
$sourceFiles += @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'Assets/Orcs/Storage') -Filter '*.cs' | ForEach-Object { $_.FullName })
$sourceFiles += Join-Path $projectRoot 'Tests/OfflineChecks.cs'
$sourceFiles += Join-Path $projectRoot 'Tests/HistoryChecks.cs'
$executable = Join-Path $outputDirectory 'CoreChecks.exe'
& $Compiler /nologo /warnaserror+ /target:exe /r:System.Core.dll "/out:$executable" $sourceFiles
if ($LASTEXITCODE -ne 0) { throw 'Core compilation failed.' }
& $executable | Tee-Object -FilePath (Join-Path $outputDirectory 'core-checks.txt')
if ($LASTEXITCODE -ne 0) { throw 'Core checks failed.' }
