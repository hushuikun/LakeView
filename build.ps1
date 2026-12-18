[CmdletBinding(DefaultParameterSetName='App')]
param(
    [Parameter(ParameterSetName='App')][switch]$Stage,
    [Parameter(ParameterSetName='App')][switch]$Package,
    [Parameter(ParameterSetName='Checks',Mandatory=$true)][switch]$Test,
    [Parameter(ParameterSetName='Checks')][switch]$Live,
    [Parameter(ParameterSetName='Checks')][switch]$Gpu,
    [Parameter(ParameterSetName='Checks')][switch]$Recovery,
    [Parameter(ParameterSetName='Checks')][switch]$Interactive,
    [switch]$Bake
)
$ErrorActionPreference = 'Stop'
$framework = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319"
$compiler = "$framework\csc.exe"
if (!(Test-Path $compiler) -or !(Test-Path "$framework\netstandard.dll")) {
    throw 'Install .NET Framework 4.8 on Windows x64.'
}

Push-Location $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory("$PSScriptRoot\dist")
    $maps = 'noise.png','terrain.png','woods.png'
    $generator = Get-Item 'tools\Bake.cs'
    $stale = $maps | Where-Object {
        !(Test-Path "dist\$_") -or (Get-Item "dist\$_").LastWriteTimeUtc -lt $generator.LastWriteTimeUtc
    }
    if ($Bake -or $stale) {
        & $compiler /nologo /optimize+ /codepage:65001 /out:dist\Bake.exe tools\Bake.cs
        if ($LASTEXITCODE) { throw 'Map generator did not compile' }
        & .\dist\Bake.exe
        if ($LASTEXITCODE) { throw 'Map generation failed' }
    }

    $framework = Split-Path $compiler
    $metadata = "$env:SystemRoot\System32\WinMetadata"
    $options = @(
        '/win32manifest:src\App\LakeView.manifest',
        '/resource:assets\ui.tsv,ui.tsv','/resource:assets\water-cards.jpg,water-cards.jpg',
        '/resource:assets\LakeView.ico,LakeView.ico','/resource:assets\Bite.ico,Bite.ico',
        "/r:$framework\System.Runtime.dll","/r:$metadata\Windows.Foundation.winmd","/r:$metadata\Windows.Devices.winmd",
        '/resource:vendor\cities.gz,cities.gz','/resource:vendor\WEATHER-NOTICE.txt,WEATHER-NOTICE.txt',
        '/resource:vendor\UNICODE-LICENSE.txt,UNICODE-LICENSE.txt',
        '/nologo','/optimize+','/platform:x64','/codepage:65001',
        '/r:System.Web.Extensions.dll','/r:System.Net.Http.dll',"/r:$framework\netstandard.dll",
        '/r:vendor\astronomy.dll','/resource:vendor\LICENSE.txt,Astronomy.LICENSE.txt'
    )
    $resources = @(
        'src\Rendering\Lake.frag','vendor\astronomy.dll','vendor\HYG.bin','vendor\HYG-NOTICE.txt',
        'assets\estuary.png','assets\stream.png','assets\coast.png',
        'assets\seats.png','assets\bare.png','assets\sea-bare.png','assets\estuary-bank.png','assets\stream-bank.png',
        'assets\fish.png','assets\fish.txt','assets\fishing-banner.jpg',
        'assets\rig-0.png','assets\rig-1.png','assets\rig-2.png','assets\rig-3.png','assets\bait-dishes.png','assets\tackle.png'
    )
    $resources += $maps | ForEach-Object { "dist\$_" }
    foreach ($path in $resources) {
        $options += "/resource:$path,$([IO.Path]::GetFileName($path))"
    }
    $sources = @(
        'src\App\Ui.cs','src\App\WelcomeDialog.cs','src\App\RenderOptions.cs','src\App\BiteAlerts.cs',
        'src\Weather\Cities.cs','src\Weather\ForecastModel.cs','src\Weather\WindowsLocation.cs','src\Weather\WeatherDialog.cs',
        'src\App\Bootstrap.cs','src\App\DesktopCoverage.cs','src\App\SceneOptions.cs','src\Weather\DesktopWeather.cs',
        'src\Fishing\Fishing.cs','src\Fishing\TackleArt.cs','src\Fishing\FishDialog.cs','src\Fishing\CatchCard.cs','src\Fishing\CatchShow.cs','src\Fishing\WishingStars.cs',
        'src\Rendering\StarField.cs','src\Rendering\Storm.cs','src\Rendering\GpuScene.cs',
        'src\Rendering\Landscape.cs','src\Rendering\Sky.cs','src\Rendering\Motion.cs'
    )
    $sources += 'src\App\DesktopEvents.cs','src\App\DesktopShell.cs','src\App\Wallpaper.cs','src\App\SceneDialog.cs','src\App\SettingsDialog.cs','src\Weather\WeatherSettings.cs'
    if ($Test) {
        $sources += 'tests\Checks.cs','tests\StoreCapture.cs','tests\SoakTests.cs','tests\RecoveryTests.cs','tests\WeatherTests.cs','tests\FishingTests.cs'
        & $compiler @options /target:exe /out:dist\Checks.exe /main:Bootstrap /define:CHECKS @sources
        if ($LASTEXITCODE) { throw 'Checks did not compile' }
        $flags = @()
        if ($Recovery) {
            $recoveryFlags = @('--recovery')
            if ($Interactive) { $recoveryFlags += '--interactive' }
            & .\dist\Checks.exe @recoveryFlags
            if ($LASTEXITCODE) { throw 'Recovery checks failed' }
        }
        if ($Live) { $flags += '--live' }
        if ($Gpu) { $flags += '--gpu' }
        & .\dist\Checks.exe @flags
        if ($LASTEXITCODE) { throw 'Checks failed' }
    } else {
        $out = if ($Stage) { 'dist\stage' } else { 'dist' }
        [void][IO.Directory]::CreateDirectory("$PSScriptRoot\$out")
        & $compiler @options /target:winexe "/out:$out\FourSeasonsFishing.exe" /win32icon:assets\LakeView.ico @sources
        if ($LASTEXITCODE) { throw 'Build failed' }
        Write-Output "Built $out\FourSeasonsFishing.exe"
        if ($Package) {
            $files = "$out\FourSeasonsFishing.exe",'docs\usage.md','docs\weather.en.md','docs\weather.zh-Hant.md','vendor\LICENSE.txt','vendor\HYG-NOTICE.txt','vendor\WEATHER-NOTICE.txt','vendor\UNICODE-LICENSE.txt'
            Compress-Archive -LiteralPath $files -DestinationPath "$out\FourSeasonsFishing-Windows.zip" -Force
            Write-Output "Built $out\FourSeasonsFishing-Windows.zip"
        }
    }
} finally {
    Pop-Location
}
