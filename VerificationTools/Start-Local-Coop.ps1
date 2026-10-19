param([int]$Port=27841)
$game=Join-Path $PSScriptRoot 'PriorityVolumesCoop.exe'
if(-not (Test-Path -LiteralPath $game)){throw 'PriorityVolumesCoop.exe not found'}
Start-Process -FilePath $game -ArgumentList "--host --port $Port -screen-width 1280 -screen-height 720 -screen-fullscreen 0"
Start-Sleep -Seconds 2
Start-Process -FilePath $game -ArgumentList "--join 127.0.0.1 --port $Port -screen-width 1280 -screen-height 720 -screen-fullscreen 0"
