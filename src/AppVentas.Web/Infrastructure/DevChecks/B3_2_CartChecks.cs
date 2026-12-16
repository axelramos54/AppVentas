using System.Diagnostics;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Sales;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B3.2 · Un invitado nuevo no tiene carrito y leerlo no crea nada (la cookie y el carrito nacen al agregar). Solo lectura.</summary>
public sealed class CartGuestReadCheck(ICartService carts) : IDevCheck
{
    public string Block => "B3.2";
    public string Name => "Carrito de un invitado nuevo";
    public string Description => "Lee el carrito y el resumen de un invitado que nunca agregó nada: vacíos, sin errores y sin crear un carrito. Solo lectura.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var owner = CartOwner.ForGuest(Guid.NewGuid());
        var cart = await carts.GetAsync(owner, ct);
        var summary = await carts.GetSummaryAsync(owner, ct);
        var nobody = await carts.GetAsync(null, ct);
        watch.Stop();

        if (cart.IsFailure || summary.IsFailure) return DevCheckResult.Fail("No se pudo leer el carrito.", watch.Elapsed, cart.Detail ?? summary.Detail);
        return cart.Value.IsEmpty && summary.Value.Count == 0 && nobody.Value.IsEmpty && !cart.Value.CanCheckout
            ? DevCheckResult.Ok("Vacío, sin errores; «Agendar pedido» desactivado.", watch.Elapsed)
            : DevCheckResult.Fail("Un invitado nuevo no tiene un carrito vacío.", watch.Elapsed, $"Líneas: {cart.Value.Count}; resumen: {summary.Value.Count}.");
    }
}

/// <summary>B3.2 · Un carrito de prueba recorre las reglas de 4A, 5A y 7A con una categoría dev- y su total coincide con el del pedido.</summary>
public sealed class CartFlowCheck(ICartService carts, IOrderService orders, ICatalogService catalog, ICatalogRepository catalogRepository, DevWriteGuard guard) : IDevCheck
{
    public string Block => "B3.2";
    public string Name => "Flujo del carrito";
    public string Description => "Con una categoría temporal dev- y un invitado de prueba: agrega y repite un elemento, rechaza «Consultar precio», un paquete absorbe al elemento suelto que incluye, ya no se puede agregar suelto, cambia la selección del paquete, compara el total con el de un pedido creado con las mismas líneas, marca lo desactivado como «Ya no disponible» y quita líneas. Después lo borra todo (el carrito vacío vence solo).";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var suffix = Guid.NewGuid().ToString("N")[..8];
        var slug = CatalogCodes.DevSlugPrefix + suffix;
        var category = await catalog.SaveCategoryAsync(new CategoryInput(null, "Check carrito " + suffix, slug, null, null, "M", true), null, ct);
        if (category.IsFailure) return DevCheckResult.Fail("No se pudo crear la categoría de prueba.", watch.Elapsed, category.Detail ?? category.Message);
        var id = category.Value;
        try
        {
            var problems = new List<string>();
            var items = new Dictionary<string, (int Id, string Slug)>();
            foreach (var (name, price) in new[] { ("Alfa", 100m), ("Beta", 80m), ("Gama", 60m), ("Delta", 40m), ("Epsilon", 70m) })
            {
                var item = await catalog.SaveItemAsync(new ItemInput(null, id, name, null, null, null, price, false, "Link", false, false, true, []), null, ct);
                if (item.IsFailure) return DevCheckResult.Fail($"No se pudo crear «{name}».", watch.Elapsed, item.Detail ?? item.Message);
                items[name] = (item.Value, name.ToLowerInvariant());
            }
            var ask = await catalog.SaveItemAsync(new ItemInput(null, id, "Consultar", null, null, null, null, true, "Link", false, false, true, []), null, ct);
            var promo = await catalog.SavePromotionAsync(new PromotionInput(null, id, "Diez", null, "Percent", 10m, "Items", null, null, true, [items["Alfa"].Id]), null, ct);
            var bundleSlug = "tres-" + suffix;
            var bundle = await catalog.SaveBundleAsync(new BundleInput(null, id, "Tres " + suffix, bundleSlug, null, 3, 150m, "Category", null, null, null, true, []), null, ct);
            if (ask.IsFailure || promo.IsFailure || bundle.IsFailure) return DevCheckResult.Fail("No se pudo preparar el catálogo de prueba.", watch.Elapsed, ask.Detail ?? promo.Detail ?? bundle.Detail);

            var owner = CartOwner.ForGuest(Guid.NewGuid());
            Task<Result<CartActionResult>> AddBundle(params string[] names) =>
                carts.AddBundleAsync(owner, id, slug, bundleSlug, names.Select(n => items[n].Slug).ToList(), null, ct);

            // 1. Elementos sueltos: agregar, repetir (sin duplicar) y «Consultar precio» (no entra, B3.1 5A).
            var first = await carts.AddItemAsync(owner, items["Alfa"].Id, ct);
            var again = await carts.AddItemAsync(owner, items["Alfa"].Id, ct);
            await carts.AddItemAsync(owner, items["Beta"].Id, ct);
            var onRequest = await carts.AddItemAsync(owner, ask.Value, ct);
            if (first.Value?.Changed != true || again.Value?.Changed != false || again.Value.Summary.Count != 1) problems.Add("Repetir un elemento no debe duplicarlo.");
            if (onRequest.Code != BusinessErrorCode.InvalidData) problems.Add("Aceptó un elemento «Consultar precio».");

            // 2. Paquete con Beta: la absorbe (4A); después Beta no entra suelta ni en otro paquete.
            var added = await AddBundle("Beta", "Gama", "Delta");
            if (added.IsFailure) return DevCheckResult.Fail("No se pudo agregar el paquete.", watch.Elapsed, added.Message);
            if (added.Value.Summary.Count != 2 || added.Value.Summary.ItemIds.Contains(items["Beta"].Id)) problems.Add("El paquete no absorbió al elemento suelto.");
            if (!added.Value.Message.Contains("Beta", StringComparison.Ordinal)) problems.Add("El aviso no menciona al elemento absorbido.");
            if ((await carts.AddItemAsync(owner, items["Beta"].Id, ct)).Code != BusinessErrorCode.Conflict) problems.Add("Agregó suelto un elemento que ya está en un paquete.");
            if ((await AddBundle("Beta", "Alfa", "Epsilon")).Code != BusinessErrorCode.Conflict) problems.Add("Agregó un elemento en dos paquetes.");

            // 3. Cambiar la selección (7A): Beta, Gama, Delta → Gama, Delta, Epsilon en la misma línea.
            var cart = (await carts.GetAsync(owner, ct)).Value;
            var bundleLine = cart.Lines.First(l => l.Line.IsBundle).Line.CartItemId;
            var changed = await carts.AddBundleAsync(owner, id, slug, bundleSlug, ["gama", "delta", "epsilon"], bundleLine, ct);
            cart = (await carts.GetAsync(owner, ct)).Value;
            var components = cart.Lines.FirstOrDefault(l => l.Line.CartItemId == bundleLine)?.Components.Select(c => c.Name).Order().ToList() ?? [];
            if (changed.IsFailure || cart.Count != 2 || !components.SequenceEqual(["Delta", "Epsilon", "Gama"])) problems.Add("No se cambió la selección del paquete.");

            // 4. Totales: Alfa 90 (−10 %) + paquete 150 = 240; subtotal 100 + 60 + 40 + 70 = 270; el pedido da lo mismo.
            if (cart.Total != 240m || cart.Subtotal != 270m || !cart.CanCheckout) problems.Add($"Totales: se esperaba 240 / 270 y fue {cart.Total} / {cart.Subtotal}.");
            var lines = cart.Lines.Select(l => l.Line.IsBundle
                ? OrderLineInput.Bundle(l.Line.BundleId!.Value, l.Components.Select(c => c.ItemId).ToList())
                : OrderLineInput.Item(l.Line.ItemId!.Value)).ToList();
            var order = await orders.CreateAsync(new OrderCreateInput("Check carrito", "55 1234 5678", null, null, lines), ct);
            if (order.IsFailure) problems.Add($"Un pedido con las líneas del carrito falló: {order.Message}");
            else if (order.Value.Total != cart.Total || order.Value.Subtotal != cart.Subtotal)
                problems.Add($"El pedido da {order.Value.Total} / {order.Value.Subtotal} y el carrito {cart.Total} / {cart.Subtotal}.");

            // 5. Ya no disponible (5A): se desactiva Delta → el paquete queda marcado, no cuenta y bloquea agendar.
            await catalog.SetActiveAsync(CatalogOrderable.Item, id, items["Delta"].Id, false, null, ct);
            cart = (await carts.GetAsync(owner, ct)).Value;
            if (cart.Lines.First(l => l.Line.IsBundle).Line.IsAvailable || cart.Total != 90m || cart.CanCheckout || !cart.HasUnavailable)
                problems.Add("Un paquete con un elemento desactivado no quedó como «Ya no disponible».");

            // 6. Quitar: el paquete y luego un id ajeno.
            var removed = await carts.RemoveAsync(owner, bundleLine, ct);
            var foreign = await carts.RemoveAsync(CartOwner.ForGuest(Guid.NewGuid()), bundleLine, ct);
            if (removed.IsFailure || removed.Value.Summary.Count != 1) problems.Add("No se quitó el paquete.");
            if (foreign.Code != BusinessErrorCode.NotFound) problems.Add("Se pudo quitar una línea de otro carrito.");
            watch.Stop();

            return problems.Count == 0
                ? DevCheckResult.Ok("Reglas del carrito correctas; total igual al del pedido (240).", watch.Elapsed)
                : DevCheckResult.Fail($"{problems.Count} problemas.", watch.Elapsed, string.Join("\n", problems));
        }
        finally
        {
            await catalogRepository.DeleteDevCategoryAsync(id, CancellationToken.None);
        }
    }
}
