# Builds docs\USER-MANUAL.pdf from docs\user-manual.html with Edge, without a window.
# The text is written by hand: when something visible changes in the program, update the HTML and the version at the top of it.
# The pictures come from manual-images.mjs, which uses a copy of the game folder, never the real one.
$ErrorActionPreference = 'Stop'
$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
$pdf = Join-Path $env:TEMP ('car-workshop-manual-' + [guid]::NewGuid().ToString('N') + '.pdf')
$p = Start-Process $edge -ArgumentList '--headless', '--disable-gpu', "--user-data-dir=`"$env:TEMP\car-workshop-pdf-profile`"", '--no-pdf-header-footer', "--print-to-pdf=`"$pdf`"", ('file:///' + ("$PSScriptRoot\user-manual.html" -replace '\\', '/')) -PassThru -WindowStyle Hidden
if (-not $p.WaitForExit(60000)) { $p | Stop-Process -Force; throw 'Edge took more than 60 s to create the PDF.' }
if (-not (Test-Path $pdf)) { throw 'Edge did not create the PDF.' }
Move-Item $pdf (Join-Path $PSScriptRoot 'USER-MANUAL.pdf') -Force
Get-Item (Join-Path $PSScriptRoot 'USER-MANUAL.pdf') | Select-Object Name, Length
