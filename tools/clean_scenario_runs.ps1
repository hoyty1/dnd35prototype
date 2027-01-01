# Lists the scenario run folders in Logs/Scenarios that are no longer needed and, on a second call, deletes them.
# Why: the harness writes about 2.5 GB a day in a busy week, and nothing else removes it (docs/TESTING.md 3.5,
# "Cleaning up old runs"; the rule is the owner's, 2027-01-01).
#
# Usage (from the repository root):
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/clean_scenario_runs.ps1
#       Deletes nothing. Says what would stay, why, and what would go, and writes both as a plan to
#       Logs/ScenarioCleanup/<time>/ (keep.tsv, delete.txt).
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/clean_scenario_runs.ps1 -Go -Plan <that folder>
#       Deletes the runs of that plan FOR GOOD (no Recycle Bin). Only after the owner has seen the list and said yes.
#       Takes minutes to an hour, so run it in the background. Safe to stop (a file named STOP in the plan folder) and
#       to call again: a folder that is gone counts as done.
#
# A run stays when
#   1. tools/tests/scenario-baseline.txt names it, or the soak or campaign batch it belongs to;
#   2. an entry in docs/issues/*.md cites it: in full, short ("-105429"), in a range ("20261125-131706 to -131851") or
#      through its soak or campaign batch;
#   3. it was made in the last -KeepDays days, by its name.
# -Go asks all three again and leaves a run of the plan that has become needed since. Only folders directly in
# Logs/Scenarios named YYYYMMDD-HHMMSS can be listed; the loose files there, links, and the rest of Logs are never touched.
#
# Exit codes: 0 done, 1 refused (the reason is printed), 2 some folders could not be deleted, 3 stopped by the STOP file.

param(
    [switch]$Go,
    [string]$Plan,
    [ValidateRange(1, 3650)][int]$KeepDays = 3,
    [ValidateRange(1, 32)][int]$Threads = 8,
    [string]$Repo = (Split-Path -Parent $PSScriptRoot)   # another tree only for testing this script
)

$ErrorActionPreference = 'Stop'
$markGB = 20   # over this, a cleanup is due

function Stop-Refused([string]$why) {
    Write-Output "REFUSED, nothing deleted: $why"
    exit 1
}

$Repo = (Resolve-Path -LiteralPath $Repo).ProviderPath.TrimEnd('\')
$root = Join-Path $Repo 'Logs\Scenarios'
$baselineFile = Join-Path $Repo 'tools\tests\scenario-baseline.txt'
$issuesDir = Join-Path $Repo 'docs\issues'
$runRx = '^20[0-9]{6}-[0-9]{6}$'
foreach ($needed in $root, $baselineFile, $issuesDir) {
    if (-not (Test-Path -LiteralPath $needed)) { Stop-Refused "$needed does not exist" }
}
foreach ($folder in (Join-Path $Repo 'Logs'), $root) {
    if ((Get-Item -LiteralPath $folder -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { Stop-Refused "$folder is a link" }
}
if ($Go -and -not $Plan) { Stop-Refused '-Go needs -Plan <folder>: list first, show the list to the owner, then delete that plan' }
if ($Plan -and -not $Go) { Stop-Refused '-Plan is only for -Go; without -Go the script writes a new plan' }

# A batch or a run that is going on. Its own runs are young enough to stay, but the disk load would skew its timings.
function Get-ActiveRun {
    $batch = Join-Path $root 'batch.json'
    if (Test-Path -LiteralPath $batch) {
        $state = ([IO.File]::ReadAllText($batch) | ConvertFrom-Json).state
        if ($state -ne 'idle') { return "a batch is $state (Logs/Scenarios/batch.json)" }
    }
    foreach ($id in @($runs | Select-Object -Last 3)) {
        $file = Join-Path $root "$id\status.json"
        if (-not (Test-Path -LiteralPath $file)) { continue }
        $status = [IO.File]::ReadAllText($file) | ConvertFrom-Json
        $age = (Get-Date) - (Get-Item -LiteralPath $file).LastWriteTime
        if ($status.state -notin 'done', 'interrupted' -and $age.TotalMinutes -lt 10) { return "run $id is $($status.state)" }
    }
}

# --- The runs on disk, and what an ID stands for ---
$runs = @([IO.Directory]::GetDirectories($root) | ForEach-Object { Split-Path -Leaf $_ } | Where-Object { $_ -cmatch $runRx } | Sort-Object)
$onDisk = New-Object 'System.Collections.Generic.HashSet[string]' (, [string[]]$runs)

$reports = @{}
function Get-ReportRuns([string]$id) {
    # The runs that the loose reports of this batch or merge name; $null when it has no report.
    if (-not $reports.ContainsKey($id)) {
        $found = $null
        foreach ($kind in 'soak', 'campaign', 'soak-report') {
            $file = Join-Path $root "$kind-$id.json"
            if (-not (Test-Path -LiteralPath $file)) { continue }
            if ($null -eq $found) { $found = New-Object 'System.Collections.Generic.HashSet[string]' }
            foreach ($m in [regex]::Matches([IO.File]::ReadAllText($file), '"(20[0-9]{6}-[0-9]{6})"')) {
                if ($m.Groups[1].Value -ne $id) { [void]$found.Add($m.Groups[1].Value) }
            }
        }
        $reports[$id] = $found
    }
    if ($null -ne $reports[$id]) { , @($reports[$id]) }
}

$why = @{}   # run ID -> the reasons to keep it
function Add-Reason([string]$id, [string]$reason) {
    if (-not $onDisk.Contains($id)) { return }
    if (-not $why.ContainsKey($id)) { $why[$id] = New-Object 'System.Collections.Generic.List[string]' }
    if (-not $why[$id].Contains($reason)) { $why[$id].Add($reason) }
}

# --- 1. The baseline ---
$faults = @(); $named = 0; $lineNo = 0
foreach ($line in [IO.File]::ReadAllLines($baselineFile)) {
    $lineNo++
    if ($line.Trim() -eq '' -or $line.TrimStart().StartsWith('#')) { continue }
    $m = [regex]::Match($line, '^\s*(20[0-9]{6}-[0-9]{6})(?:\s+(.*?))?\s*$')
    if (-not $m.Success) { $faults += "line ${lineNo} does not start with a full ID: $line"; continue }
    $named++
    $id = $m.Groups[1].Value
    $reason = "baseline: $($m.Groups[2].Value)"
    $batchRuns = Get-ReportRuns $id
    if (-not $onDisk.Contains($id) -and $null -eq $batchRuns) { $faults += "line ${lineNo}: $id is neither a run folder nor a batch with a report"; continue }
    Add-Reason $id $reason
    if ($null -ne $batchRuns) {
        if ($batchRuns.Count -eq 0) { $faults += "line ${lineNo}: the report of batch $id names no run" }
        foreach ($r in $batchRuns) {
            if ($onDisk.Contains($r)) { Add-Reason $r $reason } else { $faults += "line ${lineNo}: run $r of batch $id is not on disk" }
        }
    }
}
if ($named -eq 0) { $faults += 'it names no run' }
if ($faults.Count) { Stop-Refused ("tools/tests/scenario-baseline.txt needs a correction`n  " + ($faults -join "`n  ")) }

# --- 2. The open issues (a fixed issue has no entry) ---
$issueFiles = @(Get-ChildItem -LiteralPath $issuesDir -Filter '*.md' -File | Sort-Object Name)
if ($issueFiles.Count -eq 0) { Stop-Refused "$issuesDir holds no issue file" }
$token = New-Object regex '(?<![0-9-])(20[0-9]{6})-([0-9]{6})(?![0-9])|(?<![\w.])-([0-9]{6})(?![0-9])'
$between = New-Object regex '^[`\s]*(to|through|until|-|\u2013)[`\s]*$'
$lost = New-Object 'System.Collections.Generic.SortedDictionary[string,string]'
foreach ($file in $issueFiles) {
    $entry = $file.Name; $day = $null
    foreach ($line in [IO.File]::ReadAllLines($file.FullName)) {
        $head = [regex]::Match($line, '^\s*[-*]\s+\*\*([A-Z]+-[0-9]+)\*\*')
        if ($head.Success) { $entry = $head.Groups[1].Value; $day = $null }
        $last = $null; $lastEnd = 0
        foreach ($m in $token.Matches($line)) {
            if ($m.Groups[1].Success) { $day = $m.Groups[1].Value; $id = "$day-$($m.Groups[2].Value)" }
            elseif ($day) { $id = "$day-$($m.Groups[3].Value)" }
            else { continue }
            $batchRuns = Get-ReportRuns $id
            Add-Reason $id "issue $entry"
            foreach ($r in @($batchRuns)) { if ($r) { Add-Reason $r "issue $entry" } }
            if ($m.Groups[1].Success -and -not $onDisk.Contains($id) -and $null -eq $batchRuns) { $lost[$id] = $entry }
            if ($last -and $between.IsMatch($line.Substring($lastEnd, $m.Index - $lastEnd))) {
                foreach ($r in $runs) {
                    if ([string]::CompareOrdinal($r, $last) -ge 0 -and [string]::CompareOrdinal($r, $id) -le 0) { Add-Reason $r "issue $entry" }
                }
            }
            $last = $id; $lastEnd = $m.Index + $m.Length
        }
    }
}

# --- 3. The last days ---
$since = (Get-Date).AddDays(-$KeepDays).ToString('yyyyMMdd-HHmmss')
foreach ($r in $runs) { if ([string]::CompareOrdinal($r, $since) -ge 0) { Add-Reason $r "made in the last $KeepDays days" } }

$goes = @($runs | Where-Object { -not $why.ContainsKey($_) })

Add-Type -TypeDefinition @'
using System; using System.Collections.Concurrent; using System.Collections.Generic; using System.IO;
using System.Runtime.InteropServices; using System.Threading; using System.Threading.Tasks;
public static class RunFolders {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
  struct FD { public uint attr; public long c, a, w; public uint hi, lo, r0, r1;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string alt; }
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr FindFirstFileExW(string p, int info, out FD d, int op, IntPtr f, int flags);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool FindNextFileW(IntPtr h, out FD d);
  [DllImport("kernel32.dll")] static extern bool FindClose(IntPtr h);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool DeleteFileW(string p);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool RemoveDirectoryW(string p);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetFileAttributesW(string p, uint a);
  [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern uint GetFileAttributesW(string p);
  public static long Runs, Gone, Files, Bytes, Failed; static readonly object L = new object();
  class C { public long files, bytes; public string err; }
  // One walk for counting and deleting. It goes only into real directories: a link or junction is never entered or
  // removed; it is reported, and its run folder stays.
  static void Walk(string dir, C c, bool delete) {
    FD d; IntPtr h = FindFirstFileExW(dir + "\\*", 1, out d, 0, IntPtr.Zero, 2);
    if (h == new IntPtr(-1)) { c.err = c.err ?? "cannot list " + dir + " (" + Marshal.GetLastWin32Error() + ")"; return; }
    var subs = new List<string>();
    try { do {
      if (d.name == "." || d.name == ".." || d.name.Length == 0) continue;
      string p = dir + "\\" + d.name;
      if ((d.attr & 0x400) != 0) { c.err = c.err ?? "link left alone: " + p; continue; }
      if ((d.attr & 0x10) != 0) { subs.Add(p); continue; }
      if (delete) {
        if ((d.attr & 1) != 0) SetFileAttributesW(p, 0x80);
        if (!DeleteFileW(p)) { c.err = c.err ?? "cannot delete " + p + " (" + Marshal.GetLastWin32Error() + ")"; continue; }
      }
      c.files++; c.bytes += ((long)d.hi << 32) | d.lo;
    } while (FindNextFileW(h, out d)); } finally { FindClose(h); }
    foreach (var s in subs) {
      Walk(s, c, delete);
      if (delete && !RemoveDirectoryW(s)) c.err = c.err ?? "cannot remove " + s + " (" + Marshal.GetLastWin32Error() + ")";
    }
  }
  public static ConcurrentDictionary<string, long[]> Sizes(string root, string[] ids, int threads) {
    var all = new ConcurrentDictionary<string, long[]>();
    Parallel.ForEach(ids, new ParallelOptions { MaxDegreeOfParallelism = threads }, id => {
      var c = new C(); Walk(root + "\\" + id, c, false); all[id] = new[] { c.files, c.bytes }; });
    return all;
  }
  public static void Delete(string root, string[] ids, string log, string stop, int threads) {
    using (var w = new StreamWriter(log, true) { AutoFlush = true })
      Parallel.ForEach(Partitioner.Create(ids, EnumerablePartitionerOptions.NoBuffering), new ParallelOptions { MaxDegreeOfParallelism = threads }, (id, st) => {
        if (File.Exists(stop)) { st.Stop(); return; }
        string p = root + "\\" + id; uint a = GetFileAttributesW(p); string line;
        if (a == 0xFFFFFFFF) { Interlocked.Increment(ref Gone); return; }
        if ((a & 0x10) == 0 || (a & 0x400) != 0) { Interlocked.Increment(ref Failed); line = "FAILED\t" + id + "\t0\t0\tnot a plain folder"; }
        else {
          var c = new C(); Walk(p, c, true);
          if (c.err == null && !RemoveDirectoryW(p)) c.err = "cannot remove the run folder (" + Marshal.GetLastWin32Error() + ")";
          Interlocked.Add(ref Files, c.files); Interlocked.Add(ref Bytes, c.bytes);
          if (c.err == null) Interlocked.Increment(ref Runs); else Interlocked.Increment(ref Failed);
          line = (c.err == null ? "deleted\t" : "FAILED\t") + id + "\t" + c.files + "\t" + c.bytes + "\t" + c.err;
        }
        lock (L) w.WriteLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + line);
      });
  }
}
'@
[System.Diagnostics.Process]::GetCurrentProcess().PriorityClass = 'BelowNormal'
$active = Get-ActiveRun

# --- Listing ---
if (-not $Go) {
    $sizes = [RunFolders]::Sizes($root, [string[]]$runs, $Threads)
    function Get-GB([string[]]$ids) { $sum = 0L; foreach ($r in $ids) { $sum += $sizes[$r][1] }; $sum / 1GB }
    $total = Get-GB $runs
    $keeps = @($runs | Where-Object { $why.ContainsKey($_) })
    $mark = if ($total -ge $markGB) { "over the $markGB GB mark, a cleanup is due" } else { "under the $markGB GB mark" }
    '{0}: {1} runs, {2:N2} GB ({3})' -f $root, $runs.Count, $total, $mark
    'Keep {0} runs, {1:N2} GB (a run can have more than one reason):' -f $keeps.Count, (Get-GB $keeps)
    foreach ($group in @('baseline:', 'named in tools/tests/scenario-baseline.txt'), @('issue ', 'cited by an entry in docs/issues'), @('made in', "made in the last $KeepDays days")) {
        $ids = @($keeps | Where-Object { @($why[$_] | Where-Object { $_.StartsWith($group[0]) }).Count })
        '  {0,5} runs {1,8:N2} GB  {2}' -f $ids.Count, (Get-GB $ids), $group[1]
    }
    'Delete {0} runs, {1:N2} GB' -f $goes.Count, (Get-GB $goes)
    $newest = @($keeps | Where-Object { @($why[$_] | Where-Object { $_.StartsWith('baseline:') }).Count })[-1]
    $after = @($goes | Where-Object { [string]::CompareOrdinal($_, $newest) -gt 0 })
    if ($after.Count) {
        "WARNING: $($after.Count) of the runs to delete are newer than the newest baseline run, $newest. Was tools/tests/scenario-baseline.txt updated after the last full set (docs/TESTING.md 3.2)? If not, do that first and list again."
    }
    if ($lost.Count) {
        "Cited by an issue but not found as a run or a batch report ($($lost.Count)); gone already, or the batch ID of a rules or smoke batch, whose run must then be cited itself:"
        foreach ($id in $lost.Keys) { "  $id  $($lost[$id])" }
    }
    if ($active) { "Note: $active; -Go would refuse now." }
    if ($goes.Count -eq 0) { 'Nothing to delete, no plan written.'; exit 0 }
    $planDir = Join-Path $Repo ('Logs\ScenarioCleanup\' + (Get-Date).ToString('yyyyMMdd-HHmmss'))
    [void][IO.Directory]::CreateDirectory($planDir)
    [IO.File]::WriteAllLines("$planDir\keep.tsv", [string[]](@("run`tfiles`tbytes`treasons") + @($keeps | ForEach-Object { "$_`t$($sizes[$_][0])`t$($sizes[$_][1])`t$($why[$_] -join '; ')" })))
    [IO.File]::WriteAllLines("$planDir\delete.txt", [string[]](@("# $root") + $goes))
    "Plan: $planDir (keep.tsv, delete.txt). Nothing was deleted."
    'After the owner has agreed to this list, delete it for good with:'
    "  powershell -NoProfile -ExecutionPolicy Bypass -File tools/clean_scenario_runs.ps1 -Go -Plan `"$planDir`""
    exit 0
}

# --- Deleting ---
$Plan = (Resolve-Path -LiteralPath $Plan).ProviderPath.TrimEnd('\')
$listFile = Join-Path $Plan 'delete.txt'
if (-not (Test-Path -LiteralPath $listFile)) { Stop-Refused "$listFile does not exist" }
$lines = @([IO.File]::ReadAllLines($listFile) | Where-Object { $_ })
if ($lines.Count -eq 0 -or $lines[0] -ne "# $root") { Stop-Refused "the plan was not made for $root" }
$planned = @($lines | Select-Object -Skip 1 | Select-Object -Unique)
$bad = @($planned | Where-Object { $_ -cnotmatch $runRx })
if ($planned.Count -eq 0 -or $bad.Count) { Stop-Refused "the plan names $(if ($bad.Count) { "'$($bad[0])', not a run ID" } else { 'no run' })" }
if ($active) { Stop-Refused $active }
$stop = Join-Path $Plan 'STOP'
if (Test-Path -LiteralPath $stop) { Stop-Refused "$stop exists; remove it to go on" }

$spared = @($planned | Where-Object { $why.ContainsKey($_) })
foreach ($r in $spared) { "left alone, needed by now: $r ($($why[$r] -join '; '))" }
$todo = @($planned | Where-Object { -not $why.ContainsKey($_) })
"deleting $($todo.Count) of the plan's $($planned.Count) runs"
$clock = [Diagnostics.Stopwatch]::StartNew()
if ($todo.Count) { [RunFolders]::Delete($root, [string[]]$todo, (Join-Path $Plan 'log.tsv'), $stop, $Threads) }
'deleted {0} | already gone {1} | left alone {2} | failed {3} | files {4} | {5:N2} GB | {6:N0} s' -f [RunFolders]::Runs, [RunFolders]::Gone, $spared.Count, [RunFolders]::Failed, [RunFolders]::Files, ([RunFolders]::Bytes / 1GB), $clock.Elapsed.TotalSeconds
if ([RunFolders]::Failed) { "the FAILED lines of $Plan\log.tsv say why" }
if (Test-Path -LiteralPath $stop) { 'stopped by the STOP file; remove it and call again to go on'; exit 3 }
if ([RunFolders]::Failed) { exit 2 }
exit 0
