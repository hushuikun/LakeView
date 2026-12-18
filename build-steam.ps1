# Offline staging only. Never log in to Steam, run steamcmd, upload or set a branch live.
[CmdletBinding(DefaultParameterSetName='Build')]
param(
    [Parameter(ParameterSetName='Build')][uint32]$AppId,
    [Parameter(ParameterSetName='Build')][uint32]$DepotId,
    [Parameter(ParameterSetName='Verify',Mandatory=$true)][switch]$VerifyOnly
)
$ErrorActionPreference='Stop'
if (($PSBoundParameters.ContainsKey('AppId') -or $PSBoundParameters.ContainsKey('DepotId')) -and
    (!$AppId -or !$DepotId)) { throw 'Supply both positive Steamworks IDs, or omit both.' }

$root=Join-Path $PSScriptRoot 'dist\steam'
$content=Join-Path $root 'content'
$manifest=Join-Path $root 'SHA256SUMS'
$exe='FourSeasonsFishing.exe'
$allowed=@($exe,'usage.md','weather.en.md','weather.zh-Hant.md',
           'LICENSE.txt','HYG-NOTICE.txt','WEATHER-NOTICE.txt','UNICODE-LICENSE.txt')

function Assert-DepotFiles {
    $items=@(Get-ChildItem -LiteralPath $content -Force)
    foreach ($item in $items) {
        if ($item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            $allowed -cnotcontains $item.Name -or !$item.Length) {
            throw "Unexpected or empty depot entry: $($item.Name)"
        }
    }
    if ($items.Count -ne $allowed.Count) { throw 'Missing files in Steam depot' }
}

function Get-DepotHashes {
    foreach ($name in $allowed) {
        $digest=(Get-FileHash -Algorithm SHA256 -LiteralPath (Join-Path $content $name)).Hash
        "$digest  $name"
    }
}

function Assert-GameBinary {
    $path=Join-Path $content $exe
    $bytes=[IO.File]::ReadAllBytes($path)
    $pe=[BitConverter]::ToInt32($bytes,60)
    if ([BitConverter]::ToUInt32($bytes,$pe) -ne 0x4550 -or
        [BitConverter]::ToUInt16($bytes,$pe+4) -ne 0x8664 -or
        [BitConverter]::ToUInt16($bytes,$pe+92) -ne 2) { throw 'Expected Windows x64 GUI binary' }
    if ([Diagnostics.FileVersionInfo]::GetVersionInfo($path).ProductName -notlike '*Four Seasons Fishing*') {
        throw 'Product name mismatch'
    }
    $assembly=[Reflection.Assembly]::Load($bytes)
    if ($assembly.GetName().Name -cne 'FourSeasonsFishing' -or $assembly.EntryPoint.DeclaringType.Name -ne 'Bootstrap') {
        throw 'Wrong executable'
    }
    $resources=$assembly.GetManifestResourceNames()
    foreach ($name in @('astronomy.dll','HYG.bin','cities.gz','ui.tsv','Lake.frag','fish.png','fish.txt','tackle.png','water-cards.jpg',
                        'seats.png','bare.png','sea-bare.png','estuary-bank.png','stream-bank.png','coast.png','stream.png','estuary.png','terrain.png','woods.png','noise.png',
                        'LakeView.ico','Bite.ico','rig-0.png','rig-1.png','rig-2.png','rig-3.png','bait-dishes.png')) {
        if ($resources -cnotcontains $name) { throw "Missing embedded resource: $name" }
    }
}

if ($VerifyOnly) {
    Assert-DepotFiles
    if (((Get-DepotHashes) -join "|") -cne ((Get-Content -LiteralPath $manifest) -join "|")) {
        throw 'Steam depot hashes differ from SHA256SUMS'
    }
    Assert-GameBinary
    Write-Output "PASS: x64 game, resources, $($allowed.Count) files and hashes"
    return
}

foreach ($folder in @($root,$content,"$root\scripts","$root\output")) {
    $directory=[IO.Directory]::CreateDirectory($folder)
    if ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link: $folder" }
}
if (Get-ChildItem -LiteralPath $content -Force) { Assert-DepotFiles }
& "$PSScriptRoot\build.ps1" -Stage -Package
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead("$PSScriptRoot\dist\stage\FourSeasonsFishing-Windows.zip")
try {
    $names=@($archive.Entries | ForEach-Object { $_.FullName })
    if (Compare-Object -ReferenceObject $allowed -DifferenceObject $names -CaseSensitive) {
        throw 'Windows ZIP differs from Steam allowlist'
    }
    foreach ($entry in $archive.Entries) {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,(Join-Path $content $entry.FullName),$true)
    }
} finally { $archive.Dispose() }
Assert-DepotFiles
Assert-GameBinary
Get-DepotHashes | Set-Content -LiteralPath $manifest -Encoding ascii
$mapping=foreach ($name in $allowed) {
    '            "FileMapping" { "LocalPath" "'+$name+'" "DepotPath" "." "Recursive" "0" }'
}
# Keep one script, so a fresh build without IDs cannot reuse an old numeric target.
$app=if ($AppId) { "$AppId" } else { 'REPLACE_APP_ID' }
$depot=if ($DepotId) { "$DepotId" } else { 'REPLACE_DEPOT_ID' }
@"
"AppBuild"
{
    "AppID" "$app"
    "Desc" "Four Seasons Fishing - Windows x64"
    "Preview" "1"
    "ContentRoot" "..\content"
    "BuildOutput" "..\output"
    "Depots"
    {
        "$depot"
        {
$($mapping -join [Environment]::NewLine)
        }
    }
}
"@ | Set-Content -LiteralPath "$root\scripts\preview.vdf" -Encoding ascii
Write-Output "Staged $content and preview.vdf ($app / $depot). No upload."
