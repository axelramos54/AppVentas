namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>Configuración de la pasarela (sección PaymentGateway). Desactivada hasta F8 (A-014).</summary>
public sealed class PaymentGatewayOptions
{
    public const string SectionName = "PaymentGateway";

    public bool Enabled { get; set; }
    public string Provider { get; set; } = "";
}

/// <summary>Solicitud de cobro para un pedido.</summary>
public sealed record PaymentRequest(int OrderId, string OrderCode, decimal Amount, string Currency, string ReturnUrl);

/// <summary>Sesión creada en la pasarela: a dónde mandar al cliente y la referencia del proveedor.</summary>
public sealed record PaymentSession(string ProviderReference, string RedirectUrl);

/// <summary>Resultado de confirmar un pago (por notificación del proveedor o al regresar el cliente).</summary>
public sealed record PaymentConfirmation(string ProviderReference, int OrderId, decimal Amount, bool Approved);

/// <summary>
/// Pasarela de pago (F8). Cuando exista, un pago aprobado registrará sales.Payments y pasará el pedido a «Por realizar»
/// (transición con AllowSystem, origen Gateway). F3/B3.1 solo deja la interfaz (T3.1.4, A-014).
/// </summary>
public interface IPaymentGateway
{
    string Name { get; }
    bool IsEnabled { get; }
    Task<Result<PaymentSession>> CreateAsync(PaymentRequest request, CancellationToken ct);
    Task<Result<PaymentConfirmation>> ConfirmAsync(string providerReference, CancellationToken ct);
}

/// <summary>Sin pasarela: siempre desactivada; cualquier intento responde que aún no está disponible.</summary>
public sealed class NotImplementedPaymentGateway : IPaymentGateway
{
    public const string UnavailableMessage = "El pago en línea estará disponible próximamente.";

    public string Name => "Ninguna";
    public bool IsEnabled => false;

    public Task<Result<PaymentSession>> CreateAsync(PaymentRequest request, CancellationToken ct) =>
        Task.FromResult(Result<PaymentSession>.Failure(BusinessErrorCode.InvalidData, UnavailableMessage));

    public Task<Result<PaymentConfirmation>> ConfirmAsync(string providerReference, CancellationToken ct) =>
        Task.FromResult(Result<PaymentConfirmation>.Failure(BusinessErrorCode.InvalidData, UnavailableMessage));
}
