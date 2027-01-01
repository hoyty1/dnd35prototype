# Restarts the Unity editor on the checkout this script lies in and waits until it is ready again.
# Why: every domain reload of a long editor session grows slower (TST-037, docs/TESTING.md 3) and the editor's memory
# grows with every run, and a restart brings both back. The owner allowed agents to run this script on 2026-10-29.
#
# Usage (from the repository root):
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/restart_unity.ps1 [-WaitExitSeconds 90] [-WaitReadySeconds 600] [-NoStart] [-Status] [-IfOverGB 12 [-MinGrowthGB 4]]
#
# Which editor: only the one whose command line names this checkout as its project, matched by the whole path. Another
# checkout of the repository (a git worktree in another folder) has its own copy of this script and its own editor, and
# neither touches the other's. -Project names another checkout; leave it out.
#
# Steps: ask the editor to close (WM_CLOSE, the same as clicking the window's X), force-stop it and its asset import
# workers if it has not exited after -WaitExitSeconds, move a scene backup that a forced stop left behind out of Temp
# (with it the next start waits at a question nobody answers), reopen the project with Unity 6000.4.0f1 (it reopens the
# last scene), then wait until the window title shows the project and the editor log has been quiet for -QuietSeconds.
#   -Status       changes nothing: prints the editor's process id, its private memory and the log it writes.
#   -IfOverGB n   restarts only when the editor's private memory is n GB or more and, where this script started that
#                 editor, has grown by -MinGrowthGB (4) or more since then; otherwise it prints why not and exits 0.
#                 With no editor open it starts one.
#   -NoStart      stops the editor and does not reopen it.
#
# Memory right after a start (TST-065): the editor checks the program of every MCP connector that attaches to it, and
# when many attach in the same moment (one for every agent session open on the machine) each check costs about 1.3 GB
# that the editor never gives back: 30 GB with 21 of them on 2027-01-01, against 3 GB with none. A restart cannot cure
# that, it repeats it. So every start writes the editor's memory to Logs/editor-start-memory.txt, and -IfOverGB
# compares with that figure.
# Never run it while a scenario batch is queued (ScenarioBatchDriver keeps its queue in SessionState) or while an agent
# is in the middle of a Unity call. After it, check through the Unity MCP that Application.dataPath is this checkout's
# Assets folder and MainScene is the active scene.
#
# The editor log: the main checkout's editor writes Unity's own Editor.log. Two editors cannot share that file, so the
# editor of a second checkout (a clone whose origin is a folder on this machine, or a linked worktree, whose .git is a
# file) is started with -logFile and writes Logs/Editor.log in its checkout. The line "log:" of every run names the file.
#
# Exit codes: 0 ready (or nothing to do), 1 the old editor could not be stopped, 2 the new editor was not ready in
# time, 3 start failed.
# The editor's command line holds a Hub access token, so this script prints process ids only, never command lines.

param(
    [string]$Project = '',
    [int]$WaitExitSeconds = 90,
    [int]$WaitReadySeconds = 600,
    [int]$QuietSeconds = 15,
    [double]$IfOverGB = 0,
    [double]$MinGrowthGB = 4,
    [switch]$Status,
    [switch]$NoStart
)

$ErrorActionPreference = 'Stop'
if (-not $Project) { $Project = Split-Path -Parent $PSScriptRoot }
$project = [System.IO.Path]::GetFullPath($Project).TrimEnd('\', '/')
if (-not (Test-Path (Join-Path $project 'Assets')) -or -not (Test-Path (Join-Path $project 'ProjectSettings'))) {
    Write-Output "[restart_unity] $project is no Unity project (no Assets or ProjectSettings folder)"
    exit 3
}
$projectName = Split-Path -Leaf $project
$editor = 'F:\Unity\6000.4.0f1\Editor\Unity.exe'

# A second checkout is a linked worktree (its .git is a file) or a clone of a folder on this machine (the url of its
# remote "origin" is a local path, not an address).
function Test-SecondCheckout([string]$root) {
    $git = Join-Path $root '.git'
    if (Test-Path $git -PathType Leaf) { return $true }
    $config = Join-Path $git 'config'
    if (-not (Test-Path $config -PathType Leaf)) { return $false }
    $inOrigin = $false
    foreach ($line in Get-Content $config) {
        if ($line -match '^\s*\[') {
            $inOrigin = ($line -match '^\s*\[remote\s+"origin"\]')
            continue
        }
        if ($inOrigin -and $line -match '^\s*url\s*=\s*(.+?)\s*$') {
            return ($Matches[1] -match '^(?:[A-Za-z]:[\\/]|[\\/]|file:)')
        }
    }
    return $false
}

$secondCheckout = Test-SecondCheckout $project
if ($secondCheckout) {
    $editorLog = Join-Path $project 'Logs\Editor.log'
} else {
    $editorLog = Join-Path $env:LOCALAPPDATA 'Unity\Editor\Editor.log'
}
# The whole path and nothing after it: F:\X\Game must not match F:\X\Game2 or F:\X\Game\sub. Either slash is accepted.
$pathPattern = ([regex]::Escape($project)) -replace '\\\\', '[\\/]'
$projectPattern = '(?i)-projectpath"?\s+"?' + $pathPattern + '[\\/]?(?=["\s]|$)'

function Get-ProjectUnityProcesses {
    Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" |
        Where-Object { $_.CommandLine -and $_.CommandLine -match $projectPattern } |
        ForEach-Object {
            [pscustomobject]@{
                Id = [int]$_.ProcessId
                IsWorker = ($_.CommandLine -match '(?i)-batchMode')
            }
        }
}

function Get-PrivateGB([int]$id) {
    $p = Get-Process -Id $id -ErrorAction SilentlyContinue
    if ($p) { return [math]::Round($p.PrivateMemorySize64 / 1GB, 1) }
    return 0
}

# What the editor held right after this script started it: "<process id> <GB>", or -1 for an editor started otherwise.
$startRecord = Join-Path $project 'Logs\editor-start-memory.txt'
function Get-StartGB([int]$id) {
    if (-not (Test-Path $startRecord)) { return -1 }
    $parts = @((Get-Content $startRecord -TotalCount 1) -split '\s+')
    if ($parts.Count -ge 2 -and $parts[0] -eq "$id") {
        return [double]::Parse($parts[1], [cultureinfo]::InvariantCulture)
    }
    return -1
}

function Write-Step([string]$text) {
    Write-Output ("[restart_unity] {0:HH:mm:ss} {1}" -f (Get-Date), $text)
}

$running = @(Get-ProjectUnityProcesses)
$main = @($running | Where-Object { -not $_.IsWorker })

if ($Status) {
    if ($main.Count -eq 0) {
        Write-Step "status: no editor is open on $project"
    } else {
        foreach ($p in $main) {
            $startGB = Get-StartGB $p.Id
            $since = ''
            if ($startGB -ge 0) { $since = ", $startGB GB right after its start" }
            Write-Step ("status: editor pid {0} on {1}, private memory {2} GB{3}" -f $p.Id, $project, (Get-PrivateGB $p.Id), $since)
        }
    }
    Write-Step "log: $editorLog"
    exit 0
}

if ($IfOverGB -gt 0 -and $main.Count -gt 0) {
    $gb = ($main | ForEach-Object { Get-PrivateGB $_.Id } | Measure-Object -Maximum).Maximum
    if ($gb -lt $IfOverGB) {
        Write-Step ("editor memory {0} GB is under {1} GB; not restarted" -f $gb, $IfOverGB)
        Write-Step "log: $editorLog"
        exit 0
    }
    $startGB = ($main | ForEach-Object { Get-StartGB $_.Id } | Measure-Object -Maximum).Maximum
    if ($startGB -ge 0 -and $gb -lt ($startGB + $MinGrowthGB)) {
        Write-Step ("editor memory {0} GB is at or over {1} GB, but it held {2} GB right after its start and has grown by less than {3} GB since: a restart would not bring it lower; not restarted" -f $gb, $IfOverGB, $startGB, $MinGrowthGB)
        Write-Step "log: $editorLog"
        exit 0
    }
    Write-Step ("editor memory {0} GB is at or over {1} GB; restarting" -f $gb, $IfOverGB)
}

# 1. Stop the running editor.
if ($main.Count -eq 0) {
    Write-Step "no editor is open on $project"
} else {
    foreach ($p in $main) {
        Write-Step "asking editor pid $($p.Id) to close"
        $proc = Get-Process -Id $p.Id -ErrorAction SilentlyContinue
        if ($proc) { [void]$proc.CloseMainWindow() }
    }
    $deadline = (Get-Date).AddSeconds($WaitExitSeconds)
    while ((Get-Date) -lt $deadline -and @(Get-ProjectUnityProcesses | Where-Object { -not $_.IsWorker }).Count -gt 0) {
        Start-Sleep -Seconds 2
    }
    $left = @(Get-ProjectUnityProcesses | Where-Object { -not $_.IsWorker })
    if ($left.Count -gt 0) {
        Write-Step "editor still open after $WaitExitSeconds s; force-stopping pid $(($left | ForEach-Object { $_.Id }) -join ', ')"
        foreach ($p in $left) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
    } else {
        Write-Step 'editor closed'
    }
}

# Asset import workers normally exit with the editor; stop any that remain.
Start-Sleep -Seconds 3
$workers = @(Get-ProjectUnityProcesses | Where-Object { $_.IsWorker })
foreach ($p in $workers) {
    Write-Step "stopping leftover asset import worker pid $($p.Id)"
    Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
}
Start-Sleep -Seconds 2
if (@(Get-ProjectUnityProcesses).Count -gt 0) {
    Write-Step 'a Unity process on this project is still running'
    exit 1
}

if ($NoStart) {
    Write-Step 'stopped; -NoStart given, not reopening'
    exit 0
}

# 2. A forced stop in Play mode leaves Temp\__Backupscenes, and the next start then waits at the question "Recovering
#    Scene Backups" until somebody answers it. The folder alone is enough, so it is moved out of Temp, never deleted.
$backup = Join-Path $project 'Temp\__Backupscenes'
if (Test-Path $backup) {
    $keep = Join-Path $project ('Logs\recovered-scene-backups\{0:yyyyMMdd-HHmmss}' -f (Get-Date))
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $keep) | Out-Null
    Move-Item -Path $backup -Destination $keep
    Write-Step "moved a scene backup of a forced stop to $keep"
}

# 3. Reopen the project.
$started = Get-Date
$startArgs = @('-projectPath', "`"$project`"")
if ($secondCheckout) {
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $editorLog) | Out-Null
    $startArgs += @('-logFile', "`"$editorLog`"")
}
try {
    $proc = Start-Process -FilePath $editor -ArgumentList $startArgs -PassThru
} catch {
    Write-Step "could not start the editor: $($_.Exception.Message)"
    exit 3
}
Write-Step "started editor pid $($proc.Id)"
Write-Step "log: $editorLog"

# 4. Wait until the window shows the project and the editor log (rewritten at start) has been quiet.
$deadline = $started.AddSeconds($WaitReadySeconds)
$lastLength = -1
$quietSince = $null
$title = ''
$titlePattern = [regex]::Escape($projectName)
while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 3
    $live = Get-Process -Id $proc.Id -ErrorAction SilentlyContinue
    if (-not $live) {
        Write-Step 'the new editor exited during start-up'
        exit 3
    }
    $title = $live.MainWindowTitle
    $logItem = Get-Item $editorLog -ErrorAction SilentlyContinue
    # LastWriteTime, not CreationTime: Windows file-name tunneling can carry the old log's creation time over.
    if (-not $logItem -or $logItem.LastWriteTime -lt $started -or $title -notmatch $titlePattern) {
        $quietSince = $null
        continue
    }
    # The title can stop matching for a moment and match again with the log's length unchanged: then the quiet time
    # starts over here, it is not measured from nothing.
    if ($logItem.Length -ne $lastLength -or $null -eq $quietSince) {
        $lastLength = $logItem.Length
        $quietSince = Get-Date
        continue
    }
    if (((Get-Date) - $quietSince).TotalSeconds -ge $QuietSeconds) {
        $reload = Select-String -Path $editorLog -SimpleMatch 'Domain Reload Profiling:' -ErrorAction SilentlyContinue | Select-Object -Last 1
        $readyGB = Get-PrivateGB $proc.Id
        Set-Content -Path $startRecord -Encoding ascii -Value ([string]::Format([cultureinfo]::InvariantCulture, '{0} {1}', $proc.Id, $readyGB))
        Write-Step ("ready after {0:N0} s; window: {1}; private memory {2} GB" -f ((Get-Date) - $started).TotalSeconds, $title, $readyGB)
        if ($reload) { Write-Step ("last reload: {0}" -f $reload.Line.Trim()) }
        exit 0
    }
}

Write-Step ("not ready after {0} s; window: {1}" -f $WaitReadySeconds, $title)
exit 2
