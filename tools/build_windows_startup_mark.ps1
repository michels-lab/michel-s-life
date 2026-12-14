param([Parameter(Mandatory=$true)][string]$MagickPath)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$source=Join-Path $root 'branding/michels_life_mark.svg'
$target=Join-Path $root 'src/MichelsLife/Assets/michels_life_startup.png'
New-Item -ItemType Directory -Force (Split-Path $target -Parent) | Out-Null
# Rasterize the transparent canonical mark for the illuminated native cover; the launcher still uses the app icon.
& $MagickPath -background none -density 192 -size 1024x1024 $source ("PNG32:"+$target)
if($LASTEXITCODE -ne 0 -or -not(Test-Path -LiteralPath $target)){throw 'Official startup mark rasterization failed.'}
$size=(& $MagickPath identify -format '%w %h' $target)
if($LASTEXITCODE -ne 0 -or "$size" -notmatch '^(\d+) (\d+)$' -or [int]$Matches[1] -lt 1024 -or $Matches[1] -ne $Matches[2]){throw "Official startup mark has insufficient native resolution: $size"}
Write-Host "Startup product vector raster: $size"
