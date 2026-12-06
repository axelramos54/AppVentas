<#
.SYNOPSIS
    Recrea una base de datos de AppVentas desde los scripts consolidados de scripts_db (00-04).

.DESCRIPTION
    F0/B0.3 · 2026-12-06 · Esqueleto. La lógica completa se implementa en B1.1:
      - elimina la BD si existe (solo si se llama AppVentas_Test o con -Forzar);
      - ejecuta 00 (con la variable NombreBD) y luego 01-04 conectado a la BD;
      - usa sqlcmd -C -b -f 65001 y reporta éxito o el script que falló.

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

$raiz = Split-Path -Parent $PSScriptRoot
$carpetaScripts = Join-Path $raiz 'scripts_db'
$scripts = @('00_crear_bd.sql', '01_base_de_datos.sql', '02_procedimientos.sql', '03_datos_iniciales.sql')
if (-not $SinDemo) { $scripts += '04_datos_demo.sql' }

Write-Host "Servidor: $Servidor  Base: $Base  Demo: $(-not $SinDemo)  Forzar: $Forzar"
Write-Host "Scripts que se ejecutarán (desde $carpetaScripts):"
$scripts | ForEach-Object { Write-Host "  - $_" }

Write-Warning 'Esqueleto de B0.3: todavía no ejecuta nada. Se completa en B1.1.'
exit 0
