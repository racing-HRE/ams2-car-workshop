# Builds Car Workshop with the compiler that comes with Windows (C# 5). Close Car Workshop first.
#   .\build.ps1                    -> CarWorkshop.exe in this folder
#   .\build.ps1 -Output x.exe      -> somewhere else, for testing
param([string]$Output = (Join-Path $PSScriptRoot 'CarWorkshop.exe'))
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = Get-ChildItem "$PSScriptRoot\src\*.cs" | ForEach-Object { $_.FullName }
& $csc /nologo /optimize+ /platform:x64 /codepage:65001 /target:winexe /nowarn:0649 /main:Program /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll "/win32icon:$PSScriptRoot\web\icon.ico" "/resource:$PSScriptRoot\web\workshop.html,index.html" "/out:$Output" @sources
if ($LASTEXITCODE -ne 0) { throw 'The build failed.' }
"OK: $Output"
