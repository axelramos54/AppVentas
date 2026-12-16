using System.Data;
using AppVentas.Web.Infrastructure;
using Dapper;
using Microsoft.Data.SqlClient;

namespace AppVentas.Web.Data.Repositories;

/// <summary>
/// Base de todos los repositorios: solo ejecuta procedimientos almacenados con Dapper
/// y traduce los errores de negocio (THROW 50001–50005) a <see cref="Result"/>.
/// Los demás errores de SQL se propagan como excepciones (son inesperados).
/// </summary>
public abstract class RepositoryBase(ISqlConnectionFactory connectionFactory)
{
    protected const int DefaultTimeoutSeconds = 30;

    protected async Task<Result<IReadOnlyList<T>>> QueryAsync<T>(
        string procedure, object? parameters, CancellationToken ct)
    {
        return await RunAsync(ct, async connection =>
        {
            var rows = await connection.QueryAsync<T>(Command(procedure, parameters, ct));
            return (IReadOnlyList<T>)rows.AsList();
        });
    }

    protected async Task<Result<T?>> QuerySingleOrDefaultAsync<T>(
        string procedure, object? parameters, CancellationToken ct)
    {
        return await RunAsync(ct, connection =>
            connection.QuerySingleOrDefaultAsync<T>(Command(procedure, parameters, ct)));
    }

    protected async Task<Result<int>> ExecuteAsync(
        string procedure, object? parameters, CancellationToken ct)
    {
        return await RunAsync(ct, connection =>
            connection.ExecuteAsync(Command(procedure, parameters, ct)));
    }

    /// <summary>Varios resultados de un SP (p. ej., un pedido con sus líneas). F3/B3.1.</summary>
    protected async Task<Result<T>> QueryMultipleAsync<T>(
        string procedure, object? parameters, Func<SqlMapper.GridReader, Task<T>> read, CancellationToken ct)
    {
        return await RunAsync(ct, async connection =>
        {
            await using var grid = await connection.QueryMultipleAsync(Command(procedure, parameters, ct));
            return await read(grid);
        });
    }

    private static CommandDefinition Command(string procedure, object? parameters, CancellationToken ct) =>
        new(procedure, parameters, commandType: CommandType.StoredProcedure,
            commandTimeout: DefaultTimeoutSeconds, cancellationToken: ct);

    private async Task<Result<T>> RunAsync<T>(CancellationToken ct, Func<IDbConnection, Task<T>> action)
    {
        try
        {
            await using var connection = await connectionFactory.OpenAsync(ct);
            return Result<T>.Success(await action(connection));
        }
        catch (SqlException ex) when (BusinessErrors.IsBusinessCode(ex.Number))
        {
            return Result<T>.Failure((BusinessErrorCode)ex.Number, detail: ex.Message);
        }
    }
}
