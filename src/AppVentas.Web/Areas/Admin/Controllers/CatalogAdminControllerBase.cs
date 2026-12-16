using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AppVentas.Web.Areas.Admin.Controllers;

/// <summary>
/// Base de los controladores del catálogo en /admin (F2/B2.7): categoría actual, encabezado con pestañas,
/// avisos (toast) y respuestas de los POST rápidos (redirección o JSON con fetch).
/// </summary>
[HasPermission(Permissions.Catalog.View)]
public abstract class CatalogAdminControllerBase(ICatalogService catalog) : AdminControllerBase
{
    public const string MenuKey = "catalogo";

    protected ICatalogService Catalog { get; } = catalog;

    protected bool CanEdit => User.HasClaim(AuthClaims.Permission, Permissions.Catalog.Edit);
    protected int? UserId => AuthClaims.UserIdOf(User);

    protected AdminCategoryHeader Header(CategoryView view, string tab, string? crumb = null) => new(view.Category, tab, CanEdit, crumb);

    /// <summary>La categoría con sus atributos y botones; 404 si no existe, 503 si falla la BD.</summary>
    protected async Task<(CategoryView? Value, IActionResult? Result)> LoadAsync(int id, CancellationToken ct)
    {
        var view = await Catalog.GetAdminCategoryAsync(id, ct);
        if (view.IsFailure) return (null, Problem(view));
        return view.Value is null ? (null, NotFound()) : (view.Value, null);
    }

    protected void Prepare(string title)
    {
        SetActiveMenu(MenuKey);
        ViewData["Title"] = title;
    }

    protected void Toast(string message, string? icon = null) =>
        TempData["av-toast"] = icon is null ? message : $"{icon}|{message}";

    protected void AddError(Result result) => ModelState.AddModelError(string.Empty, result.Detail ?? result.Message ?? "No se pudo guardar.");

    /// <summary>Tras un POST rápido (mover, activar): vuelve a la página con un aviso. Con fetch (Accept JSON) responde sin redirigir.</summary>
    protected IActionResult Done(Result result, string? success, string returnUrl)
    {
        var wantsJson = Request.Headers.Accept.Any(a => a?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true);
        if (wantsJson)
        {
            return result.IsSuccess
                ? Json(new { message = success })
                : StatusCode(result.Code == BusinessErrorCode.NotFound ? 404 : 400, new { message = result.Detail ?? result.Message });
        }

        if (result.IsFailure) Toast(result.Detail ?? result.Message ?? "No se pudo guardar.", "bi-exclamation-circle");
        else if (success is not null) Toast(success);
        return LocalRedirect(returnUrl);
    }

    protected ObjectResult Problem(Result result) =>
        StatusCode(StatusCodes.Status503ServiceUnavailable, result.Detail ?? result.Message);

    protected string LocalOr(string? url, string fallback) => !string.IsNullOrEmpty(url) && Url.IsLocalUrl(url) ? url : fallback;

    /// <summary>Contiene el texto sin acentos ni mayúsculas.</summary>
    protected static bool Matches(string? text, string search) =>
        text is not null && System.Globalization.CultureInfo.GetCultureInfo("es-MX").CompareInfo
            .IndexOf(text, search, System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0;
}
