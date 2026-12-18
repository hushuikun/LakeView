param([switch]$Interactive)
$ErrorActionPreference = 'Stop'
$compiler = "$env:SystemRoot\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
Push-Location $PSScriptRoot
try {
    [void][IO.Directory]::CreateDirectory("$PSScriptRoot\dist")
    $framework = Split-Path $compiler
    $metadata = "$env:SystemRoot\System32\WinMetadata"
    $options = @(
        '/resource:assets\ui.tsv,ui.tsv','/resource:assets\water-cards.jpg,water-cards.jpg',
        '/resource:assets\LakeView.ico,LakeView.ico','/resource:assets\Bite.ico,Bite.ico',
        "/r:$framework\System.Runtime.dll","/r:$metadata\Windows.Foundation.winmd","/r:$metadata\Windows.Devices.winmd",
        '/resource:vendor\cities.gz,cities.gz','/resource:vendor\WEATHER-NOTICE.txt,WEATHER-NOTICE.txt',
        '/resource:vendor\UNICODE-LICENSE.txt,UNICODE-LICENSE.txt',
        '/nologo','/codepage:65001','/target:winexe','/out:dist\TrayTests.exe',
        '/r:System.Web.Extensions.dll','/r:System.Net.Http.dll',
        '/resource:assets\fish.png,fish.png','/resource:assets\fish.txt,fish.txt',
        '/resource:assets\fishing-banner.jpg,fishing-banner.jpg','/resource:assets\tackle.png,tackle.png'
    )
    $sources = @(
        'src\App\Ui.cs','src\App\WelcomeDialog.cs','src\App\RenderOptions.cs','src\App\BiteAlerts.cs',
        'src\Weather\Cities.cs','src\Weather\ForecastModel.cs','src\Weather\WindowsLocation.cs','src\Weather\WeatherDialog.cs',
        'tests\TrayTests.cs','src\Fishing\Fishing.cs','src\Fishing\TackleArt.cs','src\Fishing\FishDialog.cs','src\Fishing\CatchCard.cs',
        'src\Weather\DesktopWeather.cs','src\Weather\WeatherSettings.cs',
        'src\App\SceneOptions.cs','src\App\SceneDialog.cs','src\App\SettingsDialog.cs'
    )
    & $compiler @options @sources
    if ($LASTEXITCODE) { throw 'Tray tests did not compile' }
    $modes = @('Hidden')
    $cases = @('offscreen')
    if ($Interactive) {
        $modes += 'Normal'
        $cases = @('weather','welcome','scene','settings','fish','alert','permission','language','panels')
    }
    foreach ($mode in $modes) {
        foreach ($kind in $cases) {
            $log = "$PSScriptRoot\dist\tray-$mode-$kind.log"
            $test = Start-Process -FilePath "$PSScriptRoot\dist\TrayTests.exe" -ArgumentList $kind -WindowStyle $mode -RedirectStandardOutput $log -RedirectStandardError "$log.err" -PassThru
            if (!$test.WaitForExit(30000)) { throw "Tray tests timed out ($mode $kind)" }
            Get-Content $log,"$log.err"
            if ($test.ExitCode) { throw "Dialog test failed ($mode $kind)" }
            Write-Output "PASS: $mode $kind"
        }
    }
} finally {
    Pop-Location
}
