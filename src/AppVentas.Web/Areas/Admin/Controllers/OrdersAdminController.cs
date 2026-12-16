using System.Globalization;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace AppVentas.Web.Areas.Admin.Controllers;

/// <summary>
/// Pedidos en /admin (F3/B3.4): listado por pestañas (3A), detalle con línea de tiempo, comprobantes (1A), cambios de estado,
/// entregas (2A: archivo subido o enlace externo; clave cifrada), contacto (5A), claves reveladas con registro (6A) y nuevo enlace del ticket (7A).
/// Los permisos de cada cambio de estado los revisa la BD (sales.OrderStatusTransitions); aquí se ocultan las acciones que no aplican.
/// </summary>
[Route("admin/pedidos")]
[HasPermission(Permissions.Orders.View)]
public sealed class OrdersAdminController(
    IOrderAdminService admin,
    IOrderService orders,
    IOrderFileStore files,
    IOptions<OrderFileOptions> fileOptions,
    IOptions<RegionalSettings> regional,
    TimeProvider clock) : AdminControllerBase
{
    public const string MenuKey = "pedidos";

    private int UserId => AuthClaims.UserIdOf(User) ?? 0;
    private DateTime NowUtc => clock.GetUtcNow().UtcDateTime;

    [HttpGet("")]
    public async Task<IActionResult> Index(
        [FromQuery(Name = "vista")] string? vista, [FromQuery(Name = "q")] string? q, [FromQuery(Name = "estado")] string? estado,
        [FromQuery(Name = "canal")] string? canal, [FromQuery(Name = "desde")] string? desde, [FromQuery(Name = "hasta")] string? hasta,
        [FromQuery(Name = "pagina")] int pagina = 1, CancellationToken ct = default)
    {
        var tab = OrderTabs.FromSlug(vista);
        var tabStatuses = OrderTabs.Items.First(t => t.Key == tab).Statuses;
        var search = string.IsNullOrWhiteSpace(q) ? null : q.Trim()[..Math.Min(q.Trim().Length, 100)];
        var filters = new AdminOrderFilters(
            tab, search,
            estado is not null && tabStatuses.Contains(estado) ? estado : null,
            AdminOrderListViewModel.Channels.Any(c => c.Value == canal) ? canal : null,
            ParseDate(desde), ParseDate(hasta), Math.Max(1, pagina));

        // Un código completo lleva directo al pedido.
        if (search is not null && OrderCodes.IsValidCode(OrderCodes.NormalizeCode(search)))
        {
            var found = await admin.GetAsync(search, ct);
            if (found.IsSuccess && found.Value is not null) return Redirect($"/admin/pedidos/{found.Value.Detail.Order.Code}");
        }

        var digits = search is null ? null : new string(search.Where(char.IsAsciiDigit).ToArray());
        var region = regional.Value;
        var query = new OrderSearchQuery(
            tab, search, digits is { Length: >= 4 } ? digits[..Math.Min(digits.Length, 16)] : null, filters.Status, filters.Channel,
            filters.From is { } from ? region.ToUtc(from.ToDateTime(TimeOnly.MinValue)) : null,
            filters.To is { } to ? region.ToUtc(to.AddDays(1).ToDateTime(TimeOnly.MinValue)) : null,
            filters.Page, OrderAdminService.PageSize);
        var page = await admin.SearchAsync(query, ct);
        if (page.IsFailure) return Problem(page);
        var machine = await orders.GetStateMachineAsync(ct);
        if (machine.IsFailure) return Problem(machine);

        Prepare("Pedidos");
        return View("~/Areas/Admin/Views/OrdersAdmin/Index.cshtml",
            new AdminOrderListViewModel(filters, page.Value, machine.Value, region.ToLocal));
    }

    [HttpGet("{codigo}")]
    public async Task<IActionResult> Detail(string codigo, CancellationToken ct)
    {
        var view = await LoadAsync(codigo, ct);
        if (view.Result is not null) return view.Result;
        return DetailView(view.Value!);
    }

    /* ===== Estado ===== */

    [HttpPost("{codigo}/estado")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeStatus(string codigo, [FromForm(Name = "a")] string? toStatus, [FromForm(Name = "comentario")] string? comment,
        [FromForm(Name = "version")] string? version, CancellationToken ct)
    {
        var view = await LoadAsync(codigo, ct);
        if (view.Result is not null) return view.Result;
        if (string.IsNullOrEmpty(toStatus) || !OrderStatuses.All.Contains(toStatus)) return BadRequest();

        var trimmed = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        if (trimmed is { Length: > 500 }) return Back(codigo, "El comentario puede tener hasta 500 caracteres.", error: true);
        var result = await admin.ChangeStatusAsync(view.Value!.Detail.Order.Id, toStatus, trimmed, UserId, ParseVersion(version), ct);
        var name = view.Value.Machine.NameOf(toStatus);
        return result.IsSuccess ? Back(codigo, $"Listo: el pedido quedó «{name}».") : Back(codigo, Message(result), error: true);
    }

    /* ===== Comprobantes (1A) ===== */

    [HttpPost("{codigo}/comprobante")]
    [ValidateAntiForgeryToken]
    [HasPermission(Permissions.Orders.Confirm)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 6 * 1024 * 1024)]
    public async Task<IActionResult> AddReceipt(string codigo, IFormFile? archivo, CancellationToken ct)
    {
        var view = await LoadAsync(codigo, ct);
        if (view.Result is not null) return view.Result;
        if (archivo is null || archivo.Length == 0) return Back(codigo, "Elige la imagen o el PDF del comprobante.", error: true, anchor: "comprobantes");
        if (archivo.Length > fileOptions.Value.ReceiptMaxBytes)
            return Back(codigo, $"El comprobante pesa más de {OrderFileStore.Megabytes(fileOptions.Value.ReceiptMaxBytes)}.", error: true, anchor: "comprobantes");

        await using var stream = archivo.OpenReadStream();
        var result = await admin.AddReceiptAsync(view.Value!.Detail.Order.Id, stream, archivo.FileName, UserId, ct);
        return result.IsSuccess
            ? Back(codigo, "Comprobante registrado. Revísalo y confirma el pago.", anchor: "comprobantes")
            : Back(codigo, Message(result), error: true, anchor: "comprobantes");
    }

    [HttpGet("{codigo}/comprobantes/{id:int}")]
    public async Task<IActionResult> Receipt(string codigo, int id, CancellationToken ct)
    {
        var view = await LoadAsync(codigo, ct);
        if (view.Result is not null) return view.Result;
        var receipt = view.Value!.Detail.Receipts.FirstOrDefault(r => r.Id == id);
        var path = files.PhysicalPath(receipt?.FilePath);
        if (receipt is null || path is null) return NotFound();

        PrivateFileHeaders();
        var ext = receipt.ContentType == "application/pdf" ? ".pdf" : ".webp";
        Response.Headers[HeaderNames.ContentDisposition] = new ContentDispositionHeaderValue("inline")
        {
            FileNameStar = $"comprobante-{view.Value.Detail.Order.Code}-{receipt.Id}{ext}",
        }.ToString();
        return PhysicalFile(path, receipt.ContentType);
    }

    /* ===== Entregas (2A, 6A) ===== */

    [HttpPost("{codigo}/entregas/{lineaId:int}")]
    [ValidateAntiForgeryToken]
    [HasPermission(Permissions.Orders.Deliver)]
    [RequestSizeLimit(26 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 26 * 1024 * 1024)]
    public async Task<IActionResult> SaveDelivery(string codigo, int lineaId, [FromForm(Name = "modo")] string? mode,
        [FromForm(Name = "valor")] string? value, IFormFile? archivo, CancellationToken ct)
    {
        var view = await LoadAsync(codigo, ct);
        if (view.Result is not null) return view.Result;
        var anchor = $"linea-{lineaId}";
        if (mode == DeliveryInput.Upload && archivo is { Length: > 0 } && archivo.Length > fileOptions.Value.DeliveryMaxBytes)
            return Back(codigo, $"El archivo pesa más de {OrderFileStore.Megabytes(fileOptions.Value.DeliveryMaxBytes)}. Para algo más grande usa un enlace externo.", error: true, anchor: anchor);

        await using var stream = archivo is { Length: > 0 } ? archivo.OpenReadStream() : null;
        var input = new DeliveryInput(mode ?? "", value, stream, archivo?.FileName);
        var result = await admin.SaveDeliveryAsync(view.Value!, lineaId, input, UserId, ct);
        return result.IsSuccess ? Back(codigo, "Entrega guardada.", anchor: anchor) : Back(codigo, Message(result), error: true, anchor: anchor);
    }

    [HttpGet("{codigo}/entregas/{id:int}/archivo")]
    public async Task<IActionResult> DeliveryFile(string codigo, int id, CancellationToken ct)
    {
        var view = await LoadAsync(codigo, ct);
        if (view.Result is not null) return view.Result;
        var delivery = view.Value!.Detail.Deliveries.FirstOrDefault(d => d.Id == id && d.DeliveryType == "File");
        var path = files.PhysicalPath(delivery?.Value);
        if (delivery is null || path is null) return NotFound();

        // Siempre como descarga y sin interpretar: puede ser cualquier tipo de archivo.
        PrivateFileHeaders();
        return PhysicalFile(path, "application/octet-stream", delivery.FileName ?? $"entrega-{id}");
    }

    [HttpPost("{codigo}/entregas/{id:int}/revelar")]
    [ValidateAntiForgeryToken]
    [HasPermission(Permissions.Orders.Deliver)]
    public async Task<IActionResult> RevealKey(string codigo, int id, CancellationToken ct)
    {
        var view = await LoadAsync(codigo, ct);
        if (view.Result is not null) return view.Result;
        Response.Headers.CacheControl = "no-store";
        var result = await admin.RevealKeyAsync(view.Value!, id, UserId, ct);
        if (result.IsFailure) return StatusCode(result.Code == BusinessErrorCode.NotFound ? 404 : 503, new { message = Message(result) });
        if (result.Value is null) return StatusCode(500, new { message = "No se pudo descifrar la clave. Revisa la carpeta de llaves (A-020) o captúrala otra vez." });
        return Json(new { value = result.Value });
    }

    /* ===== Enlace del ticket (7A) ===== */

    [HttpPost("{codigo}/enlace")]
    [ValidateAntiForgeryToken]
    [HasPermission(Permissions.Orders.Confirm)]
    public async Task<IActionResult> RegenerateLink(string codigo, CancellationToken ct)
    {
        var view = await LoadAsync(codigo, ct);
        if (view.Result is not null) return view.Result;
        var token = await admin.RegenerateLinkAsync(view.Value!.Detail.Order.Id, UserId, ct);
        if (token.IsFailure) return Back(codigo, Message(token), error: true);

        // El enlace nuevo se muestra una sola vez: esta respuesta no se guarda ni se redirige (el token no pasa por TempData).
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var url = $"{Request.Scheme}://{Request.Host}{Request.PathBase}{TicketLinks.Url(view.Value.Detail.Order.Code, token.Value)}";
        var reloaded = await LoadAsync(codigo, ct);
        if (reloaded.Result is not null) return reloaded.Result;
        TempData["av-toast"] = "Enlace nuevo generado. El anterior ya no funciona.";
        return DetailView(reloaded.Value!, url);
    }

    /* ===== Apoyo ===== */

    private IActionResult DetailView(AdminOrderView view, string? newTicketUrl = null)
    {
        Prepare($"Pedido {view.Detail.Order.Code}");
        return View("~/Areas/Admin/Views/OrdersAdmin/Detail.cshtml",
            new AdminOrderDetailViewModel(view, User, regional.Value.ToLocal, NowUtc, newTicketUrl));
    }

    private async Task<(AdminOrderView? Value, IActionResult? Result)> LoadAsync(string codigo, CancellationToken ct)
    {
        var view = await admin.GetAsync(codigo, ct);
        if (view.IsFailure) return (null, Problem(view));
        return view.Value is null ? (null, NotFound()) : (view.Value, null);
    }

    private void Prepare(string title)
    {
        SetActiveMenu(MenuKey);
        ViewData["Title"] = title;
    }

    /// <summary>Tras un POST: vuelve al detalle con un aviso (PRG).</summary>
    private IActionResult Back(string codigo, string message, bool error = false, string? anchor = null)
    {
        TempData["av-toast"] = error ? $"bi-exclamation-circle|{message}" : message;
        return LocalRedirect($"/admin/pedidos/{OrderCodes.NormalizeCode(codigo)}{(anchor is null ? "" : "#" + anchor)}");
    }

    private void PrivateFileHeaders()
    {
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "sandbox; default-src 'none'; img-src 'self'; style-src 'unsafe-inline'";
    }

    private ObjectResult Problem(Result result) => StatusCode(StatusCodes.Status503ServiceUnavailable, result.Detail ?? result.Message);

    private static string Message(Result result) => result.Detail ?? result.Message ?? "No se pudo guardar. Intenta de nuevo.";

    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;

    private static byte[]? ParseVersion(string? value)
    {
        if (string.IsNullOrEmpty(value)) return null;
        var buffer = new byte[8];
        return Convert.TryFromBase64String(value, buffer, out var written) && written == 8 ? buffer : null;
    }
}
