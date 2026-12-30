# Compila a Oficina AMS2 com o compilador que já vem no Windows (C# 5). Feche a Oficina antes.
#   .\compilar.ps1                  -> OficinaAMS2.exe nesta pasta
#   .\compilar.ps1 -Saida x.exe     -> em outro lugar, para teste
param([string]$Saida = (Join-Path $PSScriptRoot 'OficinaAMS2.exe'))
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path "$PSScriptRoot\src\Chaves.cs")) { throw 'src\Chaves.cs is missing. See src\Chaves.cs.example.' }
$fontes = Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object { $_.FullName }
& $csc /nologo /optimize+ /platform:x64 /codepage:65001 /target:winexe /nowarn:0649 /main:Programa /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll "/win32icon:$PSScriptRoot\web\icone.ico" "/resource:$PSScriptRoot\web\oficina.html,index.html" "/out:$Saida" @fontes
if ($LASTEXITCODE -ne 0) { throw 'A compilação falhou.' }
"OK: $Saida"