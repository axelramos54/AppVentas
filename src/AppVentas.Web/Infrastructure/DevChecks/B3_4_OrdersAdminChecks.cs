using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Sales;
using Microsoft.Extensions.Options;
using SkiaSharp;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>Muestras de archivos para los checks y pruebas de B3.4.</summary>
public static class OrderFileSamples
{
    /// <summary>PNG de 8 × 8 generado al momento.</summary>
    public static byte[] Png()
    {
        using var bitmap = new SKBitmap(8, 8);
        bitmap.Erase(new SKColor(91, 107, 127));
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    /// <summary>PDF mínimo válido (cabecera y %%EOF).</summary>
    public static byte[] Pdf() => Encoding.ASCII.GetBytes("%PDF-1.4\n1 0 obj<</Type/Catalog>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF\n");
}

/// <summary>B3.4 · Archivos de los pedidos: tipos y tamaños aceptados, conversión a WebP y rutas seguras. Solo toca archivos temporales.</summary>
public sealed class OrderFilesCheck(IOrderFileStore files, IOptions<OrderFileOptions> options) : IDevCheck
{
    public string Block => "B3.4";
    public string Name => "Archivos de pedidos";
    public string Description => "Un comprobante en PNG se guarda como WebP (sin metadatos) y un PDF válido tal cual; rechaza texto disfrazado, un PDF incompleto y un archivo más grande que el límite; guarda una entrega con su extensión; las rutas con «..» no se sirven. Borra lo que guardó; no toca la BD.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var problems = new List<string>();
        var saved = new List<string>();
        try
        {
            var png = await files.SaveReceiptAsync(new MemoryStream(OrderFileSamples.Png()), "foto.png", ct);
            if (png.IsFailure || png.Value.ContentType != "image/webp" || !png.Value.Path.EndsWith(".webp", StringComparison.Ordinal)) problems.Add("Un PNG no se guardó como WebP.");
            else saved.Add(png.Value.Path);

            var pdf = await files.SaveReceiptAsync(new MemoryStream(OrderFileSamples.Pdf()), "spei.pdf", ct);
            if (pdf.IsFailure || pdf.Value.ContentType != "application/pdf") problems.Add("Un PDF válido no se aceptó.");
            else saved.Add(pdf.Value.Path);

            var text = await files.SaveReceiptAsync(new MemoryStream("hola"u8.ToArray()), "comprobante.jpg", ct);
            var cut = await files.SaveReceiptAsync(new MemoryStream(Encoding.ASCII.GetBytes("%PDF-1.4\nincompleto")), "a.pdf", ct);
            var big = await files.SaveReceiptAsync(new MemoryStream(new byte[options.Value.ReceiptMaxBytes + 1]), "grande.pdf", ct);
            if (text.IsSuccess) problems.Add("Aceptó un texto con extensión .jpg.");
            if (cut.IsSuccess) problems.Add("Aceptó un PDF incompleto.");
            if (big.IsSuccess) problems.Add("Aceptó un comprobante más grande que el límite.");

            var delivery = await files.SaveDeliveryAsync(new MemoryStream(RandomNumberGenerator.GetBytes(2048)), "programa.zip", ct);
            if (delivery.IsFailure || !delivery.Value.Path.EndsWith(".zip", StringComparison.Ordinal) || delivery.Value.SizeBytes != 2048) problems.Add("No se guardó una entrega de 2 KB.");
            else saved.Add(delivery.Value.Path);

            if (files.PhysicalPath("comprobantes/202612/../../../appsettings.json") is not null || files.PhysicalPath("../llaves/key.xml") is not null)
                problems.Add("Una ruta con «..» se resolvió.");
            foreach (var path in saved)
                if (files.PhysicalPath(path) is null) problems.Add($"No se encontró {path} después de guardarlo.");
        }
        finally
        {
            foreach (var path in saved) files.Delete(path);
        }

        if (saved.Any(p => files.PhysicalPath(p) is not null)) problems.Add("No se pudieron borrar los archivos de prueba.");
        watch.Stop();
        return problems.Count == 0
            ? DevCheckResult.Ok($"Comprobantes hasta {OrderFileStore.Megabytes(options.Value.ReceiptMaxBytes)} (imagen → WebP o PDF) y entregas hasta {OrderFileStore.Megabytes(options.Value.DeliveryMaxBytes)}.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} problemas.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B3.4 · Un pedido de prueba recorre todos los estados desde el admin, con permisos, conflictos y registro de claves.</summary>
public sealed class OrderAdminFlowCheck(
    IOrderAdminService admin,
    IOrderService orders,
    IOrderFileStore files,
    IAccountService accounts,
    IAuthRepository authRepository,
    ICatalogService catalog,
    ICatalogRepository catalogRepository,
    DevWriteGuard guard) : IDevCheck
{
    public string Block => "B3.4";
    public string Name => "Recorrido desde el admin";
    public string Description => "Con una categoría dev- y dos usuarios __dev__ temporales (administrador y cliente): el pedido aparece en «Esperando pago» y se encuentra por teléfono; una transición inválida da un error claro; confirmar sin comprobante pide nota (4A); comprobante → rechazo → otro comprobante → pago; un cambio con una versión vieja se rechaza (conflicto entre dos admins); entregas de clave, enlace y archivo; la clave revelada queda registrada (6A); enviada → terminada; el enlace nuevo invalida el anterior (7A); alguien sin permiso no puede actuar. Después lo borra todo.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminUser = await NewUserAsync(Roles.Administrator, ct);
        var customerUser = await NewUserAsync(Roles.Customer, ct);
        var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Check pedidos " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, null, "M", true), null, ct);
        var paths = new List<string>();
        try
        {
            if (adminUser is null || customerUser is null) return DevCheckResult.Fail("No se pudieron crear los usuarios de prueba.", watch.Elapsed);
            if (category.IsFailure) return DevCheckResult.Fail("No se pudo crear la categoría de prueba.", watch.Elapsed, category.Detail ?? category.Message);
            var userId = adminUser.Value;
            var problems = new List<string>();
            var ids = new List<int>();
            foreach (var (name, price, delivery) in new[] { ("Clave", 100m, "Key"), ("Enlace", 80m, "Link"), ("Archivo", 60m, "File") })
            {
                var item = await catalog.SaveItemAsync(new ItemInput(null, category.Value, name, null, null, null, price, false, delivery, false, false, true, []), null, ct);
                if (item.IsFailure) return DevCheckResult.Fail($"No se pudo crear «{name}».", watch.Elapsed, item.Detail ?? item.Message);
                ids.Add(item.Value);
            }

            var phone = "+52" + RandomNumberGenerator.GetInt32(100_000_000, 999_999_999).ToString("D10");
            var created = await orders.CreateAsync(new OrderCreateInput("Check pedidos", phone, null, null, ids.Select(OrderLineInput.Item).ToList()), ct);
            if (created.IsFailure) return DevCheckResult.Fail("No se pudo crear el pedido.", watch.Elapsed, created.Detail ?? created.Message);
            var order = created.Value;

            // 1. Listado: pestaña «Esperando pago» y búsqueda por teléfono.
            var digits = phone[^6..];
            var waiting = await admin.SearchAsync(new OrderSearchQuery(OrderTabs.Waiting, digits, digits, null, null, null, null, 1, 25), ct);
            if (waiting.IsFailure || waiting.Value.Items.All(r => r.Code != order.Code) || waiting.Value.Counts.Waiting < 1) problems.Add("No apareció en «Esperando pago» buscando por teléfono.");
            var attend = await admin.SearchAsync(new OrderSearchQuery(OrderTabs.Attend, order.Code, null, null, null, null, null, 1, 25), ct);
            if (attend.IsFailure || attend.Value.Items.Count != 0) problems.Add("Apareció en «Por atender» sin comprobante.");

            // 2. Transición inválida (mensaje claro), sin nota (4A) y sin permiso.
            var invalid = await admin.ChangeStatusAsync(order.Id, OrderStatuses.Completed, null, userId, null, ct);
            if (invalid.Code != BusinessErrorCode.InvalidTransition || invalid.Detail?.Contains("«Pendiente de pago»", StringComparison.Ordinal) != true)
                problems.Add($"Pendiente → Terminada: se esperaba un error claro y fue «{invalid.Detail ?? invalid.Message}».");
            var noNote = await admin.ChangeStatusAsync(order.Id, OrderStatuses.ToFulfill, null, userId, null, ct);
            if (noNote.Code != BusinessErrorCode.InvalidData) problems.Add("Confirmó el pago sin comprobante y sin nota.");
            var stranger = await admin.AddReceiptAsync(order.Id, new MemoryStream(OrderFileSamples.Png()), "x.png", customerUser.Value, ct);
            var strangerCancel = await admin.ChangeStatusAsync(order.Id, OrderStatuses.Cancelled, "x", customerUser.Value, null, ct);
            if (stranger.Code != BusinessErrorCode.Forbidden || strangerCancel.Code != BusinessErrorCode.Forbidden) problems.Add("Un cliente pudo registrar un comprobante o cancelar.");

            // 3. Comprobante → rechazo → otro comprobante → pago (y conflicto con una versión vieja).
            var stale = (await admin.GetAsync(order.Code, ct)).Value!.Detail.Order.RowVer;
            var first = await admin.AddReceiptAsync(order.Id, new MemoryStream(OrderFileSamples.Png()), "comprobante.png", userId, ct);
            if (first.IsFailure) problems.Add($"No se registró el comprobante: {first.Detail ?? first.Message}");
            var conflict = await admin.ChangeStatusAsync(order.Id, OrderStatuses.Rejected, "Ilegible", userId, stale, ct);
            if (conflict.Code != BusinessErrorCode.Conflict) problems.Add("Un cambio con la versión vieja no dio conflicto.");
            var rejected = await admin.ChangeStatusAsync(order.Id, OrderStatuses.Rejected, "Ilegible", userId, null, ct);
            var second = await admin.AddReceiptAsync(order.Id, new MemoryStream(OrderFileSamples.Pdf()), "spei.pdf", userId, ct);
            var paid = await admin.ChangeStatusAsync(order.Id, OrderStatuses.ToFulfill, null, userId, null, ct);
            if (rejected.IsFailure || second.IsFailure || paid.IsFailure) problems.Add($"Rechazo → comprobante → pago falló: {rejected.Detail ?? second.Detail ?? paid.Detail}");

            // 4. Entregas: clave, enlace y archivo; enviar antes de tiempo no se puede.
            var view = (await admin.GetAsync(order.Code, ct)).Value!;
            paths.AddRange(view.Detail.Receipts.Select(r => r.FilePath));
            var early = await admin.ChangeStatusAsync(order.Id, OrderStatuses.Sent, null, userId, null, ct);
            if (early.Code != BusinessErrorCode.InvalidTransition) problems.Add("Se marcó como enviada sin entregas.");
            var plainKey = "CLAVE-" + suffix;
            foreach (var line in view.Detail.Deliverables)
            {
                var input = line.DeliveryType switch
                {
                    "Key" => new DeliveryInput(DeliveryInput.Key, plainKey, null, null),
                    "File" => new DeliveryInput(DeliveryInput.Upload, null, new MemoryStream(RandomNumberGenerator.GetBytes(1024)), "entrega.zip"),
                    _ => new DeliveryInput(DeliveryInput.Link, "https://example.com/" + suffix, null, null),
                };
                var saved = await admin.SaveDeliveryAsync(view, line.Id, input, userId, ct);
                if (saved.IsFailure) problems.Add($"Entrega de «{line.Name}»: {saved.Detail ?? saved.Message}");
            }

            view = (await admin.GetAsync(order.Code, ct)).Value!;
            paths.AddRange(view.Detail.Deliveries.Where(d => d.DeliveryType == "File").Select(d => d.Value));
            var key = view.Detail.Deliveries.FirstOrDefault(d => d.DeliveryType == "Key");
            var revealed = key is null ? null : await admin.RevealKeyAsync(view, key.Id, userId, ct);
            if (revealed is null || revealed.Value != plainKey) problems.Add("La clave revelada no coincide.");
            view = (await admin.GetAsync(order.Code, ct)).Value!;
            if (key is null || !view.Extras.KeyReveals.Any(r => r.DeliveryId == key.Id && r.UserId == userId)) problems.Add("La revelación de la clave no quedó registrada con la persona.");
            if (view.Detail.Deliveries.Count != 3 || paths.Any(p => files.PhysicalPath(p) is null)) problems.Add("Faltan entregas o archivos en disco.");

            // 5. Enviada → Terminada y pestaña «Cerrados».
            var sent = await admin.ChangeStatusAsync(order.Id, OrderStatuses.Sent, null, userId, null, ct);
            var done = await admin.ChangeStatusAsync(order.Id, OrderStatuses.Completed, null, userId, null, ct);
            if (sent.IsFailure || done.IsFailure) problems.Add($"Enviada → Terminada falló: {sent.Detail ?? done.Detail}");
            var closed = await admin.SearchAsync(new OrderSearchQuery(OrderTabs.Closed, order.Code, null, null, null, null, null, 1, 25), ct);
            if (closed.IsFailure || closed.Value.Items.SingleOrDefault()?.Status != OrderStatuses.Completed) problems.Add("No quedó en «Cerrados» como Terminada.");

            // 6. Enlace nuevo (7A): el anterior deja de abrir el ticket.
            var token = await admin.RegenerateLinkAsync(order.Id, userId, ct);
            var oldOpens = (await orders.GetForCustomerAsync(order.Code, order.AccessToken, ct)).Value is not null;
            var newOpens = token.IsSuccess && (await orders.GetForCustomerAsync(order.Code, token.Value, ct)).Value is not null;
            if (oldOpens || !newOpens) problems.Add("El enlace nuevo no reemplazó al anterior.");

            view = (await admin.GetAsync(order.Code, ct)).Value!;
            if (view.Detail.History.Count != 7) problems.Add($"La línea de tiempo tiene {view.Detail.History.Count} cambios en vez de 7.");
            watch.Stop();
            return problems.Count == 0
                ? DevCheckResult.Ok($"Pedido {order.Code}: todos los estados, entregas de los tres tipos, clave registrada y enlace renovado.", watch.Elapsed)
                : DevCheckResult.Fail($"{problems.Count} reglas fallaron.", watch.Elapsed, string.Join("\n", problems));
        }
        finally
        {
            foreach (var path in paths) files.Delete(path);
            if (category.IsSuccess) await catalogRepository.DeleteDevCategoryAsync(category.Value, CancellationToken.None);
            if (adminUser is { } a) await authRepository.DeleteDevUserAsync(a, CancellationToken.None);
            if (customerUser is { } c) await authRepository.DeleteDevUserAsync(c, CancellationToken.None);
        }
    }

    private async Task<int?> NewUserAsync(string role, CancellationToken ct)
    {
        var phone = "+52" + RandomNumberGenerator.GetInt32(100_000_000, 999_999_999).ToString("D10");
        var created = await accounts.CreateUserAsync(phone, $"{DevData.Prefix}{Guid.NewGuid():N}@check", "frase temporal " + Guid.NewGuid().ToString("N")[..10],
            false, [role], null, ct);
        return created.IsSuccess ? created.Value : null;
    }
}
