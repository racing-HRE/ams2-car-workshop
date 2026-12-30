# Gera docs\USER-MANUAL.pdf a partir de docs\user-manual.html, pelo Edge sem janela.
# O texto é mantido à mão: ao mudar algo visível no programa, atualizar o HTML (e a versão no começo dele).
# As telas vêm do manual-images.mjs, que usa uma pasta de jogo de teste (nunca a de verdade).
$ErrorActionPreference = 'Stop'
$edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
$novo = Join-Path $env:TEMP ('car-workshop-manual-' + [guid]::NewGuid().ToString('N') + '.pdf')
$p = Start-Process $edge -ArgumentList '--headless', '--disable-gpu', "--user-data-dir=`"$env:TEMP\car-workshop-pdf-perfil`"", '--no-pdf-header-footer', "--print-to-pdf=`"$novo`"", ('file:///' + ("$PSScriptRoot\user-manual.html" -replace '\\', '/')) -PassThru -WindowStyle Hidden
if (-not $p.WaitForExit(60000)) { $p | Stop-Process -Force; throw 'O Edge não terminou o PDF em 60 s.' }
if (-not (Test-Path $novo)) { throw 'O Edge não gerou o PDF.' }
Move-Item $novo (Join-Path $PSScriptRoot 'USER-MANUAL.pdf') -Force
Get-Item (Join-Path $PSScriptRoot 'USER-MANUAL.pdf') | Select-Object Name, Length
