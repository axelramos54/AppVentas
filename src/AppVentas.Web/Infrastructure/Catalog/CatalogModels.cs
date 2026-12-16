using System.Globalization;
using System.Text;
using System.Text.Json;

namespace AppVentas.Web.Infrastructure.Catalog;

/// <summary>Códigos fijos del catálogo (coinciden con los CHECK y datos iniciales de la BD). F2/B2.1.</summary>
public static class CatalogCodes
{
    /// <summary>Los 9 tipos de acción (catalog.ActionTypes.Code).</summary>
    public static class ActionTypes
    {
        public const string Creator = "Creator";
        public const string Genre = "Genre";
        public const string Collections = "Collections";
        public const string New = "New";
        public const string Format = "Format";
        public const string Popular = "Popular";
        public const string Promotions = "Promotions";
        public const string Bundle = "Bundle";
        public const string Recommend = "Recommend";

        public static readonly IReadOnlyList<string> All =
            [Creator, Genre, Collections, New, Format, Popular, Promotions, Bundle, Recommend];

        /// <summary>Tipos que filtran por un atributo y exigen {"attribute": clave filtrable}.</summary>
        public static readonly IReadOnlySet<string> AttributeFilters = new HashSet<string>(StringComparer.Ordinal) { Creator, Genre, Format };
    }

    public static readonly IReadOnlyList<string> DeliveryTypes = ["File", "Key", "Link"];
    public static readonly IReadOnlyList<string> DiscountTypes = ["Percent", "FixedPrice"];
    public static readonly IReadOnlyList<string> OfferScopes = ["Category", "Items"];
    public static readonly IReadOnlyList<string> GridSizes = ["S", "M", "L"];
    public static readonly IReadOnlyList<string> DataTypes = ["Text", "Number", "Year"];

    /// <summary>Prefijo de slug de las categorías creadas por checks y pruebas (equivale a __dev__).</summary>
    public const string DevSlugPrefix = "dev-";
}

/// <summary>Orden del listado (usp_Items_GetPaged @Sort).</summary>
public enum ItemSort
{
    Name,
    Newest,
    Popular,
}

/// <summary>Filtro por atributo: OR entre <see cref="Values"/>; AND entre filtros de claves distintas.</summary>
public sealed record AttributeFilter(string Key, IReadOnlyList<string> Values);

/// <summary>Consulta del grid de una categoría. Página desde 1; tamaño 1–100 (24 por defecto, B2.4).</summary>
public sealed record ItemQuery
{
    public const int DefaultPageSize = 24;
    public const int MaxPageSize = 100;
    public const int MaxSearchLength = 100;

    public int CategoryId { get; init; }
    public string? Search { get; init; }
    public IReadOnlyList<AttributeFilter> Filters { get; init; } = [];
    public bool OnlyCollections { get; init; }
    public bool OnlyFeatured { get; init; }

    /// <summary>Solo elementos con una promoción vigente (botón Promociones, B2.6).</summary>
    public bool OnlyPromotions { get; init; }

    /// <summary>Solo los elegibles de este paquete vigente (modo armado, B2.6).</summary>
    public string? BundleSlug { get; init; }
    public ItemSort Sort { get; init; } = ItemSort.Name;

    /// <summary>Con <see cref="ItemSort.Newest"/>: atributo numérico (año o versión); si no, fecha de alta.</summary>
    public string? SortAttributeKey { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = DefaultPageSize;
}

/// <summary>Una página del grid.</summary>
public sealed record ItemPage(IReadOnlyList<Models.Dtos.ItemSummaryDto> Items, int Page, int PageSize, int TotalCount)
{
    public bool HasMore => Page * PageSize < TotalCount;
}

/// <summary>Detalle de un elemento con sus atributos agrupados por clave.</summary>
public sealed record ItemDetail(Models.Dtos.ItemDetailDto Item, IReadOnlyList<ItemAttributeGroup> Attributes);

public sealed record ItemAttributeGroup(string Key, string Label, string DataType, IReadOnlyList<string> Values);

/// <summary>
/// Datos para crear o actualizar una categoría (B2.7). Slug vacío → se genera del nombre.
/// SortOrder null: al final al crear, sin cambio al actualizar. RowVersion: la leída al abrir el formulario (null = sin control).
/// </summary>
public sealed record CategoryInput(int? Id, string Name, string? Slug, string? Description, int? SortOrder, string GridSize, bool IsActive,
    byte[]? RowVersion = null);

/// <summary>Lo que se puede subir, bajar y activar desde la administración (B2.7).</summary>
public enum CatalogOrderable
{
    Category,
    Attribute,
    Action,
    Item,
    Promotion,
    Bundle,
}

/// <summary>Datos para crear o actualizar un atributo de categoría.</summary>
public sealed record CategoryAttributeInput(int? Id, int CategoryId, string Key, string Label, string DataType,
    bool IsFilterable, bool IsMultiValue, int? SortOrder, bool IsActive, byte[]? RowVersion = null);

/// <summary>Datos para crear o actualizar un botón de categoría. Config: JSON según el tipo.</summary>
public sealed record CategoryActionInput(int? Id, int CategoryId, string ActionTypeCode, string? Label, string? Icon,
    bool IsEnabled, int? SortOrder, string? Config, byte[]? RowVersion = null);

/// <summary>Datos para crear o actualizar un elemento. Price null solo con IsPriceOnRequest (decisión 7).</summary>
public sealed record ItemInput(int? Id, int CategoryId, string Name, string? Slug, string? ShortDescription, string? Description,
    decimal? Price, bool IsPriceOnRequest, string DeliveryType, bool IsCollection, bool IsFeatured, bool IsActive,
    IReadOnlyList<AttributeFilter> AttributeValues, byte[]? RowVersion = null);

/// <summary>Datos para crear o actualizar una promoción (B2.7). DiscountType: Percent | FixedPrice; Scope: Category | Items. Fechas en UTC.</summary>
public sealed record PromotionInput(int? Id, int CategoryId, string Name, string? Description, string DiscountType, decimal DiscountValue,
    string Scope, DateTime? StartsAt, DateTime? EndsAt, bool IsActive, IReadOnlyList<int> ItemIds, string? ThemeKey = null, byte[]? RowVersion = null);

/// <summary>Datos para crear o actualizar un paquete (B2.7): «Elige ItemCount por Price». Slug vacío → se genera del nombre.</summary>
public sealed record BundleInput(int? Id, int CategoryId, string Name, string? Slug, string? Description, int ItemCount, decimal Price,
    string Scope, DateTime? StartsAt, DateTime? EndsAt, int? SortOrder, bool IsActive, IReadOnlyList<int> ItemIds, byte[]? RowVersion = null);

/// <summary>Promociones y paquetes vigentes de una categoría (B2.6).</summary>
public sealed record CategoryOffers(IReadOnlyList<Models.Dtos.PromotionDto> Promotions, IReadOnlyList<Models.Dtos.BundleDto> Bundles)
{
    public static CategoryOffers None { get; } = new([], []);
}

/// <summary>Genera slugs: minúsculas, sin acentos, guiones; solo a-z, 0-9 y "-".</summary>
public static class Slug
{
    public const int MaxLength = 200;

    public static string From(string? text, int maxLength = MaxLength)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var normalized = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        var lastDash = true;
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                builder.Append(ch);
                lastDash = false;
            }
            else if (ch == 'ñ')
            {
                builder.Append('n');
                lastDash = false;
            }
            else if (!lastDash)
            {
                builder.Append('-');
                lastDash = true;
            }
        }

        var slug = builder.ToString().Trim('-');
        return slug.Length <= maxLength ? slug : slug[..maxLength].TrimEnd('-');
    }

    public static bool IsValid(string? slug) =>
        !string.IsNullOrEmpty(slug) && slug.Length <= MaxLength && slug.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-')
        && !slug.StartsWith('-') && !slug.EndsWith('-');
}

/// <summary>
/// Configuración de un botón (CategoryActions.Config). Validación por tipo:
/// Creator/Genre/Format → {"attribute": clave filtrable de la categoría};
/// New → {"attribute": clave Year/Number} opcional (sin ella, fecha de alta);
/// Recommend → {"count": 1–12} opcional; los demás, sin configuración.
/// </summary>
public sealed record ActionConfig(string? Attribute, int? Count)
{
    public const int MaxRecommendCount = 12;

    public static ActionConfig Empty { get; } = new(null, null);

    public static bool TryParse(string? json, out ActionConfig config)
    {
        config = Empty;
        if (string.IsNullOrWhiteSpace(json)) return true;
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object) return false;
            string? attribute = null;
            int? count = null;
            foreach (var property in doc.RootElement.EnumerateObject())
            {
                switch (property.Name)
                {
                    case "attribute" when property.Value.ValueKind == JsonValueKind.String:
                        attribute = property.Value.GetString();
                        break;
                    case "count" when property.Value.TryGetInt32(out var n):
                        count = n;
                        break;
                    default:
                        return false; // propiedad desconocida o de tipo incorrecto
                }
            }

            config = new ActionConfig(attribute, count);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>Lista de problemas (vacía si es válida) para el tipo dado y los atributos de la categoría.</summary>
    public static IReadOnlyList<string> Validate(string actionTypeCode, string? json, IEnumerable<Models.Dtos.CategoryAttributeDto> attributes)
    {
        if (!TryParse(json, out var config))
        {
            return ["La configuración no es válida (solo se admiten \"attribute\" y \"count\")."];
        }

        var byKey = attributes.Where(a => a.IsActive).ToDictionary(a => a.Key, StringComparer.Ordinal);
        var problems = new List<string>();
        switch (actionTypeCode)
        {
            case var t when CatalogCodes.ActionTypes.AttributeFilters.Contains(t):
                if (config.Attribute is null || !byKey.TryGetValue(config.Attribute, out var a))
                    problems.Add("Elige un atributo de la categoría.");
                else if (!a.IsFilterable)
                    problems.Add($"El atributo «{a.Label}» no está marcado como filtrable.");
                if (config.Count is not null) problems.Add("Este botón no usa \"count\".");
                break;
            case CatalogCodes.ActionTypes.New:
                if (config.Attribute is not null && (!byKey.TryGetValue(config.Attribute, out var y) || y.DataType is not ("Year" or "Number")))
                    problems.Add("«Novedades» solo puede ordenar por un atributo de año o número.");
                if (config.Count is not null) problems.Add("Este botón no usa \"count\".");
                break;
            case CatalogCodes.ActionTypes.Recommend:
                if (config.Attribute is not null) problems.Add("Este botón no usa \"attribute\".");
                if (config.Count is { } c && (c < 1 || c > MaxRecommendCount))
                    problems.Add($"La cantidad debe estar entre 1 y {MaxRecommendCount}.");
                break;
            default:
                if (config != Empty) problems.Add("Este botón no lleva configuración.");
                break;
        }

        return problems;
    }
}

/// <summary>Lista de elementos del admin (B2.7, 6A). Status: All | Active | Inactive; Filter: NoImage | OnRequest | Featured | Collection | Promotion.</summary>
public sealed record AdminItemQuery(int CategoryId, string? Search = null, string Status = "All", string? Filter = null, int Page = 1, int PageSize = AdminItemQuery.DefaultPageSize)
{
    public const int DefaultPageSize = 25;
    public static readonly IReadOnlyList<string> Statuses = ["All", "Active", "Inactive"];
    public static readonly IReadOnlyList<string> Filters = ["NoImage", "OnRequest", "Featured", "Collection", "Promotion"];
}

public sealed record AdminItemPage(IReadOnlyList<Models.Dtos.AdminItemDto> Items, int TotalCount, int Page, int PageSize)
{
    public int PageCount => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
}

/// <summary>Elemento con sus valores de atributo, para el formulario del admin (B2.7).</summary>
public sealed record AdminItemView(Models.Dtos.ItemDetailDto Item, IReadOnlyList<Models.Dtos.ItemAttributeValueDto> Values);

/// <summary>Estado de una promoción o paquete en el admin (10A).</summary>
public enum OfferStatus
{
    Current,
    Scheduled,
    Expired,
    Inactive,
}

public static class OfferStatuses
{
    /// <summary>Inactiva si está apagada; si no, programada (aún no empieza), vencida (ya terminó) o vigente. Fechas en UTC.</summary>
    public static OfferStatus Of(bool isActive, DateTime? startsAt, DateTime? endsAt, DateTime nowUtc) =>
        !isActive ? OfferStatus.Inactive
        : startsAt is { } s && s > nowUtc ? OfferStatus.Scheduled
        : endsAt is { } e && e <= nowUtc ? OfferStatus.Expired
        : OfferStatus.Current;

    /// <summary>Etiqueta en español; <paramref name="feminine"/> false para paquetes («Programado», «Vencido», «Inactivo»).</summary>
    public static string Label(OfferStatus status, bool feminine = true) => status switch
    {
        OfferStatus.Current => "Vigente",
        OfferStatus.Scheduled => feminine ? "Programada" : "Programado",
        OfferStatus.Expired => feminine ? "Vencida" : "Vencido",
        _ => feminine ? "Inactiva" : "Inactivo",
    };

    public static string CssClass(OfferStatus status) => status switch
    {
        OfferStatus.Current => "is-on",
        OfferStatus.Scheduled => "is-scheduled",
        OfferStatus.Expired => "is-expired",
        _ => "is-off",
    };
}
