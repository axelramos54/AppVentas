using System.Globalization;
using System.Text;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.Http;

namespace AppVentas.Web.Infrastructure.Catalog;

/// <summary>
/// Estado de la página de categoría en la dirección (F2/B2.4, decisión 2A):
/// <c>?q=…&amp;{atributo}=v1&amp;{atributo}=v2&amp;colecciones=1&amp;orden=nuevos|populares&amp;promociones=1&amp;paquete={slug}</c>.|populares</c>.
/// Solo se aceptan los parámetros de los botones activos de la categoría; lo demás se ignora.
/// </summary>
public sealed record CatalogState(
    string? Search,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Filters,
    bool OnlyCollections,
    ItemSort Sort)
{
    public const string SearchParam = "q";
    public const string SortParam = "orden";
    public const string CollectionsParam = "colecciones";
    public const string PageParam = "pagina";
    public const string PagesParam = "paginas";
    public const string SortNewest = "nuevos";
    public const string SortPopular = "populares";
    public const string PromotionsParam = "promociones";
    public const string BundleParam = "paquete";

    /// <summary>Nombres que no pueden usarse como clave de atributo en la dirección.</summary>
    public static readonly IReadOnlySet<string> Reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { SearchParam, SortParam, CollectionsParam, PageParam, PagesParam, PromotionsParam, BundleParam };

    public const int MaxValuesPerKey = 20;
    public const int MaxValueLength = 200;

    public static CatalogState Empty { get; } = new(null, new Dictionary<string, IReadOnlyList<string>>(), false, ItemSort.Name);

    /// <summary>Solo elementos con promoción vigente (tarjeta «Promociones», B2.6 4A).</summary>
    public bool OnlyPromotions { get; init; }

    /// <summary>Paquete en armado (modo armado, B2.6 6A): el grid muestra solo sus elementos elegibles.</summary>
    public string? Bundle { get; init; }

    public bool HasFilters => Filters.Count > 0 || OnlyCollections || OnlyPromotions;
    public bool IsDefault => Search is null && !HasFilters && Sort == ItemSort.Name && Bundle is null;

    public IReadOnlyList<string> ValuesFor(string key) => Filters.TryGetValue(key, out var v) ? v : [];

    /// <summary>Lee la dirección con las reglas de los botones activos de la categoría.</summary>
    public static CatalogState Parse(IQueryCollection query, IReadOnlyList<CategoryActionDto> actions)
    {
        var search = query[SearchParam].ToString().Trim();
        if (search.Length > ItemQuery.MaxSearchLength) search = search[..ItemQuery.MaxSearchLength];

        var filters = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var key in FilterKeys(actions))
        {
            var values = query[key].Select(v => (v ?? "").Trim())
                .Where(v => v.Length is > 0 and <= MaxValueLength)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(MaxValuesPerKey)
                .ToList();
            if (values.Count > 0) filters[key] = values;
        }

        bool Has(string type) => actions.Any(a => a.ActionTypeCode == type);
        var sort = query[SortParam].ToString() switch
        {
            SortNewest when Has(CatalogCodes.ActionTypes.New) => ItemSort.Newest,
            SortPopular when Has(CatalogCodes.ActionTypes.Popular) => ItemSort.Popular,
            _ => ItemSort.Name,
        };
        var collections = query[CollectionsParam] == "1" && Has(CatalogCodes.ActionTypes.Collections);

        return new CatalogState(search.Length == 0 ? null : search, filters, collections, sort)
        {
            OnlyPromotions = query[PromotionsParam] == "1" && Has(CatalogCodes.ActionTypes.Promotions),
            Bundle = Has(CatalogCodes.ActionTypes.Bundle) && query[BundleParam].ToString() is { Length: > 0 and <= 100 } b && Slug.IsValid(b) ? b : null,
        };
    }

    /// <summary>Claves de atributo que admiten los botones de filtro activos (Creator, Genre, Format).</summary>
    public static IReadOnlyList<string> FilterKeys(IReadOnlyList<CategoryActionDto> actions) =>
        actions.Where(a => CatalogCodes.ActionTypes.AttributeFilters.Contains(a.ActionTypeCode))
            .Select(a => ActionConfig.TryParse(a.Config, out var c) ? c.Attribute : null)
            .OfType<string>()
            .Where(k => !Reserved.Contains(k))
            .Distinct(StringComparer.Ordinal)
            .ToList();

    /// <summary>Consulta para el SP. Con «Estrenos», el atributo configurado (año o versión).</summary>
    public ItemQuery ToItemQuery(int categoryId, IReadOnlyList<CategoryActionDto> actions, int page, int pageSize = ItemQuery.DefaultPageSize)
    {
        string? sortKey = null;
        if (Sort == ItemSort.Newest)
        {
            var newAction = actions.FirstOrDefault(a => a.ActionTypeCode == CatalogCodes.ActionTypes.New);
            if (newAction is not null && ActionConfig.TryParse(newAction.Config, out var c)) sortKey = c.Attribute;
        }

        return new ItemQuery
        {
            CategoryId = categoryId,
            Search = Search,
            Filters = Filters.Select(f => new AttributeFilter(f.Key, f.Value)).ToList(),
            OnlyCollections = OnlyCollections,
            OnlyPromotions = OnlyPromotions,
            BundleSlug = Bundle,
            Sort = Sort,
            SortAttributeKey = sortKey,
            Page = page,
            PageSize = pageSize,
        };
    }

    /// <summary>Cadena de consulta (sin «?»), en orden estable. Vacía si es el estado por defecto.</summary>
    public string ToQueryString()
    {
        var parts = new List<string>();
        if (Search is not null) parts.Add($"{SearchParam}={Uri.EscapeDataString(Search)}");
        foreach (var (key, values) in Filters.OrderBy(f => f.Key, StringComparer.Ordinal))
            parts.AddRange(values.Select(v => $"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(v)}"));
        if (OnlyCollections) parts.Add($"{CollectionsParam}=1");
        if (Sort != ItemSort.Name) parts.Add($"{SortParam}={(Sort == ItemSort.Newest ? SortNewest : SortPopular)}");
        if (OnlyPromotions) parts.Add($"{PromotionsParam}=1");
        if (Bundle is not null) parts.Add($"{BundleParam}={Uri.EscapeDataString(Bundle)}");
        return string.Join("&", parts);
    }
}

/// <summary>Texto de búsqueda normalizado para la analítica (decisión 8A): minúsculas, sin acentos, espacios simples, ≤ 100.</summary>
public static class SearchText
{
    public const int MinLength = 2;

    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var decomposed = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        var lastSpace = false;
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsWhiteSpace(ch))
            {
                if (!lastSpace) builder.Append(' ');
                lastSpace = true;
                continue;
            }
            builder.Append(ch);
            lastSpace = false;
        }

        var normalized = builder.ToString().Normalize(NormalizationForm.FormC).Trim();
        return normalized.Length <= ItemQuery.MaxSearchLength ? normalized : normalized[..ItemQuery.MaxSearchLength];
    }
}

/// <summary>Un botón de la barra de la categoría ya resuelto para la vista.</summary>
/// <param name="Action">Fila de catalog.CategoryActions (etiqueta, ícono, tipo).</param>
/// <param name="AttributeKey">Clave de atributo (Creator, Genre, Format).</param>
/// <param name="Values">Valores con su conteo (menú o control segmentado).</param>
/// <param name="Selected">Valores elegidos en la dirección.</param>
/// <param name="IsActive">Filtro u orden aplicado.</param>
/// <param name="Count">Elementos que sugiere «Recomiéndame algo».</param>
public sealed record ToolbarAction(
    CategoryActionDto Action,
    string? AttributeKey,
    IReadOnlyList<AttributeValueCountDto> Values,
    IReadOnlyList<string> Selected,
    bool IsActive,
    int Count)
{
    /// <summary>Más de este número de valores: el menú trae buscador interno (decisión 3A).</summary>
    public const int MenuSearchThreshold = 10;

    public const int DefaultRecommendCount = 3;

    public string Type => Action.ActionTypeCode;
    public bool HasMenuSearch => Values.Count > MenuSearchThreshold;
    public string DomId => $"accion-{Action.Id}";
}
