param([string]$Nombre = 'GalindGCustomize.exe')

$ErrorActionPreference = 'Stop'
$programa = Split-Path -Parent $PSScriptRoot
$compilador = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$fuentes = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object { $_.FullName }
$manifest = Join-Path $PSScriptRoot 'aplicacion.manifest'
$icono = Join-Path $PSScriptRoot 'Acrilico.ico'
$salida = Join-Path $programa $Nombre
& $compilador /nologo /target:winexe /optimize+ /codepage:65001 "/out:$salida" "/win32manifest:$manifest" "/win32icon:$icono" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /reference:Microsoft.CSharp.dll $fuentes
if ($LASTEXITCODE -ne 0) { throw "La compilación falló con código $LASTEXITCODE." }
