namespace AppVentas.Web.Infrastructure;

/// <summary>
/// Códigos de error de negocio. Coinciden con los THROW de los SPs (05_instrucciones §1.2).
/// </summary>
public enum BusinessErrorCode
{
    None = 0,
    NotFound = 50001,
    InvalidData = 50002,
    InvalidTransition = 50003,
    Conflict = 50004,
    Forbidden = 50005,
}

/// <summary>
/// Mensajes en español por defecto para cada código de negocio.
/// </summary>
public static class BusinessErrors
{
    public const int FirstCode = 50001;
    public const int LastCode = 50005;

    public static bool IsBusinessCode(int number) => number is >= FirstCode and <= LastCode;

    public static string DefaultMessage(BusinessErrorCode code) => code switch
    {
        BusinessErrorCode.NotFound => "No encontramos lo que buscas.",
        BusinessErrorCode.InvalidData => "Los datos no son válidos.",
        BusinessErrorCode.InvalidTransition => "Esta acción no está permitida en el estado actual.",
        BusinessErrorCode.Conflict => "Los datos cambiaron o ya existen. Actualiza e intenta de nuevo.",
        BusinessErrorCode.Forbidden => "No tienes permiso para esta operación.",
        _ => "Ocurrió un error.",
    };
}

/// <summary>
/// Resultado de una operación de negocio: éxito o error con código y mensaje en español.
/// Las excepciones se reservan para lo inesperado.
/// </summary>
public class Result
{
    protected Result(bool isSuccess, BusinessErrorCode code, string? message, string? detail)
    {
        IsSuccess = isSuccess;
        Code = code;
        Message = message;
        Detail = detail;
    }

    public bool IsSuccess { get; }
    public bool IsFailure => !IsSuccess;
    public BusinessErrorCode Code { get; }

    /// <summary>Mensaje para mostrar al usuario (español).</summary>
    public string? Message { get; }

    /// <summary>Detalle técnico (p. ej., el mensaje del THROW). Para logs, no para la interfaz.</summary>
    public string? Detail { get; }

    public static Result Success() => new(true, BusinessErrorCode.None, null, null);

    public static Result Failure(BusinessErrorCode code, string? message = null, string? detail = null) =>
        new(false, code, message ?? BusinessErrors.DefaultMessage(code), detail);

    public static Result<T> Success<T>(T value) => Result<T>.Success(value);
}

/// <inheritdoc cref="Result"/>
public sealed class Result<T> : Result
{
    private readonly T? _value;

    private Result(bool isSuccess, T? value, BusinessErrorCode code, string? message, string? detail)
        : base(isSuccess, code, message, detail) => _value = value;

    /// <summary>Valor del resultado. Lanza si el resultado es un error.</summary>
    public T Value => IsSuccess
        ? _value!
        : throw new InvalidOperationException($"No hay valor: el resultado es un error ({Code}).");

    public static Result<T> Success(T value) => new(true, value, BusinessErrorCode.None, null, null);

    public static new Result<T> Failure(BusinessErrorCode code, string? message = null, string? detail = null) =>
        new(false, default, code, message ?? BusinessErrors.DefaultMessage(code), detail);
}
