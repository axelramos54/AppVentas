using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Infrastructure.Sales;

// F3/B3.2 · Carrito: dueño (invitado por cookie o usuario), contenido con totales y servicio.

/// <summary>Dueño del carrito: un usuario o un invitado (Guid de la cookie <see cref="CartIdentity.CookieName"/>).</summary>
public sealed record CartOwner(Guid? AnonymousId, int? UserId)
{
    public static CartOwner ForUser(int userId) => new(null, userId);
    public static CartOwner ForGuest(Guid anonymousId) => new(anonymousId, null);
}

/// <summary>Lo que devuelve sales.usp_Cart_Get.</summary>
public sealed record CartContents(IReadOnlyList<CartLineDto> Lines, IReadOnlyList<CartComponentDto> Components);

/// <summary>Resultado de agregar un paquete: su línea y los sueltos que absorbió (4A).</summary>
public sealed record CartBundleAdded(int CartItemId, IReadOnlyList<string> Absorbed);

/// <summary>Para el indicador y el botón del detalle: líneas, elementos sueltos y elementos dentro de paquetes.</summary>
public sealed record CartSummary(int Count, IReadOnlyList<int> ItemIds, IReadOnlyList<int> BundledItemIds)
{
    public static readonly CartSummary Empty = new(0, [], []);

    public static CartSummary From(IReadOnlyList<CartSummaryLineDto> lines, IReadOnlyList<CartSummaryComponentDto> components) =>
        new(lines.Count,
            lines.Where(l => l.ItemId is not null).Select(l => l.ItemId!.Value).Order().ToList(),
            components.Select(c => c.ItemId).Distinct().Order().ToList());

    /// <summary>Texto accesible del indicador: «Carrito, 3 servicios».</summary>
    public string Label => Count switch { 0 => "Carrito vacío", 1 => "Carrito, 1 servicio", _ => $"Carrito, {Count} servicios" };
}

/// <summary>Una línea lista para mostrar: precio como en las tarjetas y, si es paquete, sus elementos.</summary>
public sealed record CartLineView(CartLineDto Line, IReadOnlyList<CartComponentDto> Components)
{
    public ItemPricing Pricing => Line.IsBundle || !Line.IsAvailable
        ? new ItemPricing(Line.UnitPrice, null, null, false)
        : ItemPricing.From(Line.NormalPrice, false, Line.UnitPrice);

    /// <summary>Ahorro de un paquete sobre los precios normales de sus elementos.</summary>
    public decimal? BundleSavings => Line.IsBundle && Line.NormalPrice is { } normal && Line.UnitPrice is { } price && normal > price ? normal - price : null;

    public string Url => Line.IsBundle
        ? $"{ItemCard.CategoryUrl(Line.CategorySlug)}?{CatalogState.BundleParam}={Uri.EscapeDataString(Line.Slug)}"
        : $"{ItemCard.CategoryUrl(Line.CategorySlug)}/{Line.Slug}";
}

/// <summary>El carrito con sus totales. Solo cuenta lo disponible (5A); con algo no disponible no se puede agendar.</summary>
public sealed record CartView(IReadOnlyList<CartLineView> Lines)
{
    public static readonly CartView Empty = new([]);

    public static CartView From(CartContents contents) =>
        new(contents.Lines.Select(l => new CartLineView(l, contents.Components.Where(c => c.CartItemId == l.CartItemId).ToList())).ToList());

    private IEnumerable<CartLineDto> Available => Lines.Select(l => l.Line).Where(l => l.IsAvailable);

    public int Count => Lines.Count;
    public bool IsEmpty => Lines.Count == 0;
    public int AvailableCount => Available.Count();
    public bool HasUnavailable => Lines.Any(l => !l.Line.IsAvailable);

    /// <summary>Suma de precios normales (como sales.Orders.Subtotal).</summary>
    public decimal Subtotal => Available.Sum(l => l.NormalPrice ?? 0);

    /// <summary>Lo que se paga (como sales.Orders.Total).</summary>
    public decimal Total => Available.Sum(l => l.UnitPrice ?? 0);

    public decimal Discount => Subtotal - Total;
    public bool CanCheckout => AvailableCount > 0 && !HasUnavailable && Total > 0;
}

/// <summary>Resultado de una acción del carrito, con el resumen nuevo y el aviso para el toast.</summary>
public sealed record CartActionResult(CartSummary Summary, string Message, bool Changed = true);

public interface ICartService
{
    Task<Result<CartView>> GetAsync(CartOwner? owner, CancellationToken ct);
    Task<Result<CartSummary>> GetSummaryAsync(CartOwner? owner, CancellationToken ct);
    Task<Result<CartActionResult>> AddItemAsync(CartOwner owner, int itemId, CancellationToken ct);
    Task<Result<CartActionResult>> AddBundleAsync(CartOwner owner, int categoryId, string categorySlug, string bundleSlug,
        IReadOnlyList<string> itemSlugs, int? replaceCartItemId, CancellationToken ct);
    Task<Result<CartActionResult>> RemoveAsync(CartOwner owner, int cartItemId, CancellationToken ct);

    /// <summary>Al iniciar sesión (6A): suma el carrito de invitado al de la cuenta. Nunca impide el inicio de sesión.</summary>
    Task MergeAsync(Guid anonymousId, int userId, CancellationToken ct);
}

public sealed class CartService(ICartRepository repository, IAnalyticsTracker analytics, IEventLogger events, IErrorLogger errors) : ICartService
{
    public const int MaxLines = 50;

    public async Task<Result<CartView>> GetAsync(CartOwner? owner, CancellationToken ct)
    {
        if (owner is null) return Result.Success(CartView.Empty);
        var contents = await repository.GetAsync(owner, ct);
        return contents.IsSuccess ? Result.Success(CartView.From(contents.Value)) : Fail<CartView>(contents);
    }

    public async Task<Result<CartSummary>> GetSummaryAsync(CartOwner? owner, CancellationToken ct) =>
        owner is null ? Result.Success(CartSummary.Empty) : await repository.GetSummaryAsync(owner, ct);

    public async Task<Result<CartActionResult>> AddItemAsync(CartOwner owner, int itemId, CancellationToken ct)
    {
        if (itemId <= 0) return Result<CartActionResult>.Failure(BusinessErrorCode.InvalidData, "Servicio no válido.");
        var added = await repository.AddItemAsync(owner, itemId, ct);
        if (added.IsFailure) return Fail<CartActionResult>(added);

        if (added.Value?.Added == true)
        {
            await analytics.TrackAsync(AnalyticsEventTypes.AddToCart, new { item = itemId }, userId: owner.UserId, ct: ct);
        }

        return await WithSummaryAsync(owner, added.Value?.Added == true ? "Agregado al carrito" : "Ya estaba en tu carrito", added.Value?.Added == true, ct);
    }

    public async Task<Result<CartActionResult>> AddBundleAsync(CartOwner owner, int categoryId, string categorySlug, string bundleSlug,
        IReadOnlyList<string> itemSlugs, int? replaceCartItemId, CancellationToken ct)
    {
        if (!Slug.IsValid(bundleSlug) || itemSlugs.Count is 0 or > 100 || itemSlugs.Any(s => !Slug.IsValid(s)))
            return Result<CartActionResult>.Failure(BusinessErrorCode.InvalidData, "Selección no válida.");

        var added = await repository.AddBundleAsync(owner, categoryId, bundleSlug, itemSlugs, replaceCartItemId, ct);
        if (added.IsFailure) return Fail<CartActionResult>(added);

        if (replaceCartItemId is null)
        {
            await analytics.TrackAsync(AnalyticsEventTypes.AddToCart,
                new { category = categorySlug, bundle = bundleSlug, items = itemSlugs.Count }, userId: owner.UserId, ct: ct);
            // B2.6: el paquete completo (antes lo registraba la cotización).
            await analytics.TrackAsync(AnalyticsEventTypes.BundleComplete,
                new { category = categorySlug, bundle = bundleSlug, items = itemSlugs.Count }, userId: owner.UserId, ct: ct);
        }

        var message = replaceCartItemId is null ? "Paquete agregado al carrito" : "Paquete actualizado";
        if (added.Value.Absorbed.Count > 0)
        {
            message += added.Value.Absorbed.Count == 1
                ? $". «{added.Value.Absorbed[0]}» ya va en el paquete: lo quitamos de sueltos"
                : $". {added.Value.Absorbed.Count} servicios ya van en el paquete: los quitamos de sueltos";
        }

        return await WithSummaryAsync(owner, message, true, ct);
    }

    public async Task<Result<CartActionResult>> RemoveAsync(CartOwner owner, int cartItemId, CancellationToken ct)
    {
        var removed = await repository.RemoveLineAsync(owner, cartItemId, ct);
        return removed.IsFailure ? Fail<CartActionResult>(removed) : await WithSummaryAsync(owner, "Quitado del carrito", true, ct);
    }

    public async Task MergeAsync(Guid anonymousId, int userId, CancellationToken ct)
    {
        try
        {
            var merged = await repository.MergeAsync(anonymousId, userId, ct);
            if (merged.IsFailure)
            {
                await events.LogAsync(SalesEvents.CartMergeFailed, "User", userId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    $"No se combinó el carrito: {merged.Detail ?? merged.Message}", userId: userId, ct: ct);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // El inicio de sesión sigue: el carrito de invitado queda como estaba.
            await errors.LogExceptionAsync(ex, "Sales.CartMerge", "B3.2", ErrorLevel.Warning, ct);
        }
    }

    private async Task<Result<CartActionResult>> WithSummaryAsync(CartOwner owner, string message, bool changed, CancellationToken ct)
    {
        var summary = await repository.GetSummaryAsync(owner, ct);
        return Result.Success(new CartActionResult(summary.IsSuccess ? summary.Value : CartSummary.Empty, message, changed));
    }

    /// <summary>El SP explica el motivo en Detail (p. ej., «Este paquete lleva exactamente 5 elementos.»).</summary>
    private static Result<T> Fail<T>(Result failure) => Result<T>.Failure(failure.Code, failure.Detail ?? failure.Message);
}

/// <summary>
/// Identidad del carrito en la petición (decisión 1A): el usuario con sesión o la cookie funcional av_cart
/// (Guid aleatorio, HttpOnly, SameSite=Lax, 30 días que se renuevan al modificar el carrito; no rastrea).
/// </summary>
public sealed class CartIdentity(IWebHostEnvironment environment)
{
    public const string CookieName = "av_cart";
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(30);

    /// <summary>Dueño actual sin crear nada: null si es un invitado sin cookie (no hay carrito que consultar).</summary>
    public CartOwner? Current(HttpContext context) =>
        AuthClaims.UserIdOf(context.User) is { } userId ? CartOwner.ForUser(userId)
        : GuestId(context) is { } guest ? CartOwner.ForGuest(guest)
        : null;

    /// <summary>Dueño para escribir: si el invitado no tiene cookie, la crea; si la tiene, renueva su vencimiento.</summary>
    public CartOwner ForWrite(HttpContext context)
    {
        if (AuthClaims.UserIdOf(context.User) is { } userId) return CartOwner.ForUser(userId);
        var guest = GuestId(context) ?? Guid.NewGuid();
        context.Response.Cookies.Append(CookieName, guest.ToString("N"), new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Secure = context.Request.IsHttps || !environment.IsDevelopment(),
            MaxAge = Lifetime,
            Path = "/",
        });
        return CartOwner.ForGuest(guest);
    }

    /// <summary>Guid de la cookie del invitado (solo el formato «N», 32 hexadecimales).</summary>
    public static Guid? GuestId(HttpContext context) =>
        context.Request.Cookies.TryGetValue(CookieName, out var value) && Guid.TryParseExact(value, "N", out var id) && id != Guid.Empty ? id : null;

    public static void Forget(HttpContext context) => context.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" });
}
