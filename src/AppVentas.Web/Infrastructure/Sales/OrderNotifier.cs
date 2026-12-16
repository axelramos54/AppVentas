using AppVentas.Web.Infrastructure.Realtime;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>Aviso al panel de administración (B3.5: SignalR). Lo llama OrderService, así los bots (F6) avisan igual.
/// No lanza excepciones: un aviso que falla no hace fallar el pedido.</summary>
public interface IOrderNotifier
{
    Task NotifyAsync(OrderNoticeKind kind, int? orderId, int? orderItemId, int? byUserId, CancellationToken ct);
}

/// <summary>Sin avisos (pruebas que no los necesitan).</summary>
public sealed class NullOrderNotifier : IOrderNotifier
{
    public Task NotifyAsync(OrderNoticeKind kind, int? orderId, int? orderItemId, int? byUserId, CancellationToken ct) => Task.CompletedTask;
}
