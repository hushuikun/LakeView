# Observe an existing process without opening UI or changing the desktop.
[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][int]$ProcessId,
    [ValidateRange(1,1440)][int]$Minutes=60,
    [ValidateRange(1,60)][int]$IntervalSeconds=30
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
$watch=[Diagnostics.Stopwatch]::StartNew()
try {
    while ($true) {
        $target.Refresh()
        if ($target.HasExited) {throw "LakeView exited. Samples: $log"}
        $sample=[pscustomobject]@{
            Seconds=[int]$watch.Elapsed.TotalSeconds
            PrivateMiB=[Math]::Round($target.PrivateMemorySize64 / 1MB,1)
            WorkingMiB=[Math]::Round($target.WorkingSet64 / 1MB,1)
            Handles=$target.HandleCount
            Gdi=[LakeViewGuiResources]::GetGuiResources($target.Handle,0)
            User=[LakeViewGuiResources]::GetGuiResources($target.Handle,1)
            CpuSeconds=[Math]::Round($target.TotalProcessorTime.TotalSeconds,2)
            Responding=$target.Responding
        }
        $sample | Export-Csv -LiteralPath $log -Append -Encoding UTF8 @csvOptions
        $sample
        $remaining=$Minutes*60-$watch.Elapsed.TotalSeconds
        if($remaining -le 0) {break}
        Start-Sleep -Milliseconds ([int][Math]::Ceiling(1000*[Math]::Min([double]$IntervalSeconds,$remaining)))
    }
    Write-Host "Saved $log"
} finally {
    $target.Dispose()
}
