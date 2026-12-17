using System.Diagnostics;
using System.Security.Cryptography;
using AppVentas.Web.Controllers;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Infrastructure.Settings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.DevChecks;

// F3/B3.6 · Checks de la entrega al cliente. El recorrido escribe (se salta en el hosting, A-017); los otros dos solo leen.

/// <summary>B3.6 · Regla de retención (3C), limpieza en seco y WhatsApp de soporte (6A). Solo lee.</summary>
public sealed class DeliveryRetentionCheck(
    DeliveryRetention retention,
    DeliveryFileCleanup cleanup,
    IOptions<DeliveryRetentionOptions> options,
    ISiteSettingsService settings) : IDevCheck
{
    public string Block => "B3.6";
    public string Name => "Plazo de los archivos";
    public string Description => "Revisa la regla: 30 días hasta 50 MB y 5 archivos, 15 si pasa de alguno; cuenta en seco cuántos archivos entregados siguen en disco y cuántos ya vencieron (no borra nada); dice si el WhatsApp de soporte está capturado.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var o = options.Value;
        var problems = new List<string>();
        if (retention.DaysFor(1024, 1) != o.LongDays) problems.Add($"Un archivo de 1 KB no da {o.LongDays} días.");
        if (retention.DaysFor(o.LongMaxBytes, o.LongMaxFiles) != o.LongDays) problems.Add("Justo en el límite no da el plazo largo.");
        if (retention.DaysFor(o.LongMaxBytes + 1, 1) != o.ShortDays) problems.Add($"Más de {OrderFileStore.Megabytes(o.LongMaxBytes)} no da {o.ShortDays} días.");
        if (retention.DaysFor(1024, o.LongMaxFiles + 1) != o.ShortDays) problems.Add($"Más de {o.LongMaxFiles} archivos no da {o.ShortDays} días.");
        if (SupportLinks.WhatsApp("55 1234 5678", "AV-0000-TEST") is not { } wa || !wa.StartsWith("https://wa.me/525512345678?text=", StringComparison.Ordinal))
            problems.Add("El enlace de WhatsApp de soporte no se arma bien.");
        if (SupportLinks.WhatsApp("123", "X") is not null) problems.Add("Un número inválido produjo enlace de soporte.");

        var dry = await cleanup.RunAsync(dryRun: true, ct);
        if (dry.IsFailure) return DevCheckResult.Fail("No se pudo consultar la BD.", watch.Elapsed, dry.Detail ?? dry.Message);
        var support = (await settings.GetAsync(ct)).OptionalText(SiteSettingKeys.SupportWhatsApp);
        watch.Stop();

        var summary = $"{dry.Value.Checked} archivos en disco de pedidos enviados o cancelados; {dry.Value.Expired} vencidos por borrar ({OrderFileStore.Megabytes(dry.Value.FreedBytes)}). "
                      + (o.CleanupEnabled ? $"Limpieza cada {o.CleanupEveryHours} h." : "Limpieza automática apagada.")
                      + (support is null ? " WhatsApp de soporte sin capturar (el ticket no muestra «¿Algo no funciona?»)." : " WhatsApp de soporte capturado.");
        return problems.Count == 0
            ? DevCheckResult.Ok(summary, watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} reglas fallaron.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B3.6 · Las acciones del ticket piden antifalsificación y tienen límite por IP; una firma inventada no descarga. Solo lee.</summary>
public sealed class TicketDeliveryEndpointsCheck(EndpointDataSource endpoints, ICustomerDeliveryService deliveries) : IDevCheck
{
    public string Block => "B3.6";
    public string Name => "Rutas de entregables protegidas";
    public string Description => "«Descargar» y «Mostrar» piden el token antifalsificación; las tres rutas (incluida la descarga firmada) tienen el límite por IP; una firma inventada responde «venció» sin tocar disco.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var problems = new List<string>();
        var actions = endpoints.Endpoints
            .Select(e => (Endpoint: e, Action: e.Metadata.GetMetadata<ControllerActionDescriptor>()))
            .Where(x => x.Action?.ControllerTypeInfo.AsType() == typeof(TicketController))
            .ToDictionary(x => x.Action!.ActionName, x => x.Endpoint);

        foreach (var (name, antiforgery) in new[] { (nameof(TicketController.Download), true), (nameof(TicketController.ShowKey), true), (nameof(TicketController.DownloadFile), false) })
        {
            if (!actions.TryGetValue(name, out var endpoint)) { problems.Add($"No existe la ruta {name}."); continue; }
            var limit = endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>();
            if (limit?.PolicyName != SalesServiceCollectionExtensions.DeliveryRateLimitPolicy) problems.Add($"{name} no tiene el límite «{SalesServiceCollectionExtensions.DeliveryRateLimitPolicy}».");
            if (antiforgery && endpoint.Metadata.GetMetadata<ValidateAntiForgeryTokenAttribute>() is null) problems.Add($"{name} no pide el token antifalsificación.");
        }

        var forged = await deliveries.OpenDownloadAsync("CfDJ8" + Convert.ToBase64String(RandomNumberGenerator.GetBytes(48)).Replace('+', '-').Replace('/', '_').TrimEnd('='), ct);
        if (forged.IsSuccess || forged.Message != CustomerDeliveryService.LinkExpired) problems.Add("Una firma inventada no respondió «venció».");
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok($"Descargar, Mostrar y la descarga firmada: antifalsificación y {SalesServiceCollectionExtensions.DeliveryRateLimitPerMinute} por minuto por IP.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} problemas.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B3.6 · Recorrido del cliente: entregables ocultos hasta «Enviada», descarga firmada, clave mostrada, registro para el admin y borrado por vencimiento.</summary>
public sealed class CustomerDeliveryFlowCheck(
    IOrderAdminService admin,
    IOrderService orders,
    ICustomerDeliveryService deliveries,
    DeliveryFileCleanup cleanup,
    DeliveryRetention retention,
    IOrderFileStore files,
    IAccountService accounts,
    IAuthRepository authRepository,
    ICatalogService catalog,
    ICatalogRepository catalogRepository,
    DevWriteGuard guard) : IDevCheck
{
    public string Block => "B3.6";
    public string Name => "Recorrido del cliente";
    public string Description => "Con una categoría dev- y un administrador __dev__ temporal: mientras el pedido está «Por realizar» el ticket dice «Estamos preparando» y no descarga; con «Enviada» la descarga firmada sirve el archivo y la clave se muestra, y las dos quedan para el admin; al corregir la entrega, un enlace firmado ya emitido deja de servir; el plazo es de 30 días y, pasado, la limpieza borra el archivo y el ticket dice «ya no está disponible». Después lo borra todo.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var adminUser = await NewAdminAsync(ct);
        var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Check entregas " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, null, "M", true), null, ct);
        var paths = new List<string>();
        try
        {
            if (adminUser is not { } userId) return DevCheckResult.Fail("No se pudo crear el administrador de prueba.", watch.Elapsed);
            if (category.IsFailure) return DevCheckResult.Fail("No se pudo crear la categoría de prueba.", watch.Elapsed, category.Detail ?? category.Message);
            var problems = new List<string>();
            var ids = new List<int>();
            foreach (var (name, delivery) in new[] { ("Clave", "Key"), ("Archivo", "File"), ("Enlace", "Link") })
            {
                var item = await catalog.SaveItemAsync(new ItemInput(null, category.Value, name, null, null, null, 50m, false, delivery, false, false, true, []), null, ct);
                if (item.IsFailure) return DevCheckResult.Fail($"No se pudo crear «{name}».", watch.Elapsed, item.Detail ?? item.Message);
                ids.Add(item.Value);
            }

            var phone = "+52" + RandomNumberGenerator.GetInt32(100_000_000, 999_999_999).ToString("D10");
            var created = await orders.CreateAsync(new OrderCreateInput("Check entregas", phone, null, null, ids.Select(OrderLineInput.Item).ToList()), ct);
            if (created.IsFailure) return DevCheckResult.Fail("No se pudo crear el pedido.", watch.Elapsed, created.Detail ?? created.Message);
            var (orderId, code, token) = (created.Value.Id, created.Value.Code, created.Value.AccessToken);

            var paid = await admin.ChangeStatusAsync(orderId, OrderStatuses.ToFulfill, "Pago verificado (check)", userId, null, ct);
            if (paid.IsFailure) return DevCheckResult.Fail("No se pudo confirmar el pago.", watch.Elapsed, paid.Detail ?? paid.Message);

            // 1. Entregas registradas con el pedido «Por realizar»: el cliente aún no las ve (1A).
            var view = (await admin.GetAsync(code, ct)).Value!;
            var plainKey = "CLAVE-" + suffix;
            foreach (var line in view.Detail.Deliverables)
            {
                var input = line.DeliveryType switch
                {
                    "Key" => new DeliveryInput(DeliveryInput.Key, plainKey, null, null),
                    "File" => new DeliveryInput(DeliveryInput.Upload, null, new MemoryStream(RandomNumberGenerator.GetBytes(1536)), "entrega.zip"),
                    _ => new DeliveryInput(DeliveryInput.Link, "https://example.com/" + suffix, null, null),
                };
                var saved = await admin.SaveDeliveryAsync(view, line.Id, input, userId, ct);
                if (saved.IsFailure) problems.Add($"Entrega de «{line.Name}»: {saved.Detail ?? saved.Message}");
            }
            var detail = (await orders.GetForCustomerAsync(code, token, ct)).Value!;
            var file = detail.Deliveries.FirstOrDefault(d => d.DeliveryType == "File");
            var key = detail.Deliveries.FirstOrDefault(d => d.DeliveryType == "Key");
            if (file is null || key is null) return DevCheckResult.Fail("No se registraron las entregas.", watch.Elapsed, string.Join("\n", problems));
            paths.Add(file.Value);
            if (file.SizeBytes != 1536) problems.Add($"El peso del archivo quedó en {file.SizeBytes?.ToString() ?? "vacío"} en vez de 1536.");
            if (!deliveries.Build(detail, null).Preparing) problems.Add("Con «Por realizar» el ticket no dice «Estamos preparando».");
            if ((await deliveries.CreateDownloadAsync(code, token, file.Id, ct)).IsSuccess) problems.Add("Se pudo descargar antes de «Enviada».");
            if ((await deliveries.ShowKeyAsync(code, token, key.Id, ct)).IsSuccess) problems.Add("Se pudo ver la clave antes de «Enviada».");

            // 2. «Enviada»: descarga firmada, clave mostrada y registro para el admin (2A, 4A, 5A).
            var sent = await admin.ChangeStatusAsync(orderId, OrderStatuses.Sent, null, userId, null, ct);
            if (sent.IsFailure) return DevCheckResult.Fail("No se pudo marcar como enviada.", watch.Elapsed, sent.Detail ?? sent.Message);
            if ((await deliveries.CreateDownloadAsync(code, "token-equivocado-" + suffix, file.Id, ct)).IsSuccess) problems.Add("Se pudo descargar con un token equivocado.");
            var signed = await deliveries.CreateDownloadAsync(code, token, file.Id, ct);
            var download = signed.IsSuccess ? await deliveries.OpenDownloadAsync(signed.Value, ct) : null;
            if (download is not { IsSuccess: true } || new FileInfo(download.Value.PhysicalPath).Length != 1536 || download.Value.FileName != "entrega.zip")
                problems.Add($"La descarga firmada no sirvió el archivo: {download?.Message ?? signed.Message}");
            var tampered = signed.IsSuccess ? await deliveries.OpenDownloadAsync(signed.Value[..^2] + (signed.Value[^2..] == "AA" ? "BB" : "AA"), ct) : null;
            if (tampered is { IsSuccess: true }) problems.Add("Una firma alterada descargó el archivo.");
            var shown = await deliveries.ShowKeyAsync(code, token, key.Id, ct);
            if (shown.Value != plainKey) problems.Add("La clave mostrada no coincide.");
            view = (await admin.GetAsync(code, ct)).Value!;
            if (view.CustomerActivity.Count(a => a.EventType == SalesEvents.DeliveryDownloaded && a.DeliveryId == file.Id) != 1
                || view.CustomerActivity.Count(a => a.EventType == SalesEvents.DeliveryKeyShown && a.DeliveryId == key.Id) != 1)
                problems.Add("El admin no ve una descarga y una clave mostrada.");
            var info = retention.For(view.Detail);
            if (info is not { Days: 30, ExpiresAt: not null } || info.ExpiresAt != info.BaseAt!.Value.AddDays(30)) problems.Add("El plazo de un archivo pequeño no es de 30 días desde el envío.");

            // 3. «Corregir entrega»: un enlace firmado ya emitido deja de servir; al reenviar vuelve a funcionar.
            var pending = await deliveries.CreateDownloadAsync(code, token, file.Id, ct);
            var back = await admin.ChangeStatusAsync(orderId, OrderStatuses.ToFulfill, "Corrección (check)", userId, null, ct);
            if (back.IsFailure || (pending.IsSuccess && (await deliveries.OpenDownloadAsync(pending.Value, ct)).IsSuccess)) problems.Add("Con el pedido corregido, un enlace firmado anterior siguió descargando.");
            var resent = await admin.ChangeStatusAsync(orderId, OrderStatuses.Sent, null, userId, null, ct);
            if (resent.IsFailure) problems.Add($"No se pudo reenviar: {resent.Detail ?? resent.Message}");

            // 4. Vencimiento (3C): la limpieza, solo sobre este pedido y con el reloj adelantado, borra el archivo.
            info = retention.For((await admin.GetAsync(code, ct)).Value!.Detail);
            var cleaned = await cleanup.RunAsync(dryRun: false, ct, info!.ExpiresAt!.Value.AddMinutes(1), orderId);
            detail = (await orders.GetForCustomerAsync(code, token, ct)).Value!;
            var expired = detail.Deliveries.First(d => d.Id == file.Id);
            if (cleaned.IsFailure || cleaned.Value.Expired != 1 || expired.FileExpiredAt is null || files.PhysicalPath(file.Value) is not null)
                problems.Add("La limpieza no borró el archivo vencido.");
            var gone = await deliveries.CreateDownloadAsync(code, token, file.Id, ct);
            if (gone.IsSuccess || gone.Message != CustomerDeliveryService.FileGone) problems.Add("Un archivo vencido no responde «ya no está disponible».");
            if (!deliveries.Build(detail, null).Items.Any(i => i.FileExpired)) problems.Add("El ticket no marca el archivo como vencido.");
            if ((await deliveries.ShowKeyAsync(code, token, key.Id, ct)).Value != plainKey) problems.Add("La clave dejó de mostrarse al vencer el archivo (no debe borrarse).");

            watch.Stop();
            return problems.Count == 0
                ? DevCheckResult.Ok($"Pedido {code}: oculto hasta «Enviada», descarga firmada, clave mostrada, registro para el admin, corrección y vencimiento a los 30 días.", watch.Elapsed)
                : DevCheckResult.Fail($"{problems.Count} reglas fallaron.", watch.Elapsed, string.Join("\n", problems));
        }
        finally
        {
            foreach (var path in paths) files.Delete(path);
            if (category.IsSuccess) await catalogRepository.DeleteDevCategoryAsync(category.Value, CancellationToken.None);
            if (adminUser is { } a) await authRepository.DeleteDevUserAsync(a, CancellationToken.None);
        }
    }

    private async Task<int?> NewAdminAsync(CancellationToken ct)
    {
        var phone = "+52" + RandomNumberGenerator.GetInt32(100_000_000, 999_999_999).ToString("D10");
        var created = await accounts.CreateUserAsync(phone, $"{DevData.Prefix}{Guid.NewGuid():N}@check", "frase temporal " + Guid.NewGuid().ToString("N")[..10],
            false, [Roles.Administrator], null, ct);
        return created.IsSuccess ? created.Value : null;
    }
}
