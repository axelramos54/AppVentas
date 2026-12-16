using AppVentas.Web.Infrastructure.Sales;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.ViewComponents;

/// <summary>
/// Indicador del carrito en la barra (F3/B3.2): número de servicios y, para el detalle, qué elementos ya están (4A).
/// Solo consulta la BD si hay carrito posible (sesión o cookie av_cart); si la BD falla, se muestra vacío sin romper la página ni duplicar el error en el log.
/// </summary>
public sealed class CartIndicatorViewComponent(ICartService carts, CartIdentity identity, ILogger<CartIndicatorViewComponent> logger) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var summary = CartSummary.Empty;
        if (identity.Current(HttpContext) is { } owner)
        {
            try
            {
                var result = await carts.GetSummaryAsync(owner, HttpContext.RequestAborted);
                if (result.IsSuccess) summary = result.Value;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Solo a la consola: con la BD caída la página ya registra el error real; aquí no se duplica en el log.
                logger.LogWarning(ex, "No se pudo leer el resumen del carrito.");
            }
        }

        return View(summary);
    }
}
