using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace AppVentas.Web.Data;

/// <summary>Crea conexiones a la BD de la aplicación (ConnectionStrings:AppVentas).</summary>
public interface ISqlConnectionFactory
{
    /// <summary>Crea y abre una conexión. Quien la recibe la desecha.</summary>
    Task<DbConnection> OpenAsync(CancellationToken ct);
}

public sealed class SqlConnectionFactory : ISqlConnectionFactory
{
    public const string ConnectionStringName = "AppVentas";

    private readonly string _connectionString;

    public SqlConnectionFactory(IConfiguration configuration)
    {
        var value = configuration.GetConnectionString(ConnectionStringName);
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                $"Falta la cadena de conexión 'ConnectionStrings:{ConnectionStringName}'. " +
                "En local se configura con: dotnet user-secrets set \"ConnectionStrings:AppVentas\" \"...\" --project src/AppVentas.Web");
        }

        _connectionString = value;
    }

    public async Task<DbConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqlConnection(_connectionString);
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
}
