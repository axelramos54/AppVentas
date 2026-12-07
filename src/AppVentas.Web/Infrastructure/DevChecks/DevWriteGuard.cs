using System.Diagnostics;
using AppVentas.Web.Data;
using Microsoft.Data.SqlClient;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>
/// Protección de A-017 (decisión B1.3 5A): los checks que escriben datos "__dev__" solo corren
/// contra un SQL Server local. Con otro servidor (p. ej., el del hosting) se omiten con advertencia.
/// </summary>
public sealed class DevWriteGuard(IConfiguration configuration)
{
    private static readonly string[] LocalHosts = [".", "(local)", "localhost", "127.0.0.1", "::1", "[::1]"];

    /// <summary>Servidor configurado en ConnectionStrings:AppVentas (sin credenciales), o null si no hay cadena válida.</summary>
    public string? DataSource
    {
        get
        {
            var connectionString = configuration.GetConnectionString(SqlConnectionFactory.ConnectionStringName);
            if (string.IsNullOrWhiteSpace(connectionString)) return null;
            try
            {
                return new SqlConnectionStringBuilder(connectionString).DataSource;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }

    public bool AllowsWrites => IsLocalServer(DataSource);

    /// <summary>
    /// Devuelve null si se puede escribir; si no, el resultado Warning con que el check debe terminar.
    /// </summary>
    public DevCheckResult? BlockWritesResult(Stopwatch watch) => AllowsWrites
        ? null
        : DevCheckResult.Warning(
            $"Se omitió: el servidor '{DataSource ?? "(sin cadena)"}' no es local. Los checks que escriben datos __dev__ solo corren contra SQL Server local (A-017).",
            watch.Elapsed);

    /// <summary>
    /// ".", "(local)", "localhost", 127.0.0.1, ::1, (localdb)\… o el nombre de este equipo, con o sin
    /// instancia (\SQLEXPRESS), puerto (,1433) o prefijo de protocolo (tcp:, np:, lpc:).
    /// </summary>
    public static bool IsLocalServer(string? dataSource)
    {
        if (string.IsNullOrWhiteSpace(dataSource)) return false;

        var server = dataSource.Trim();
        foreach (var protocol in (string[])["tcp:", "np:", "lpc:"])
        {
            if (server.StartsWith(protocol, StringComparison.OrdinalIgnoreCase))
            {
                server = server[protocol.Length..];
                break;
            }
        }

        if (server.StartsWith("(localdb)", StringComparison.OrdinalIgnoreCase)) return true;

        var host = server.Split([',', '\\'], 2)[0].Trim();
        return LocalHosts.Contains(host, StringComparer.OrdinalIgnoreCase)
            || string.Equals(host, Environment.MachineName, StringComparison.OrdinalIgnoreCase);
    }
}
