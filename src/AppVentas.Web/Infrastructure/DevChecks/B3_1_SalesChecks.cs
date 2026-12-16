using System.Diagnostics;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Sales;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B3.1 · La máquina de estados en la BD es la aprobada (1A) y cada transición pide un permiso que existe.</summary>
public sealed class OrderStateMachineCheck(IOrderService orders) : IDevCheck
{
    public string Block => "B3.1";
    public string Name => "Máquina de estados";
    public string Description => "Lee estados y transiciones de la BD: los 7 estados, finales sin salida, todos llegan a Terminada o Cancelada, cancelar pide motivo y cada transición pide un permiso conocido. Solo lectura.";

    private static readonly (string From, string To)[] Expected =
    [
        (OrderStatuses.PendingPayment, OrderStatuses.ReceiptReceived), (OrderStatuses.PendingPayment, OrderStatuses.ToFulfill), (OrderStatuses.PendingPayment, OrderStatuses.Cancelled),
        (OrderStatuses.ReceiptReceived, OrderStatuses.ToFulfill), (OrderStatuses.ReceiptReceived, OrderStatuses.Rejected), (OrderStatuses.ReceiptReceived, OrderStatuses.Cancelled),
        (OrderStatuses.Rejected, OrderStatuses.ReceiptReceived), (OrderStatuses.Rejected, OrderStatuses.Cancelled),
        (OrderStatuses.ToFulfill, OrderStatuses.Sent), (OrderStatuses.ToFulfill, OrderStatuses.Cancelled),
        (OrderStatuses.Sent, OrderStatuses.Completed), (OrderStatuses.Sent, OrderStatuses.ToFulfill),
    ];

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var loaded = await orders.GetStateMachineAsync(ct);
        if (loaded.IsFailure) return DevCheckResult.Fail("No se pudo leer la máquina de estados.", watch.Elapsed, loaded.Detail ?? loaded.Message);
        var machine = loaded.Value;
        var problems = new List<string>();

        if (!machine.Statuses.Select(s => s.Code).Order().SequenceEqual(OrderStatuses.All.Order())) problems.Add("Los estados no son los 7 esperados.");
        var actual = machine.Transitions.Select(t => (t.FromStatus, t.ToStatus)).ToHashSet();
        problems.AddRange(Expected.Where(e => !actual.Contains(e)).Select(e => $"Falta {e.From} → {e.To}."));
        problems.AddRange(actual.Where(a => !Expected.Contains(a)).Select(a => $"Sobra {a.FromStatus} → {a.ToStatus}."));
        foreach (var final in machine.Statuses.Where(s => s.IsFinal))
            if (machine.From(final.Code).Count > 0) problems.Add($"{final.Name} es final y tiene salidas.");
        problems.AddRange(machine.Transitions.Where(t => !Permissions.All.Contains(t.Permission)).Select(t => $"{t.FromStatus} → {t.ToStatus} pide {t.Permission}, que no existe."));
        problems.AddRange(machine.Transitions.Where(t => t.ToStatus == OrderStatuses.Cancelled && (!t.RequiresComment || t.AllowSystem))
            .Select(t => $"Cancelar desde {t.FromStatus} debe pedir motivo y hacerlo una persona."));

        // Desde cualquier estado no final se llega a uno final.
        foreach (var status in machine.Statuses.Where(s => !s.IsFinal))
        {
            var seen = new HashSet<string> { status.Code };
            var queue = new Queue<string>([status.Code]);
            while (queue.TryDequeue(out var current))
                foreach (var next in machine.From(current).Select(t => t.ToStatus).Where(seen.Add)) queue.Enqueue(next);
            if (!seen.Contains(OrderStatuses.Completed) && !seen.Contains(OrderStatuses.Cancelled)) problems.Add($"{status.Name} no llega a un estado final.");
        }
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok($"{machine.Statuses.Count} estados y {machine.Transitions.Count} transiciones como se aprobaron.", watch.Elapsed,
                string.Join("\n", machine.Transitions.Select(t => $"{machine.NameOf(t.FromStatus)} → {machine.NameOf(t.ToStatus)} · {t.Permission}{(t.AllowSystem ? " · sistema" : "")}{(t.RequiresComment ? " · motivo" : "")}")))
            : DevCheckResult.Fail($"{problems.Count} diferencias.", watch.Elapsed, string.Join("\n", problems));
    }
}

/// <summary>B3.1 · Un pedido de prueba recorre el flujo completo en la BD con una categoría dev-.</summary>
public sealed class OrderFlowCheck(IOrderService orders, ISalesRepository salesRepository, ICatalogService catalog, ICatalogRepository catalogRepository, DevWriteGuard guard) : IDevCheck
{
    public string Block => "B3.1";
    public string Name => "Flujo de un pedido";
    public string Description => "Con una categoría temporal dev-: crea un pedido con un elemento en promoción y un paquete (total calculado en la BD), abre el ticket con y sin el token, rechaza transiciones inválidas y las que exigen una persona (rechazar, cancelar, enviar), recorre comprobante → pago → entregas y comprueba que la clave quedó cifrada; después lo borra todo.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Check ventas " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, null, "M", true), null, ct);
        if (category.IsFailure) return DevCheckResult.Fail("No se pudo crear la categoría de prueba.", watch.Elapsed, category.Detail ?? category.Message);
        var id = category.Value;
        try
        {
            var problems = new List<string>();
            var ids = new List<int>();
            foreach (var (name, price, delivery) in new[] { ("Clave", 100m, "Key"), ("Enlace", 80m, "Link"), ("Archivo", 60m, "File"), ("Otro", 40m, "Link") })
            {
                var item = await catalog.SaveItemAsync(new ItemInput(null, id, name, null, null, null, price, false, delivery, false, false, true, []), null, ct);
                if (item.IsFailure) return DevCheckResult.Fail($"No se pudo crear «{name}».", watch.Elapsed, item.Detail ?? item.Message);
                ids.Add(item.Value);
            }
            var promo = await catalog.SavePromotionAsync(new PromotionInput(null, id, "Diez", null, "Percent", 10m, "Items", null, null, true, [ids[0]]), null, ct);
            var bundle = await catalog.SaveBundleAsync(new BundleInput(null, id, "Tres " + suffix, null, null, 3, 150m, "Category", null, null, null, true, []), null, ct);
            if (promo.IsFailure || bundle.IsFailure) return DevCheckResult.Fail("No se pudo crear la promoción o el paquete.", watch.Elapsed, promo.Detail ?? bundle.Detail);

            // 1. Crear: Clave con −10 % (90) + paquete de 3 (150) = 240; subtotal normal 100 + 80 + 60 + 40 = 280.
            var input = new OrderCreateInput("Check ventas", "55 1234 5678", null, null,
                [OrderLineInput.Item(ids[0]), OrderLineInput.Bundle(bundle.Value, [ids[1], ids[2], ids[3]])], Channel: "Web");
            var created = await orders.CreateAsync(input, ct);
            if (created.IsFailure) return DevCheckResult.Fail("No se pudo crear el pedido.", watch.Elapsed, created.Detail ?? created.Message);
            var order = created.Value;
            if (order.Total != 240m || order.Subtotal != 280m) problems.Add($"Totales: se esperaba 240 / 280 y fue {order.Total} / {order.Subtotal}.");
            if (!OrderCodes.IsValidCode(order.Code)) problems.Add($"El código {order.Code} no tiene el formato AV-AAMM-XXXX.");
            var repeated = await orders.CreateAsync(input with { Lines = [OrderLineInput.Item(ids[0]), OrderLineInput.Item(ids[0])] }, ct);
            if (repeated.Code != BusinessErrorCode.InvalidData) problems.Add("Aceptó un elemento repetido.");

            // 2. Ticket: con el token sí, con otro no.
            var ticket = await orders.GetForCustomerAsync(order.Code.ToLowerInvariant(), order.AccessToken, ct);
            var wrong = await orders.GetForCustomerAsync(order.Code, OrderCodes.NewToken(), ct);
            if (ticket.Value is null) problems.Add("El ticket no abrió con su token.");
            if (wrong.Value is not null) problems.Add("El ticket abrió con un token ajeno.");
            if (ticket.Value is { } t && (t.Lines.Count != 2 || t.ComponentsOf(t.Lines.First(l => l.IsBundle).Id).Count != 3))
                problems.Add("Las líneas del paquete no quedaron como padre con 3 componentes.");

            // 3. Transiciones inválidas y sin permiso.
            async Task Expect(string to, BusinessErrorCode code, string? comment, string label)
            {
                var r = await orders.ChangeStatusAsync(order.Id, to, comment, null, "System", null, ct);
                if (r.Code != code) problems.Add($"{label}: se esperaba {code} y fue {r.Code}.");
            }
            await Expect(OrderStatuses.Sent, BusinessErrorCode.InvalidTransition, null, "Pendiente → Enviada");
            await Expect(OrderStatuses.Cancelled, BusinessErrorCode.Forbidden, "x", "Cancelar sin persona");

            // 4. Comprobante → rechazo (pide motivo) → comprobante → pago.
            var receipt = new ReceiptInput("check/no-existe.jpg", "comprobante.jpg", "image/jpeg", 1234, "Telegram");
            await orders.AddReceiptAsync(order.Id, receipt, null, ct);
            await Expect(OrderStatuses.Rejected, BusinessErrorCode.Forbidden, "Ilegible", "Rechazar sin persona");
            var paid = await orders.ChangeStatusAsync(order.Id, OrderStatuses.ToFulfill, null, null, "System", null, ct);
            if (paid.IsFailure) problems.Add($"No pasó a Por realizar: {paid.Detail ?? paid.Message}");

            // 5. Entregas: la clave se guarda cifrada; una clave sin cifrar la rechaza la BD.
            var detail = (await orders.GetAsync(order.Id, ct)).Value!;
            var plainKey = "CLAVE-" + suffix;
            foreach (var line in detail.Deliverables)
                await orders.SaveDeliveryAsync(line.Id, line.DeliveryType!, line.DeliveryType switch { "Key" => plainKey, "File" => "entregas/check.zip", _ => "https://example.com/" + suffix }, null, null, ct);
            var raw = await salesRepository.SaveDeliveryAsync(detail.Deliverables[0].Id, "Key", "sin-cifrar", false, null, null, ct);
            if (raw.Code != BusinessErrorCode.InvalidData) problems.Add("La BD aceptó una clave sin cifrar.");
            detail = (await orders.GetAsync(order.Id, ct)).Value!;
            var key = detail.Deliveries.FirstOrDefault(d => d.DeliveryType == "Key");
            if (!detail.AllDelivered) problems.Add("No quedaron todas las entregas.");
            if (key is null || !key.IsProtected || key.Value.Contains(plainKey, StringComparison.Ordinal) || orders.ReadDeliveryValue(key) != plainKey)
                problems.Add("La clave no quedó cifrada o no se pudo descifrar.");

            // 6. Enviada y Terminada solo por una persona con Orders.Deliver: la ruta de sistema se rechaza.
            await Expect(OrderStatuses.Sent, BusinessErrorCode.Forbidden, null, "Enviar sin persona");
            detail = (await orders.GetAsync(order.Id, ct)).Value!;
            if (detail.Order.Status != OrderStatuses.ToFulfill) problems.Add($"El pedido terminó en {detail.Order.Status} en vez de Por realizar.");
            if (detail.Receipts.Count != 1 || detail.Receipts[0].Status != "Accepted") problems.Add("El comprobante no quedó aceptado al confirmar el pago.");
            if (detail.History.Count != 3) problems.Add($"La línea de tiempo tiene {detail.History.Count} cambios en vez de 3.");
            watch.Stop();

            return problems.Count == 0
                ? DevCheckResult.Ok($"Pedido {order.Code}: total 240 (subtotal 280), ticket con token, transiciones inválidas rechazadas y clave cifrada.", watch.Elapsed)
                : DevCheckResult.Fail($"{problems.Count} reglas fallaron.", watch.Elapsed, string.Join("\n", problems));
        }
        finally
        {
            await catalogRepository.DeleteDevCategoryAsync(id, CancellationToken.None);
        }
    }
}

/// <summary>B3.1 · Data Protection guarda sus llaves en disco (6A) y cifra/descifra; la pasarela sigue desactivada (A-014).</summary>
public sealed class SalesInfrastructureCheck(IDeliveryProtector protector, IPaymentGateway gateway, IConfiguration configuration, IWebHostEnvironment environment) : IDevCheck
{
    public string Block => "B3.1";
    public string Name => "Cifrado y pasarela";
    public string Description => "Cifra y descifra un texto con el propósito de las entregas, confirma que las llaves están en almacen/llaves (sobreviven a reinicios) y que la pasarela está desactivada y responde «Próximamente».";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var problems = new List<string>();
        var sample = "prueba-" + Guid.NewGuid().ToString("N")[..6];
        var protectedText = protector.Protect(sample);
        if (protectedText.Contains(sample, StringComparison.Ordinal) || protector.Unprotect(protectedText) != sample) problems.Add("Cifrar y descifrar no devolvió el texto original.");
        if (protector.Unprotect(protectedText + "x") is not null) problems.Add("Un texto alterado se descifró.");

        var path = DataProtectionSetup.KeysPath(configuration, environment);
        var keys = Directory.Exists(path) ? Directory.GetFiles(path, "key-*.xml").Length : 0;
        if (keys == 0) problems.Add($"No hay llaves en {path}.");
        if (path.Contains(Path.DirectorySeparatorChar + "wwwroot", StringComparison.OrdinalIgnoreCase)) problems.Add("Las llaves están dentro de wwwroot.");

        if (gateway.IsEnabled) problems.Add($"La pasarela «{gateway.Name}» está activa (A-014).");
        var attempt = await gateway.CreateAsync(new PaymentRequest(0, "AV-0000-XXXX", 1m, "MXN", "/"), ct);
        if (attempt.IsSuccess) problems.Add("La pasarela aceptó crear un cobro.");
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok($"Cifrado correcto con {keys} llave(s) en {Path.GetFileName(Path.GetDirectoryName(path))}/{DataProtectionSetup.KeysFolder}; pasarela desactivada.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} problemas.", watch.Elapsed, string.Join("\n", problems));
    }
}
