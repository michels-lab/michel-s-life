$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
. (Join-Path $PSScriptRoot 'windows_startup_brand_gate.ps1')
$ref=Join-Path (Split-Path $PSScriptRoot -Parent) 'branding/michels_lab_mark.png'
$source=[System.Drawing.Image]::FromFile($ref,$false)
$canvas=[System.Drawing.Bitmap]::new(1424,887)
$g=[System.Drawing.Graphics]::FromImage($canvas)
try {
    $g.Clear([System.Drawing.Color]::FromArgb(5,8,22))
    $g.SmoothingMode=[System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode=[System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.DrawImage($source,[System.Drawing.RectangleF]::new(690.5,491,43,43))
    Assert-MlvStartupStudioMark -Capture $canvas -ReferencePath $ref -Dpi 96
    # Actual 48x48 crop at (688,489) from v3.0.238 installed CI
    # artifact 16570560825, SHA-256 of cropped PNG 02f8f7fbe71ac79da625b689c647d7bc5f8fb4f2c78f3dafa84827cb0774185d.
    # Synthetic CI screen only; not the owner's recording.
    $bytes=[Convert]::FromBase64String('iVBORw0KGgoAAAANSUhEUgAAADAAAAAwCAIAAADYYG7QAAADm0lEQVR4nO2YX2gcRRzHvzO7d7ebu72ksWlTk8Zi41W0xFoNipYUY1WqVLAiIvifQvzXIlpEfbaKKNpGJVhRfAn2yVL1wYdGFBFTa0oIbUy0uVySpmmu593emdvbvZ2d8eGCFzeJS65qCt3P0w6zv9982Pnt7OyQgLIKFxN0uQXc+EJe+EJe+EJeXCJCRKo4VHa1JSoLCM6dytLVtrXfu7tDr2uYOnl2tOu95Knvl5qBuD4dmlrNhF0wjQpsVt+2reeLbkNGx0mMjaB1kg++dd/Eud4lJXFPmSCiAhUAIPTuV/aaMj4ZNYd7zelDRuIIvaXxmaWm+ddqiKjhqTVrO+KiuxfZ44IM2Y1xtEiNyyYE04iPTvedIeljAgNs/Xm6N4aIOrxsQoI70/vfrQ8hXKNer0SeWqtVRzMH+vcvNY+7qCNVUYezyooaQGTT7XVbH2n5Y4XcP9xz6kPdGvnPhW5o2/rYww+GlGB8bKrznQOFTMp1w2Wr6h0lbM5kzbS7a3Xzht3Pdaysjep6ruuDg2PDQ/Pzu9ehfyYQCu974+32zU2lZtO11zy78/5yLqWq89OPb9py6/ER8NOhwcOfv//V0+Verab78GdtzQ2lphJZ8/yTD80fwl1DXHAu+GJCGza2JMbPn55MGbadzhm7tm+589HH/+qtX7d+2/b2REo60T/x7c9DP4z0zY198fXX2pobUvqM5Tj9v50tFIRWs8Du2f2EHIc5nC0mtLn15rSuf/1dbuddN2ZmbA765r5Xj33Tkz0zAUAIPqnjp4HswT07QNJzA1vv2fHyrgfGp3Om7eh568ujJ7RINHZ1S1/vUdcQ5RrqeumQqoQhhIDgfOHl8fLGK6hEC6a9slYjhACo1qp+HR3PJJMAQoradFUsm7WTiUEQZ+4XbV0sVhetyuUtSqhZtPVsPhpRc7lc5vckgIAcSGWSL3Q+8TehHz+Ka+GwzUoqZEGhYtEUnBMCxhwAAhBcqKoqyQEAgjsFIy/LNKiEXRmKVqFYtCklAqCEyLLEOZflgCQHAYSCmEyeu2PPdZg7ZYaZp1Rijr3YfJURgDRrTSRiMRPMnO2SCYNg5sz8IBogpRABYXMGwGEWmAWAOYppzb7Xl8h+6ALwhbzwhbzwhbzwhbzwhbzwhbzwhbzwhbzwhbwob/JrtFotLDOm/P8SwSCMworSdfk3aOOVmyiVhaj0wOoCoIQUWfGXxADmHzYsOxddDf0JiPxs7ufiEkgAAAAASUVORK5CYII=')
    $stream=[IO.MemoryStream]::new($bytes)
    $broken=[System.Drawing.Image]::FromStream($stream)
    try {$g.DrawImageUnscaled($broken,688,489)} finally {$broken.Dispose();$stream.Dispose()}
    $rejected=$false
    try {Assert-MlvStartupStudioMark -Capture $canvas -ReferencePath $ref -Dpi 96}
    catch {if($_.Exception.Message -notlike 'Studio mark differs*'){throw};$rejected=$true}
    if(-not $rejected){throw 'Actual released purple-block fixture was accepted.'}
    Write-Host 'PASS: canonical mark accepted; actual released damaged logo rejected.'
} finally {$g.Dispose();$canvas.Dispose();$source.Dispose()}
