using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace AppVentas.Web.Data;

/// <summary>Crea conexiones a la BD de la aplicación (ConnectionStrings:AppVentas).</summary>
public interface ISqlConnectionFactory
{
    /// <summary>Crea y abre una conexión. Quien la recibe la desecha.</summary>
    Task<DbConnection> OpenAsync(CancellationToken ct);

    /// <summary>Servidor y BD configurados, sin credenciales (para diagnóstico).</summary>
    string DescribeTarget();
}

/// <summary>
/// La cadena se valida al abrir la conexión (no al crear la fábrica): si falta, solo fallan las
/// operaciones de BD y el resto del sitio, incluido /dev, sigue cargando (corrección B1.1 en B1.2).
/// </summary>
public sealed class SqlConnectionFactory(IConfiguration configuration) : ISqlConnectionFactory
{
    public const string ConnectionStringName = "AppVentas";

    public const string MissingConnectionStringMessage =
        $"Falta la cadena de conexión 'ConnectionStrings:{ConnectionStringName}'. " +
        "En local se configura con: dotnet user-secrets set \"ConnectionStrings:AppVentas\" \"...\" --project src/AppVentas.Web";

    public async Task<DbConnection> OpenAsync(CancellationToken ct)
    {
        // Se lee en cada apertura: respeta cambios de configuración sin reiniciar.
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(MissingConnectionStringMessage);
        }

        var connection = new SqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(ct);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    public string DescribeTarget()
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return "sin cadena de conexión";
        }

        try
        {
            // Solo servidor y BD: nunca usuario ni contraseña.
            var builder = new SqlConnectionStringBuilder(connectionString);
            var database = string.IsNullOrEmpty(builder.InitialCatalog) ? "(sin Database: usa la BD por defecto del login, normalmente master)" : builder.InitialCatalog;
            return $"servidor {builder.DataSource} · BD {database}";
        }
        catch (ArgumentException)
        {
            return "cadena de conexión con formato inválido";
        }
    }
}
