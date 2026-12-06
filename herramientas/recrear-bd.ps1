<#
.SYNOPSIS
    Recrea una base de datos de AppVentas desde los scripts consolidados de scripts_db (00-04).

.DESCRIPTION
    F0/B0.3 · 2026-12-06 · completado en F1/B1.1 · 2026-12-06
      - Si la BD existe, la elimina; solo se permite con AppVentas_Test o con -Forzar.
      - Ejecuta 00 (con la variable NombreBD) conectado a master y luego 01-04 conectado a la BD.
      - Usa sqlcmd -C -b -f 65001 y reporta éxito o el script que falló (código de salida 1).

.PARAMETER Servidor
    Instancia de SQL Server. Por defecto .\SQLEXPRESS.
.PARAMETER Base
    Nombre de la BD a recrear (solo letras, números y guion bajo).
.PARAMETER SinDemo
    No ejecuta 04_datos_demo.sql.
.PARAMETER Forzar
    Permite eliminar una BD distinta de AppVentas_Test.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File herramientas/recrear-bd.ps1 -Base AppVentas_Test
#>
[CmdletBinding()]
param(
    [string]$Servidor = '.\SQLEXPRESS',
    [Parameter(Mandatory = $true)][string]$Base,
    [switch]$SinDemo,
    [switch]$Forzar
)

$ErrorActionPreference = 'Stop'
$BaseDePruebas = 'AppVentas_Test'

function Invoke-Sqlcmd2 {
    param([string]$BaseDatos, [string]$Archivo, [string]$Consulta, [string[]]$Variables = @())
    $argumentos = @('-S', $Servidor, '-E', '-C', '-b', '-f', '65001', '-d', $BaseDatos)
    foreach ($v in $Variables) { $argumentos += @('-v', $v) }
    if ($Archivo) { $argumentos += @('-i', $Archivo) } else { $argumentos += @('-Q', $Consulta) }
    # La salida va a la consola para que la función devuelva solo el código de salida.
    & sqlcmd @argumentos | Out-Host
    return $LASTEXITCODE
}

if ($Base -notmatch '^[A-Za-z0-9_]+$') {
    Write-Error "Nombre de BD no válido: '$Base'. Usa solo letras, números y guion bajo."
    exit 1
}
if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    Write-Error 'No se encontró sqlcmd en el PATH.'
    exit 1
}

$raiz = Split-Path -Parent $PSScriptRoot
$carpetaScripts = Join-Path $raiz 'scripts_db'
$scripts = @('01_base_de_datos.sql', '02_procedimientos.sql', '03_datos_iniciales.sql')
if (-not $SinDemo) { $scripts += '04_datos_demo.sql' }

Write-Host "== Recrear BD '$Base' en '$Servidor' (demo: $(-not $SinDemo))"

# 1. ¿Existe? Si existe, solo se elimina si es la BD de pruebas o con -Forzar.
$existe = (& sqlcmd -S $Servidor -E -C -b -h -1 -W -d master -Q "SET NOCOUNT ON; SELECT CASE WHEN DB_ID(N'$Base') IS NULL THEN 0 ELSE 1 END;")
if ($LASTEXITCODE -ne 0) { Write-Error "No se pudo conectar a '$Servidor'."; exit 1 }

if ("$existe".Trim() -eq '1') {
    if ($Base -ne $BaseDePruebas -and -not $Forzar) {
        Write-Error "La BD '$Base' ya existe. Solo se elimina automáticamente '$BaseDePruebas'; usa -Forzar para confirmar."
        exit 1
    }
    Write-Host "-- Eliminando la BD existente '$Base'..."
    $codigo = Invoke-Sqlcmd2 -BaseDatos 'master' -Consulta "ALTER DATABASE [$Base] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$Base];"
    if ($codigo -ne 0) { Write-Error "No se pudo eliminar '$Base'."; exit 1 }
}

# 2. Crear la BD (00) conectado a master.
Write-Host '-- 00_crear_bd.sql'
$codigo = Invoke-Sqlcmd2 -BaseDatos 'master' -Archivo (Join-Path $carpetaScripts '00_crear_bd.sql') -Variables @("NombreBD=$Base")
if ($codigo -ne 0) { Write-Error 'Falló: 00_crear_bd.sql'; exit 1 }

# 3. Consolidados 01-04 conectado a la BD.
foreach ($script in $scripts) {
    Write-Host "-- $script"
    $codigo = Invoke-Sqlcmd2 -BaseDatos $Base -Archivo (Join-Path $carpetaScripts $script)
    if ($codigo -ne 0) { Write-Error "Falló: $script"; exit 1 }
}

Write-Host "== Listo: '$Base' recreada con $($scripts.Count + 1) scripts." -ForegroundColor Green
exit 0
