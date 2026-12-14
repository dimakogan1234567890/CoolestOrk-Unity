param([Parameter(Mandatory = $true)][string]$UnityEditor)
$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $UnityEditor)) { throw "Unity Editor not found: $UnityEditor" }
$projectRoot = Split-Path $PSScriptRoot -Parent
$logFile = Join-Path $projectRoot 'Builds/android-build.log'
New-Item -ItemType Directory -Path (Join-Path $projectRoot 'Builds') -Force | Out-Null
# Unity must be closed for this project. The launcher waits and returns the editor exit code.
$arguments = @('-batchmode', '-quit', '-projectPath', ('"' + $projectRoot + '"'), '-buildTarget', 'Android', '-executeMethod', 'CoolestOrc.Editor.OrcsProjectTools.BuildAndroid', '-logFile', ('"' + $logFile + '"'))
$process = Start-Process -FilePath $UnityEditor -ArgumentList $arguments -Wait -PassThru -WindowStyle Hidden
if ($process.ExitCode -ne 0) { throw "Android build failed. See $logFile" }
$apk = Join-Path $projectRoot 'Builds/Android/CoolestOrc-dev.apk'
if (-not (Test-Path -LiteralPath $apk)) { throw "Unity exited without producing an APK. See $logFile" }
Write-Output $apk
