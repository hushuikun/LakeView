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
if ($target.ProcessName -ne 'LakeView') {throw 'Expected LakeView.exe'}
if (!('LakeViewGuiResources' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class LakeViewGuiResources {
    [DllImport("user32.dll")] public static extern int GetGuiResources(IntPtr handle,int flag);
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
$watch=[Diagnostics.Stopwatch]::StartNew()
try {
    while ($true) {
        $target.Refresh()
        if ($target.HasExited) {throw "LakeView exited. Samples: $log"}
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
        }
        if($Gpu) {
            $peak=$dedicated=$shared=$null
            $engines=@{}
            try {
                $rows=Get-CimInstance -ClassName Win32_PerfRawData_GPUPerformanceCounters_GPUEngine -Filter $filter -OperationTimeoutSec 5
                foreach($row in $rows) {
                    if(!$row.Name.StartsWith("pid_${ProcessId}_")) {continue}
                    $engines[$row.Name]=$row
                    $last=$previousEngines[$row.Name]
                    if(!$last -or $row.Timestamp_Sys100NS -le $last.Timestamp_Sys100NS -or $row.RunningTime -lt $last.RunningTime) {continue}
                    $busy=100.0*($row.RunningTime-$last.RunningTime)/($row.Timestamp_Sys100NS-$last.Timestamp_Sys100NS)
                    if($null -eq $peak -or $busy -gt $peak) {$peak=[Math]::Round($busy,2)}
                }
                $memory=Get-CimInstance -ClassName Win32_PerfRawData_GPUPerformanceCounters_GPUProcessMemory -Filter $filter -OperationTimeoutSec 5 |
                    Where-Object { $_.Name.StartsWith("pid_${ProcessId}_") }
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
        $sample | Export-Csv -LiteralPath $log -Append -Encoding UTF8 @csvOptions
        $sample
        $remaining=$Minutes*60-$elapsed
        if($remaining -le 0) {break}
        $delay=[Math]::Min([double]$IntervalSeconds,$remaining)-($watch.Elapsed.TotalSeconds-$elapsed)
        Start-Sleep -Milliseconds ([int][Math]::Ceiling(1000*[Math]::Max(0.1,$delay)))
    }
    Write-Host "Saved $log"
} finally {
    $target.Dispose()
}
