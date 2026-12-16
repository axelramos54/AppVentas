using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Sales;
using Microsoft.AspNetCore.SignalR;

namespace AppVentas.Web.Infrastructure.Realtime;

/// <summary>
/// Avisa al panel por SignalR (B3.5). Lee el pedido y el contador «Por atender» con un SP y los envía al grupo «orders».
/// Un aviso que falla nunca hace fallar el pedido: solo queda una advertencia en el log.
/// </summary>
public sealed class SignalROrderNotifier(
    IHubContext<AdminHub> hub,
    IServiceScopeFactory scopes,
    ILogger<SignalROrderNotifier> logger) : IOrderNotifier
{
    public async Task NotifyAsync(OrderNoticeKind kind, int? orderId, int? orderItemId, int? byUserId, CancellationToken ct)
    {
        try
        {
            // El notificador es singleton; el repositorio vive por petición.
            await using var scope = scopes.CreateAsyncScope();
            var repository = scope.ServiceProvider.GetRequiredService<ISalesRepository>();
            var data = await repository.GetNoticeAsync(orderId, orderItemId, CancellationToken.None);
            if (data.IsFailure)
            {
                logger.LogWarning("No se pudo preparar el aviso {Kind} del pedido {OrderId}: {Message}", kind, orderId, data.Message);
                return;
            }

            var notice = AdminNotice.From(kind, data.Value.Order, data.Value.Attend, byUserId);
            await hub.Clients.Group(AdminHub.OrdersGroup).SendAsync(AdminHub.NoticeMethod, notice, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "No se pudo enviar el aviso {Kind} del pedido {OrderId} al panel.", kind, orderId);
        }
    }
}
