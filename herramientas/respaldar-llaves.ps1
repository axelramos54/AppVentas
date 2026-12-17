<#
.SYNOPSIS
    Respalda la carpeta de llaves de cifrado de AppVentas (almacen/llaves) en un .zip con fecha, fuera del repositorio.

.DESCRIPTION
    F3/B3.6 · 2026-12-16 (aviso A-020)
      - Las claves entregadas a los clientes se guardan cifradas con estas llaves (Data Protection). Si la carpeta se pierde,
        esas claves ya no se pueden mostrar y las sesiones se cierran. Por eso hay que respaldarla.
      - El .zip contiene secretos: el destino no puede estar dentro del repositorio. Guárdalo en un lugar privado.
      - Para restaurar: descomprime el .zip en {Storage:RootPath}/llaves (por defecto src/AppVentas.Web/almacen/llaves)
        con la app detenida, y vuelve a iniciarla.
      - En el hosting: descarga la carpeta almacen/llaves por FTP o el administrador de archivos y respáldala igual;
        al publicar, la carpeta almacen/ no se debe borrar (se revisa en B7.1).

.PARAMETER Origen
    Carpeta de llaves. Por defecto src/AppVentas.Web/almacen/llaves.
.PARAMETER Destino
    Carpeta donde se guarda el .zip. Por defecto Documentos\AppVentas-respaldos.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File herramientas/respaldar-llaves.ps1
#>
[CmdletBinding()]
param(
    [string]$Origen,
    [string]$Destino = (Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'AppVentas-respaldos')
)

$ErrorActionPreference = 'Stop'
$raiz = Split-Path -Parent $PSScriptRoot
if (-not $Origen) { $Origen = Join-Path $raiz 'src\AppVentas.Web\almacen\llaves' }

$origenCompleto = [IO.Path]::GetFullPath($Origen)
$destinoCompleto = [IO.Path]::GetFullPath($Destino)
$raizCompleta = [IO.Path]::GetFullPath($raiz).TrimEnd('\') + '\'

if (-not (Test-Path $origenCompleto)) { Write-Error "No existe la carpeta de llaves: $origenCompleto"; exit 1 }
$llaves = @(Get-ChildItem $origenCompleto -Filter '*.xml' -File)
if ($llaves.Count -eq 0) { Write-Error "La carpeta $origenCompleto no tiene llaves (*.xml)."; exit 1 }
if (($destinoCompleto.TrimEnd('\') + '\').StartsWith($raizCompleta, [StringComparison]::OrdinalIgnoreCase)) {
    Write-Error 'El destino está dentro del repositorio: el respaldo contiene secretos y no debe quedar ahí.'
    exit 1
}

New-Item -ItemType Directory -Force -Path $destinoCompleto | Out-Null
$archivo = Join-Path $destinoCompleto ("llaves-appventas-{0}.zip" -f (Get-Date -Format 'yyyyMMdd-HHmmss'))
Compress-Archive -Path (Join-Path $origenCompleto '*') -DestinationPath $archivo -CompressionLevel Optimal

Write-Host "== Respaldo creado: $archivo ($($llaves.Count) llaves)."
Write-Host '   Contiene secretos: guárdalo en un lugar privado (no en el repositorio ni en un chat).'
exit 0
