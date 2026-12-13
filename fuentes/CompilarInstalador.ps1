param(
    [string]$Panel = 'GalindGCustomize.exe',
    [string]$Fondo
)

$ErrorActionPreference = 'Stop'
$programa = Split-Path -Parent $PSScriptRoot
$compilador = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$manifest = Join-Path $PSScriptRoot 'aplicacion.manifest'
$icono = Join-Path $PSScriptRoot 'Acrilico.ico'
$salida = Join-Path $programa 'Instalar GalindGCustomize.exe'
$ejecutable = Join-Path $programa $Panel
$acrilico = Join-Path $programa 'CuadroAcrilico.png'
$comunes = @('Windows.cs', 'Configuracion.cs', 'CarpetaAccesos.cs') | ForEach-Object { Join-Path $PSScriptRoot $_ }
$instalador = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'instalador') -Filter '*.cs' | ForEach-Object { $_.FullName }

$recursos = @("/resource:$ejecutable,GGC.Panel", "/resource:$acrilico,GGC.Acrilico")
if ($Fondo) {
    $archivoFondo = (Resolve-Path -LiteralPath $Fondo).Path
    $recursos += "/resource:$archivoFondo,GGC.Fondo"
}

& $compilador /nologo /target:winexe /main:AcrilicoEscritorio.Instalador /optimize+ /codepage:65001 "/out:$salida" "/win32manifest:$manifest" "/win32icon:$icono" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /reference:Microsoft.CSharp.dll $recursos $comunes $instalador
if ($LASTEXITCODE -ne 0) { throw "La compilación del instalador falló con código $LASTEXITCODE." }
