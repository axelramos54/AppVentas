<#
.SYNOPSIS
    Pone al día una base de datos de AppVentas aplicando, en orden, los incrementales de scripts_db/historial que le faltan.

.DESCRIPTION
    F3/B3.6 · 2026-12-16 (avisos A-010 y A-017)
      - Lee dbo.SchemaVersions de la BD indicada y lo compara con los archivos de scripts_db/historial (orden por nombre).
      - Si falta uno anterior a otro ya aplicado, se detiene: hay que revisar a mano.
      - Aplica cada faltante con sqlcmd -C -b -f 65001 y comprueba que quedó registrado; al primer error se detiene.
      - Nunca ejecuta los consolidados 00-04 ni 04_datos_demo.sql (A-011): solo el historial.
      - Con -Usuario usa autenticación SQL (hosting): la contraseña se pide en pantalla y se pasa por la variable
        SQLCMDPASSWORD solo durante la ejecución; no se guarda ni aparece en la línea de comandos.
      - Con -SoloRevisar solo muestra qué falta.

.PARAMETER Servidor
    Instancia de SQL Server. Por defecto .\SQLEXPRESS.
.PARAMETER Base
    Nombre de la BD (solo letras, números y guion bajo).
.PARAMETER Usuario
    Usuario de SQL Server (por ejemplo, el de MonsterASP). Sin él se usa la sesión de Windows (-E).
.PARAMETER SoloRevisar
    No aplica nada: lista los incrementales aplicados y los que faltan.

.EXAMPLE
    powershell -ExecutionPolicy Bypass -File herramientas/aplicar-incrementales.ps1 -Base AppVentas -SoloRevisar
.EXAMPLE
    powershell -ExecutionPolicy Bypass -File herramientas/aplicar-incrementales.ps1 -Servidor <servidor del hosting> -Base <base> -Usuario <usuario>
#>
[CmdletBinding()]
param(
    [string]$Servidor = '.\SQLEXPRESS',
    [Parameter(Mandatory = $true)][string]$Base,
    [string]$Usuario,
    [switch]$SoloRevisar
)

$ErrorActionPreference = 'Stop'

if ($Base -notmatch '^[A-Za-z0-9_]+$') { Write-Error "Nombre de BD no válido: '$Base'."; exit 1 }
if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) { Write-Error 'No se encontró sqlcmd en el PATH.'; exit 1 }

$raiz = Split-Path -Parent $PSScriptRoot
$historial = Get-ChildItem (Join-Path $raiz 'scripts_db\historial') -Filter '*.sql' | Sort-Object Name

$autenticacion = @('-E')
if ($Usuario) {
    $segura = Read-Host "Contraseña de '$Usuario'" -AsSecureString
    $env:SQLCMDPASSWORD = [Runtime.InteropServices.Marshal]::PtrToStringBSTR([Runtime.InteropServices.Marshal]::SecureStringToBSTR($segura))
    $autenticacion = @('-U', $Usuario)
}

function Invoke-Sql {
    param([string]$Consulta, [string]$Archivo)
    $argumentos = @('-S', $Servidor) + $autenticacion + @('-C', '-b', '-f', '65001', '-d', $Base)
    if ($Archivo) { $argumentos += @('-i', $Archivo) } else { $argumentos += @('-h', '-1', '-W', '-Q', $Consulta) }
    $salida = & sqlcmd @argumentos
    return [pscustomobject]@{ Codigo = $LASTEXITCODE; Salida = $salida }
}

function Get-Aplicados {
    $r = Invoke-Sql -Consulta "SET NOCOUNT ON; IF OBJECT_ID(N'dbo.SchemaVersions') IS NOT NULL SELECT Id FROM dbo.SchemaVersions ORDER BY Id;"
    if ($r.Codigo -ne 0) { $r.Salida | Out-Host; throw "No se pudo leer dbo.SchemaVersions de '$Base'." }
    return @($r.Salida | Where-Object { $_ -and $_.Trim() } | ForEach-Object { $_.Trim() })
}

try {
    $aplicados = Get-Aplicados
    $faltantes = @($historial | Where-Object { $aplicados -notcontains $_.BaseName })
    $ultimoAplicado = $historial | Where-Object { $aplicados -contains $_.BaseName } | Select-Object -Last 1

    Write-Host "== '$Base' en '$Servidor': $($aplicados.Count) versiones registradas; faltan $($faltantes.Count)."
    $faltantes | ForEach-Object { Write-Host "   falta: $($_.Name)" }

    # Un hueco (falta uno anterior al último aplicado) no se arregla solo: los incrementales dependen de los anteriores.
    if ($ultimoAplicado) {
        $huecos = @($faltantes | Where-Object { $_.Name -lt $ultimoAplicado.Name })
        if ($huecos.Count -gt 0) {
            Write-Error "Faltan incrementales anteriores a '$($ultimoAplicado.BaseName)': $($huecos.Name -join ', '). Revisa a mano antes de seguir."
            exit 1
        }
    }

    if ($faltantes.Count -eq 0) { Write-Host '== La BD está al día.'; exit 0 }
    if ($SoloRevisar) { Write-Host '== Solo revisión: no se aplicó nada.'; exit 0 }

    foreach ($script in $faltantes) {
        Write-Host "-- Aplicando $($script.Name)…"
        $r = Invoke-Sql -Archivo $script.FullName
        $r.Salida | Out-Host
        if ($r.Codigo -ne 0) { Write-Error "Falló $($script.Name). Se detuvo aquí; los anteriores sí quedaron aplicados."; exit 1 }
        if ((Get-Aplicados) -notcontains $script.BaseName) { Write-Error "$($script.Name) terminó pero no quedó en dbo.SchemaVersions."; exit 1 }
    }

    Write-Host "== Listo: '$Base' quedó en $($faltantes[-1].BaseName)."
    exit 0
}
finally {
    Remove-Item Env:SQLCMDPASSWORD -ErrorAction SilentlyContinue
}
