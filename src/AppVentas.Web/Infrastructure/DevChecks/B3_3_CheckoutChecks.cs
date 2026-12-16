using System.Diagnostics;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Infrastructure.Settings;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B3.3 · Datos para transferir, envío del comprobante y aviso de privacidad capturados (6A, 5A, 7A). Solo lectura.</summary>
public sealed class CheckoutSettingsCheck(ISiteSettingsService settings) : IDevCheck
{
    public string Block => "B3.3";
    public string Name => "Datos para el cliente";
    public string Description => "Revisa que estén capturados el banco, el titular y la CLABE (18 dígitos), cómo enviar el comprobante y el aviso de privacidad. Vacíos, el ticket muestra textos de respaldo: es un aviso, no un error. Solo lectura.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var snapshot = await settings.GetAsync(ct);
        watch.Stop();

        var pay = PaymentInfo.From(snapshot);
        var missing = new List<string>();
        if (pay.Bank is null) missing.Add("banco (Payment.TransferBank)");
        if (pay.Beneficiary is null) missing.Add("titular (Payment.TransferBeneficiary)");
        if (pay.Clabe is null) missing.Add("CLABE (Payment.TransferClabe)");
        if (pay.ReceiptInstructions is null) missing.Add("envío del comprobante (Payment.ReceiptInstructions)");
        if (snapshot.OptionalText(SiteSettingKeys.PrivacyNotice) is null) missing.Add("aviso de privacidad (Legal.PrivacyNotice)");

        if (pay.Clabe is { } clabe && clabe.Count(char.IsDigit) != 18)
            return DevCheckResult.Fail("La CLABE no tiene 18 dígitos.", watch.Elapsed);
        return missing.Count == 0
            ? DevCheckResult.Ok("Todo capturado.", watch.Elapsed)
            : DevCheckResult.Warning($"Faltan {missing.Count}: se muestran textos de respaldo.", watch.Elapsed, "Captúralos en el servidor (SQL; panel en B5.3): " + string.Join(", ", missing) + ".");
    }
}

/// <summary>B3.3 · Del carrito al ticket con una categoría dev-: total cambiado, pedido, doble envío, carrito vaciado y acceso por token.</summary>
public sealed class CheckoutFlowCheck(
    ICartService carts,
    ICheckoutService checkout,
    IOrderService orders,
    ICatalogService catalog,
    ICatalogRepository catalogRepository,
    DevWriteGuard guard) : IDevCheck
{
    public string Block => "B3.3";
    public string Name => "Del carrito al ticket";
    public string Description => "Con una categoría temporal dev- y un invitado de prueba: agendar con un total viejo pide confirmar (3A); con el correcto crea el pedido y vacía el carrito (2A); reenviar el mismo formulario devuelve el mismo pedido; el ticket se abre solo con su token (incorrecto o mal formado = nada) y aparece en los pedidos recientes. Después lo borra todo.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Check agendar " + suffix, CatalogCodes.DevSlugPrefix + suffix, null, null, "M", true), null, ct);
        if (category.IsFailure) return DevCheckResult.Fail("No se pudo crear la categoría de prueba.", watch.Elapsed, category.Detail ?? category.Message);
        var id = category.Value;
        try
        {
            var problems = new List<string>();
            var alfa = await catalog.SaveItemAsync(new ItemInput(null, id, "Alfa", null, null, null, 120m, false, "Link", false, false, true, []), null, ct);
            var beta = await catalog.SaveItemAsync(new ItemInput(null, id, "Beta", null, null, null, 80m, false, "Key", false, false, true, []), null, ct);
            if (alfa.IsFailure || beta.IsFailure) return DevCheckResult.Fail("No se pudo preparar el catálogo de prueba.", watch.Elapsed, alfa.Detail ?? beta.Detail);

            var owner = CartOwner.ForGuest(Guid.NewGuid());
            await carts.AddItemAsync(owner, alfa.Value, ct);
            await carts.AddItemAsync(owner, beta.Value, ct);

            // 1. Total viejo (3A): no crea el pedido y devuelve el total vigente.
            var form = new CheckoutForm("Check agendar", "55 1234 5678", null, "Prueba", 150m, Guid.NewGuid());
            var stale = await checkout.PlaceAsync(owner, form, null, null, ct);
            if (stale.IsFailure || !stale.Value.PriceChanged || stale.Value.NewTotal != 200m) problems.Add("Con un total viejo no pidió confirmar el total nuevo (200).");

            // 2. Total correcto: pedido creado y carrito vacío (2A).
            form = form with { ExpectedTotal = 200m };
            var placed = await checkout.PlaceAsync(owner, form, null, null, ct);
            if (placed.IsFailure || placed.Value.Order is not { } order)
                return DevCheckResult.Fail("No se creó el pedido.", watch.Elapsed, placed.Message);
            if (order.Total != 200m) problems.Add($"Total del pedido: {order.Total}, se esperaba 200.");
            if (!(await carts.GetAsync(owner, ct)).Value.IsEmpty) problems.Add("El carrito no quedó vacío.");

            // 3. Doble envío: el mismo formulario devuelve el mismo pedido.
            var again = await checkout.PlaceAsync(owner, form, null, null, ct);
            if (again.IsFailure || again.Value.Order?.Code != order.Code) problems.Add("Reenviar el formulario creó otro pedido o falló.");

            // 4. Acceso al ticket: token correcto, incorrecto, mal formado y código en minúsculas.
            var ok = await orders.GetForCustomerAsync(order.Code, order.AccessToken, ct);
            var wrong = await orders.GetForCustomerAsync(order.Code, OrderCodes.NewToken(), ct);
            var malformed = await orders.GetForCustomerAsync(order.Code, "x", ct);
            var lower = await orders.GetForCustomerAsync(order.Code.ToLowerInvariant(), order.AccessToken, ct);
            if (ok.Value?.Order.Code != order.Code || ok.Value.Lines.Count != 2) problems.Add("El ticket no se abrió con su token.");
            if (wrong.Value is not null || malformed.Value is not null) problems.Add("El ticket se abrió sin el token correcto.");
            if (lower.Value is null) problems.Add("El código en minúsculas no abrió el ticket.");

            // 5. Pedidos recientes (4A): solo con el token correcto.
            var recent = await orders.GetRecentAsync([new RecentTicket(order.Code, order.AccessToken), new RecentTicket(order.Code[..^1] + "Z", order.AccessToken)], ct);
            var forged = await orders.GetRecentAsync([new RecentTicket(order.Code, OrderCodes.NewToken())], ct);
            if (recent.IsFailure || recent.Value.Count != 1 || recent.Value[0].Code != order.Code) problems.Add("Los pedidos recientes no devolvieron el pedido.");
            if (forged.IsFailure || forged.Value.Count != 0) problems.Add("Los pedidos recientes aceptaron un token incorrecto.");

            // 6. Carrito vacío o inexistente: no se agenda.
            var empty = await checkout.PlaceAsync(owner, form with { RequestId = Guid.NewGuid() }, null, null, ct);
            var none = await checkout.PlaceAsync(null, form with { RequestId = Guid.NewGuid() }, null, null, ct);
            if (empty.Code != BusinessErrorCode.InvalidData || none.Code != BusinessErrorCode.InvalidData) problems.Add("Se pudo agendar con el carrito vacío.");
            watch.Stop();

            return problems.Count == 0
                ? DevCheckResult.Ok($"Pedido de prueba {order.Code} por $200: flujo correcto.", watch.Elapsed)
                : DevCheckResult.Fail($"{problems.Count} problemas.", watch.Elapsed, string.Join("\n", problems));
        }
        finally
        {
            await catalogRepository.DeleteDevCategoryAsync(id, CancellationToken.None);
        }
    }
}
