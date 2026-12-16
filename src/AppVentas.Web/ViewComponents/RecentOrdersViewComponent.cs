using AppVentas.Web.Infrastructure.Sales;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.ViewComponents;

/// <summary>
/// «Tus pedidos recientes» (F3/B3.3, 4A): los tickets recordados en este navegador con su estado.
/// Sin la cookie av_orders no consulta la BD ni muestra nada; si la BD falla, tampoco.
/// </summary>
public sealed class RecentOrdersViewComponent(IOrderService orders, ILogger<RecentOrdersViewComponent> logger) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        IReadOnlyList<RecentOrderView> recent = [];
        try
        {
            recent = await RecentTickets.LoadAsync(HttpContext, orders, HttpContext.RequestAborted);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "No se pudieron leer los pedidos recientes.");
        }

        return recent.Count == 0 ? Content("") : View(recent);
    }
}
