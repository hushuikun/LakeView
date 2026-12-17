# Observe an existing process without opening UI or changing the desktop.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][int]$ProcessId,
    [ValidateRange(1,1440)][int]$Minutes=60,
    [ValidateRange(1,60)][int]$IntervalSeconds=30,
    [switch]$Gpu
)
$ErrorActionPreference='Stop'
$target=Get-Process -Id $ProcessId
if ($target.ProcessName -notin 'LakeView','SeasonsOnTheLine','FourSeasonsFishing') {throw 'Expected FourSeasonsFishing.exe'}
if (!('LakeViewGuiResources' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class LakeViewGuiResources {
    [DllImport("user32.dll")] public static extern int GetGuiResources(IntPtr handle,int flag);
    // WTSINFOEXW on x64: 4-byte level, 4 bytes padding, then
    // the level-one session ID, connection state and lock flags.
    [DllImport("wtsapi32.dll")] static extern bool WTSQuerySessionInformationW(IntPtr server,int session,int info,out IntPtr buffer,out int bytes);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr buffer);
    public static int LockFlag()
    {
        IntPtr data; int length;
        if(!WTSQuerySessionInformationW(IntPtr.Zero,-1,25,out data,out length)) return -1;
        try {return length>=20 && Marshal.ReadInt32(data)==1 ? Marshal.ReadInt32(data,16) : -1;}
        finally {WTSFreeMemory(data);}
    }
}
'@
}
$dir=Join-Path (Split-Path $PSScriptRoot) 'dist'
[void][IO.Directory]::CreateDirectory($dir)
$log=Join-Path $dir ("stability-{0}-{1}.csv" -f $ProcessId,(Get-Date -Format 'yyyyMMdd-HHmmss'))
$csvOptions=@{}
if($PSVersionTable.PSVersion.Major -lt 6) { $csvOptions.NoTypeInformation=$true }
# Use raw 100 ns counters over the full interval. A short instantaneous
# reading can miss an entire low-FPS frame. Keep adapters and engines separate.
$previousEngines=@{}
$filter="Name LIKE 'pid_${ProcessId}_%'"
$previousCpu=$null
$previousTime=0
$report=[IO.Path]::ChangeExtension($log,'summary.json')
$summary=[ordered]@{
    ProcessId=$ProcessId
    StartedUtc=[DateTimeOffset]::UtcNow.ToString('o')
    RequestedMinutes=$Minutes
    IntervalSeconds=$IntervalSeconds
    State='Running'
    Samples=0
    MaxGapSeconds=0
    LongGaps=0
    UnresponsiveSamples=0
    GpuSamples=0
    LockedSamples=0
    First=$null
    Last=$null
    Peak=[ordered]@{}
}
$summary | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $report -Encoding UTF8
$watch=[Diagnostics.Stopwatch]::StartNew()
try {
    while ($true) {
        $target.Refresh()
        if ($target.HasExited) {throw "Four Seasons Fishing exited. Samples: $log"}
        $elapsed=$watch.Elapsed.TotalSeconds
        $cpu=$target.TotalProcessorTime.TotalSeconds
        $percent=$null
        if($null -ne $previousCpu -and $elapsed -gt $previousTime) {
            $percent=[Math]::Round(100*($cpu-$previousCpu)/($elapsed-$previousTime)/[Environment]::ProcessorCount,3)
        }
        $previousCpu=$cpu
        $previousTime=$elapsed
        $sample=[pscustomobject]@{
            Seconds=[int]$elapsed
            PrivateMiB=[Math]::Round($target.PrivateMemorySize64 / 1MB,1)
            WorkingMiB=[Math]::Round($target.WorkingSet64 / 1MB,1)
            Handles=$target.HandleCount
            Gdi=[LakeViewGuiResources]::GetGuiResources($target.Handle,0)
            User=[LakeViewGuiResources]::GetGuiResources($target.Handle,1)
            CpuSeconds=[Math]::Round($cpu,2)
            CpuPercent=$percent
            Responding=$target.Responding
            SessionState=switch([LakeViewGuiResources]::LockFlag()) {0 {"Locked"} 1 {"Unlocked"} default {"Unknown"}}
        }
        if($Gpu) {
            $peak=$dedicated=$shared=$null
            $engines=@{}
            try {
                # Read raw PDH counters directly. The CIM provider sometimes times
                # out at the lock screen. Keep CIM as a fallback for localized paths.
                try {
                    $paths=@("\GPU Engine(pid_${ProcessId}_*)\Running Time",
                        "\GPU Process Memory(pid_${ProcessId}_*)\Shared Usage",
                        "\GPU Process Memory(pid_${ProcessId}_*)\Dedicated Usage")
                    $counters=(Get-Counter -Counter $paths -ErrorAction Stop).CounterSamples
                    $rows=foreach($counter in $counters) {
                        if($counter.Path.EndsWith('\running time',[StringComparison]::OrdinalIgnoreCase)) {
                            [pscustomobject]@{Name=$counter.InstanceName; RunningTime=$counter.RawValue; Timestamp_Sys100NS=$counter.Timestamp100NSec}
                        }
                    }
                    $dedicated=[Math]::Round((($counters | Where-Object Path -Like '*\dedicated usage' | Measure-Object RawValue -Sum).Sum)/1MB,1)
                    $shared=[Math]::Round((($counters | Where-Object Path -Like '*\shared usage' | Measure-Object RawValue -Sum).Sum)/1MB,1)
                    $memory=$null
                } catch {
                    $rows=Get-CimInstance -ClassName Win32_PerfRawData_GPUPerformanceCounters_GPUEngine -Filter $filter -OperationTimeoutSec 5
                    $memory=Get-CimInstance -ClassName Win32_PerfRawData_GPUPerformanceCounters_GPUProcessMemory -Filter $filter -OperationTimeoutSec 5 |
                        Where-Object { $_.Name.StartsWith("pid_${ProcessId}_") }
                }
                foreach($row in $rows) {
                    if(!$row.Name.StartsWith("pid_${ProcessId}_")) {continue}
                    $engines[$row.Name]=$row
                    $last=$previousEngines[$row.Name]
                    if(!$last -or $row.Timestamp_Sys100NS -le $last.Timestamp_Sys100NS -or $row.RunningTime -lt $last.RunningTime) {continue}
                    $busy=100.0*($row.RunningTime-$last.RunningTime)/($row.Timestamp_Sys100NS-$last.Timestamp_Sys100NS)
                    if($null -eq $peak -or $busy -gt $peak) {$peak=[Math]::Round($busy,2)}
                }
                if($memory) {
                    $dedicated=[Math]::Round(($memory | Measure-Object DedicatedUsage -Sum).Sum/1MB,1)
                    $shared=[Math]::Round(($memory | Measure-Object SharedUsage -Sum).Sum/1MB,1)
                }
            } catch {
                if(!$warned) { Write-Warning "GPU counters unavailable: $_"; $warned=$true }
            }
            $previousEngines=$engines
            $sample | Add-Member -NotePropertyMembers ([ordered]@{
                GpuBusiestPercent=$peak
                GpuDedicatedMiB=$dedicated
                GpuSharedMiB=$shared
            })
        }
        if($null -eq $summary.First) { $summary.First=$sample }
        if($null -ne $summary.Last) {
            $gap=$sample.Seconds-$summary.Last.Seconds
            $summary.MaxGapSeconds=[Math]::Max([int]$summary.MaxGapSeconds,[int]$gap)
            if($gap -gt $IntervalSeconds*2) { $summary.LongGaps++ }
        }
        $summary.Samples++
        if($sample.SessionState -eq 'Locked') { $summary.LockedSamples++ }
        if(!$sample.Responding) { $summary.UnresponsiveSamples++ }
        if($Gpu -and $null -ne $sample.GpuBusiestPercent) { $summary.GpuSamples++ }
        foreach($key in 'PrivateMiB','WorkingMiB','Handles','Gdi','User','CpuPercent','GpuBusiestPercent','GpuDedicatedMiB','GpuSharedMiB') {
            if($null -ne $sample.$key -and ($null -eq $summary.Peak[$key] -or $sample.$key -gt $summary.Peak[$key])) {
                $summary.Peak[$key]=$sample.$key
            }
        }
        $summary.Last=$sample
        $sample | Export-Csv -LiteralPath $log -Append -Encoding UTF8 @csvOptions
        $sample
        $remaining=$Minutes*60-$elapsed
        if($remaining -le 0) {break}
        $delay=[Math]::Min([double]$IntervalSeconds,$remaining)-($watch.Elapsed.TotalSeconds-$elapsed)
        Start-Sleep -Milliseconds ([int][Math]::Ceiling(1000*[Math]::Max(0.1,$delay)))
    }
    $summary.State=if($summary.LongGaps -or $summary.UnresponsiveSamples -or ($Gpu -and !$summary.GpuSamples) -or $summary.LockedSamples -eq $summary.Samples){'Review'}else{'Completed'}
    Write-Host "Saved $log"
} catch {
    $summary.State='Interrupted'
    $summary.Error=$_.Exception.Message
    throw
} finally {
    $target.Dispose()
    $summary.FinishedUtc=[DateTimeOffset]::UtcNow.ToString('o')
    $summary | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $report -Encoding UTF8
}
