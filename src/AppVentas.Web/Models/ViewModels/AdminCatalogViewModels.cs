using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using AppVentas.Web.Infrastructure.Catalog;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Models.ViewModels;

/* Administración del catálogo (F2/B2.7). Formularios en páginas propias; versión de fila en un campo oculto (4A). */

/// <summary>Versión de fila ↔ texto para el campo oculto del formulario.</summary>
public static class RowVersionText
{
    public static string Encode(byte[]? value) => value is { Length: > 0 } ? Convert.ToBase64String(value) : "";

    public static byte[]? Decode(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            var bytes = Convert.FromBase64String(text);
            return bytes.Length == 8 ? bytes : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

/// <summary>Pestañas de una categoría en el admin.</summary>
public static class AdminCategoryTabs
{
    public const string Data = "datos";
    public const string Attributes = "atributos";
    public const string Actions = "botones";
    public const string Items = "elementos";
    public const string Offers = "ofertas";
}

/// <summary>Encabezado común de las páginas de una categoría (migas, estado y pestañas).</summary>
public sealed record AdminCategoryHeader(CategoryDto Category, string Tab, bool CanEdit, string? Crumb = null);

/// <summary>Lista de categorías con búsqueda, estado y paginación.</summary>
public sealed record AdminCategoryListViewModel(
    IReadOnlyList<CategoryDto> Items, string? Search, string Status, int Page, int TotalPages, int Total, bool CanEdit, bool CanReorder)
{
    public const int PageSize = 20;
    public static readonly IReadOnlyList<(string Value, string Label)> Statuses = [("todas", "Todas"), ("activas", "Activas"), ("inactivas", "Inactivas")];
}

/// <summary>Formulario de categoría (crear o editar).</summary>
public sealed class CategoryFormModel
{
    public int? Id { get; set; }

    [Display(Name = "Nombre")]
    [Required(ErrorMessage = "Escribe el nombre.")]
    [StringLength(100, ErrorMessage = "Máximo 100 caracteres.")]
    public string Name { get; set; } = "";

    [Display(Name = "Dirección (slug)")]
    [StringLength(100, ErrorMessage = "Máximo 100 caracteres.")]
    public string? Slug { get; set; }

    [Display(Name = "Descripción")]
    [StringLength(500, ErrorMessage = "Máximo 500 caracteres.")]
    public string? Description { get; set; }

    [Display(Name = "Tamaño de las tarjetas")]
    public string GridSize { get; set; } = "M";

    [Display(Name = "Activa (visible en el sitio)")]
    public bool IsActive { get; set; } = true;

    public string? RowVersion { get; set; }

    public static CategoryFormModel From(CategoryDto c) => new()
    {
        Id = c.Id, Name = c.Name, Slug = c.Slug, Description = c.Description, GridSize = c.GridSize, IsActive = c.IsActive,
        RowVersion = RowVersionText.Encode(c.RowVer),
    };

    public CategoryInput ToInput() =>
        new(Id, Name, Slug, Description, null, GridSize, IsActive, RowVersionText.Decode(RowVersion));
}

/// <summary>Página de datos de una categoría: el formulario, su imagen y la vista previa del grid.</summary>
public sealed record AdminCategoryFormViewModel(CategoryFormModel Form, CategoryDto? Category, bool CanEdit)
{
    public bool IsNew => Category is null;
    public static readonly IReadOnlyList<(string Value, string Label, string Hint)> GridSizes =
        [("S", "Chicas", "Más tarjetas por fila: música, apps."), ("M", "Medianas", "Equilibrado."), ("L", "Grandes", "Pósters: películas.")];
}

/// <summary>Formulario de atributo. La clave no cambia después de crearlo.</summary>
public sealed class AttributeFormModel
{
    public int? Id { get; set; }

    [Display(Name = "Clave")]
    [Required(ErrorMessage = "Escribe la clave.")]
    [RegularExpression("^[a-z0-9_]{1,50}$", ErrorMessage = "Solo minúsculas, números y guion bajo (máximo 50).")]
    public string Key { get; set; } = "";

    [Display(Name = "Etiqueta")]
    [Required(ErrorMessage = "Escribe la etiqueta.")]
    [StringLength(100, ErrorMessage = "Máximo 100 caracteres.")]
    public string Label { get; set; } = "";

    [Display(Name = "Tipo de dato")]
    public string DataType { get; set; } = "Text";

    [Display(Name = "Se puede filtrar por él")]
    public bool IsFilterable { get; set; }

    [Display(Name = "Admite varios valores")]
    public bool IsMultiValue { get; set; }

    [Display(Name = "Activo")]
    public bool IsActive { get; set; } = true;

    public string? RowVersion { get; set; }

    public static AttributeFormModel From(CategoryAttributeDto a) => new()
    {
        Id = a.Id, Key = a.Key, Label = a.Label, DataType = a.DataType, IsFilterable = a.IsFilterable, IsMultiValue = a.IsMultiValue,
        IsActive = a.IsActive, RowVersion = RowVersionText.Encode(a.RowVer),
    };

    public CategoryAttributeInput ToInput(int categoryId) =>
        new(Id, categoryId, Key.Trim(), Label.Trim(), DataType, IsFilterable, IsMultiValue, null, IsActive, RowVersionText.Decode(RowVersion));

    public static readonly IReadOnlyList<(string Value, string Label)> DataTypes = [("Text", "Texto"), ("Number", "Número"), ("Year", "Año")];
}

public sealed record AdminAttributeFormViewModel(AdminCategoryHeader Header, AttributeFormModel Form, IReadOnlyList<string> UsedBy)
{
    public bool IsNew => Form.Id is null;
}

/// <summary>Lista de atributos con los botones que usa cada uno.</summary>
public sealed record AdminAttributesViewModel(AdminCategoryHeader Header, CategoryView View)
{
    public IReadOnlyList<string> UsedBy(string key) => AdminActionConfig.UsersOf(key, View.Actions);
}

/// <summary>Configuración guiada de un botón (8A): atributo o cantidad, según el tipo; nunca JSON a mano.</summary>
public static class AdminActionConfig
{
    public static bool UsesAttribute(string type) =>
        CatalogCodes.ActionTypes.AttributeFilters.Contains(type) || type == CatalogCodes.ActionTypes.New;

    public static bool UsesCount(string type) => type == CatalogCodes.ActionTypes.Recommend;

    /// <summary>Atributos que puede usar el tipo: filtrables (Creador, Género, Formato) o de año/número (Novedades).</summary>
    public static IReadOnlyList<CategoryAttributeDto> Eligible(string type, IEnumerable<CategoryAttributeDto> attributes) => type switch
    {
        _ when CatalogCodes.ActionTypes.AttributeFilters.Contains(type) => attributes.Where(a => a.IsActive && a.IsFilterable).ToList(),
        CatalogCodes.ActionTypes.New => attributes.Where(a => a.IsActive && a.DataType is "Year" or "Number").ToList(),
        _ => [],
    };

    public static string? ToJson(string type, string? attribute, int? count)
    {
        if (CatalogCodes.ActionTypes.AttributeFilters.Contains(type) || (type == CatalogCodes.ActionTypes.New && !string.IsNullOrWhiteSpace(attribute)))
            return JsonSerializer.Serialize(new { attribute = attribute?.Trim() ?? "" });
        if (type == CatalogCodes.ActionTypes.Recommend && count is not null)
            return JsonSerializer.Serialize(new { count });
        return null;
    }

    public static IReadOnlyList<string> UsersOf(string key, IEnumerable<CategoryActionDto> actions) =>
        actions.Where(a => ActionConfig.TryParse(a.Config, out var c) && c.Attribute == key)
            .Select(a => a.IsEnabled ? a.Label : $"{a.Label} (apagado)").ToList();
}

/// <summary>Formulario de botón.</summary>
public sealed class ActionFormModel
{
    public int? Id { get; set; }
    public string ActionTypeCode { get; set; } = "";

    [Display(Name = "Etiqueta")]
    [StringLength(60, ErrorMessage = "Máximo 60 caracteres.")]
    public string? Label { get; set; }

    [Display(Name = "Ícono")]
    [StringLength(60)]
    public string? Icon { get; set; }

    [Display(Name = "Activo (visible en el sitio)")]
    public bool IsEnabled { get; set; } = true;

    [Display(Name = "Atributo")]
    public string? Attribute { get; set; }

    [Display(Name = "Cuántas sugerencias")]
    [Range(1, ActionConfig.MaxRecommendCount, ErrorMessage = "Entre 1 y 12.")]
    public int? Count { get; set; }

    public string? RowVersion { get; set; }

    public static ActionFormModel From(CategoryActionDto a)
    {
        ActionConfig.TryParse(a.Config, out var config);
        return new ActionFormModel
        {
            Id = a.Id, ActionTypeCode = a.ActionTypeCode, Label = a.Label, Icon = a.Icon, IsEnabled = a.IsEnabled,
            Attribute = config.Attribute, Count = config.Count, RowVersion = RowVersionText.Encode(a.RowVer),
        };
    }

    public CategoryActionInput ToInput(int categoryId) =>
        new(Id, categoryId, ActionTypeCode, Label, Icon, IsEnabled, null, AdminActionConfig.ToJson(ActionTypeCode, Attribute, Count),
            RowVersionText.Decode(RowVersion));
}

/// <summary>Página del botón: formulario guiado y vista previa (valores reales para Formato).</summary>
public sealed record AdminActionFormViewModel(
    AdminCategoryHeader Header, ActionTypeDto Type, ActionFormModel Form,
    IReadOnlyList<CategoryAttributeDto> EligibleAttributes, IReadOnlyDictionary<string, IReadOnlyList<string>> SampleValues)
{
    public bool IsNew => Form.Id is null;
}

/// <summary>Tabla de botones de una categoría, con los tipos que se pueden agregar.</summary>
public sealed record AdminActionsViewModel(AdminCategoryHeader Header, CategoryView View, IReadOnlyList<ActionTypeDto> Types)
{
    /// <summary>Problemas de configuración de un botón (p. ej., su atributo se desactivó); vacío si está bien.</summary>
    public IReadOnlyList<string> Problems(CategoryActionDto action) =>
        ActionConfig.Validate(action.ActionTypeCode, action.Config, View.Attributes);

    public ActionTypeDto? TypeOf(CategoryActionDto action) => Types.FirstOrDefault(t => t.Code == action.ActionTypeCode);
}

/// <summary>Vista previa del grid de una categoría con tarjetas reales (9A), en un iframe.</summary>
public sealed record AdminGridPreviewViewModel(CategoryDto Category, string GridSize, IReadOnlyList<ItemSummaryDto> Items)
{
    public string CardMinVar => GridSize switch { "S" => "var(--av-card-s)", "L" => "var(--av-card-l)", _ => "var(--av-card-m)" };
}

/// <summary>Flechas subir/bajar de una fila: un POST a <see cref="Url"/> con direccion = -1 o 1.</summary>
public sealed record MoveButtonsModel(string Url, string Name, bool IsFirst, bool IsLast);

/* ===== Entrega 2: elementos (5A, 6A) ===== */

/// <summary>Lista de elementos: búsqueda, estado, filtro rápido, paginación e interruptor por fila.</summary>
public sealed record AdminItemListViewModel(AdminCategoryHeader Header, AdminItemPage Page, string? Search, string Status, string? Filter)
{
    /// <summary>Valor en la URL (español) ↔ valor del SP.</summary>
    public static readonly IReadOnlyList<(string Value, string Code, string Label)> Statuses =
        [("todos", "All", "Todos"), ("activos", "Active", "Activos"), ("inactivos", "Inactive", "Inactivos")];

    public static readonly IReadOnlyList<(string Value, string Code, string Label)> Filters =
    [
        ("sin-imagen", "NoImage", "Sin imagen"), ("consultar", "OnRequest", "Consultar precio"), ("destacados", "Featured", "Destacados"),
        ("colecciones", "Collection", "Colecciones"), ("en-promocion", "Promotion", "Con promoción"),
    ];

    public static string StatusCode(string? value) => Statuses.FirstOrDefault(s => s.Value == value).Code ?? "All";
    public static string? FilterCode(string? value) => Filters.FirstOrDefault(f => f.Value == value).Code;

    public string PageUrl(int page)
    {
        var query = new List<string>();
        if (!string.IsNullOrEmpty(Search)) query.Add($"q={Uri.EscapeDataString(Search)}");
        if (Status != "todos") query.Add($"estado={Status}");
        if (Filter is not null) query.Add($"filtro={Filter}");
        if (page > 1) query.Add($"pagina={page}");
        return $"/admin/catalogo/{Header.Category.Id}/elementos{(query.Count > 0 ? "?" + string.Join("&", query) : "")}";
    }

    public bool IsFiltered => !string.IsNullOrEmpty(Search) || Status != "todos" || Filter is not null;
}

/// <summary>Formulario de elemento en una página con secciones (5A). Values: clave de atributo → texto (varios separados por comas).</summary>
public sealed class ItemFormModel
{
    public const char Separator = ',';

    public int? Id { get; set; }

    [Display(Name = "Nombre")]
    [Required(ErrorMessage = "Escribe el nombre.")]
    [StringLength(200, ErrorMessage = "Máximo 200 caracteres.")]
    public string Name { get; set; } = "";

    [Display(Name = "Dirección (slug)")]
    [StringLength(200, ErrorMessage = "Máximo 200 caracteres.")]
    public string? Slug { get; set; }

    [Display(Name = "Descripción corta")]
    [StringLength(300, ErrorMessage = "Máximo 300 caracteres.")]
    public string? ShortDescription { get; set; }

    [Display(Name = "Descripción")]
    [StringLength(4000, ErrorMessage = "Máximo 4,000 caracteres.")]
    public string? Description { get; set; }

    [Display(Name = "Precio (MXN)")]
    [Range(typeof(decimal), "0", "99999999.99", ErrorMessage = "Escribe un precio válido.")]
    public decimal? Price { get; set; }

    [Display(Name = "Consultar precio (sin precio fijo)")]
    public bool IsPriceOnRequest { get; set; }

    [Display(Name = "Se entrega como")]
    public string DeliveryType { get; set; } = "Link";

    [Display(Name = "Es una colección (serie, saga, discografía)")]
    public bool IsCollection { get; set; }

    [Display(Name = "Destacado (aparece primero en Inicio y Recomiéndame)")]
    public bool IsFeatured { get; set; }

    [Display(Name = "Activo (visible en el sitio)")]
    public bool IsActive { get; set; } = true;

    public string? RowVersion { get; set; }

    public Dictionary<string, string?> Values { get; set; } = new(StringComparer.Ordinal);

    public static readonly IReadOnlyList<(string Value, string Label, string Icon)> DeliveryTypes =
        [("Link", "Enlace", "bi-link-45deg"), ("Key", "Clave", "bi-key"), ("File", "Archivo", "bi-file-earmark-arrow-down")];

    public static ItemFormModel From(AdminItemView view) => new()
    {
        Id = view.Item.Id, Name = view.Item.Name, Slug = view.Item.Slug, ShortDescription = view.Item.ShortDescription,
        Description = view.Item.Description, Price = view.Item.Price, IsPriceOnRequest = view.Item.IsPriceOnRequest,
        DeliveryType = view.Item.DeliveryType, IsCollection = view.Item.IsCollection, IsFeatured = view.Item.IsFeatured,
        IsActive = view.Item.IsActive, RowVersion = RowVersionText.Encode(view.Item.RowVer),
        Values = view.Values.GroupBy(v => v.Key)
            .ToDictionary(g => g.Key, g => (string?)string.Join($"{Separator} ", g.Select(v => v.Value)), StringComparer.Ordinal),
    };

    /// <summary>Valores escritos de un atributo: separados por comas si admite varios; sin vacíos ni repetidos.</summary>
    public IReadOnlyList<string> ValuesOf(CategoryAttributeDto attribute)
    {
        if (!Values.TryGetValue(attribute.Key, out var text) || string.IsNullOrWhiteSpace(text)) return [];
        var parts = attribute.IsMultiValue ? text.Split(Separator) : [text];
        return parts.Select(p => p.Trim()).Where(p => p.Length > 0).Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>Errores por atributo (longitud y números o años válidos). Clave: nombre del campo.</summary>
    public IEnumerable<(string Field, string Message)> ValidateValues(IEnumerable<CategoryAttributeDto> attributes)
    {
        foreach (var a in attributes)
        {
            var field = $"Form.Values[{a.Key}]";
            foreach (var value in ValuesOf(a))
            {
                if (value.Length > 200) yield return (field, "Cada valor admite hasta 200 caracteres.");
                else if (a.DataType == "Year" && (!int.TryParse(value, out var year) || year is < 1000 or > 9999))
                    yield return (field, "Escribe un año de cuatro dígitos.");
                else if (a.DataType == "Number" && !decimal.TryParse(value, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out _))
                    yield return (field, "Escribe un número (con punto decimal).");
                else continue;
                break;
            }
        }
    }

    public ItemInput ToInput(int categoryId, IEnumerable<CategoryAttributeDto> attributes) =>
        new(Id, categoryId, Name.Trim(), string.IsNullOrWhiteSpace(Slug) ? null : Slug.Trim(), Blank(ShortDescription), Blank(Description),
            IsPriceOnRequest ? null : Price, IsPriceOnRequest, DeliveryType, IsCollection, IsFeatured, IsActive,
            attributes.Select(a => new AttributeFilter(a.Key, ValuesOf(a))).Where(f => f.Values.Count > 0).ToList(),
            RowVersionText.Decode(RowVersion));

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

/// <summary>Página del formulario de elemento. Suggestions: valores ya usados por clave de atributo (autocompletar).</summary>
public sealed record AdminItemFormViewModel(
    AdminCategoryHeader Header, ItemFormModel Form, IReadOnlyList<CategoryAttributeDto> Attributes,
    IReadOnlyDictionary<string, IReadOnlyList<string>> Suggestions, ItemDetailDto? Item)
{
    public string Action => Item is null ? $"/admin/catalogo/{Header.Category.Id}/elementos/nuevo" : $"/admin/catalogo/{Header.Category.Id}/elementos/{Item.Id}";
}

/* ===== Entrega 2: promociones y paquetes (10A) ===== */

/// <summary>Pestaña «Ofertas»: promociones por estado y paquetes en su orden.</summary>
public sealed record AdminOffersViewModel(AdminCategoryHeader Header, IReadOnlyList<PromotionDto> Promotions, IReadOnlyList<BundleDto> Bundles, DateTime NowUtc)
{
    public OfferStatus StatusOf(PromotionDto p) => OfferStatuses.Of(p.IsActive, p.StartsAt, p.EndsAt, NowUtc);
    public OfferStatus StatusOf(BundleDto b) => OfferStatuses.Of(b.IsActive, b.StartsAt, b.EndsAt, NowUtc);

    /// <summary>Vigentes, luego programadas, inactivas y vencidas; dentro, las más nuevas primero.</summary>
    public IReadOnlyList<PromotionDto> SortedPromotions =>
        Promotions.OrderBy(p => StatusOf(p) switch { OfferStatus.Current => 0, OfferStatus.Scheduled => 1, OfferStatus.Inactive => 2, _ => 3 })
            .ThenByDescending(p => p.Id).ToList();
}

/// <summary>Campos comunes de vigencia: hora local del negocio en el formulario, UTC en la BD.</summary>
public abstract class OfferFormModel
{
    public int? Id { get; set; }

    [Display(Name = "Nombre")]
    [Required(ErrorMessage = "Escribe el nombre.")]
    [StringLength(120, ErrorMessage = "Máximo 120 caracteres.")]
    public string Name { get; set; } = "";

    [Display(Name = "Descripción")]
    [StringLength(300, ErrorMessage = "Máximo 300 caracteres.")]
    public string? Description { get; set; }

    [Display(Name = "Aplica a")]
    public string Scope { get; set; } = "Category";

    /// <summary>Hora local (America/Mexico_City).</summary>
    [Display(Name = "Empieza")]
    public DateTime? StartsAt { get; set; }

    [Display(Name = "Termina")]
    public DateTime? EndsAt { get; set; }

    [Display(Name = "Activa")]
    public bool IsActive { get; set; } = true;

    public List<int> ItemIds { get; set; } = [];

    public string? RowVersion { get; set; }

    public static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}

public sealed class PromotionFormModel : OfferFormModel
{
    [Display(Name = "Tipo de descuento")]
    public string DiscountType { get; set; } = "Percent";

    [Display(Name = "Descuento")]
    [Required(ErrorMessage = "Escribe el descuento.")]
    [Range(typeof(decimal), "0.01", "99999999.99", ErrorMessage = "Escribe un valor mayor que cero.")]
    public decimal? DiscountValue { get; set; }

    public static PromotionFormModel From(PromotionDto p, Func<DateTime, DateTime> toLocal) => new()
    {
        Id = p.Id, Name = p.Name, Description = p.Description, DiscountType = p.DiscountType, DiscountValue = p.DiscountValue, Scope = p.Scope,
        StartsAt = p.StartsAt is { } s ? toLocal(s) : null, EndsAt = p.EndsAt is { } e ? toLocal(e) : null, IsActive = p.IsActive,
        ItemIds = [.. p.ItemIds], RowVersion = RowVersionText.Encode(p.RowVer),
    };

    public PromotionInput ToInput(int categoryId, Func<DateTime, DateTime> toUtc) =>
        new(Id, categoryId, Name.Trim(), Blank(Description), DiscountType, DiscountValue ?? 0, Scope,
            StartsAt is { } s ? toUtc(s) : null, EndsAt is { } e ? toUtc(e) : null, IsActive,
            Scope == "Items" ? ItemIds.Distinct().ToList() : [], null, RowVersionText.Decode(RowVersion));
}

public sealed class BundleFormModel : OfferFormModel
{
    [Display(Name = "Dirección (slug)")]
    [StringLength(100, ErrorMessage = "Máximo 100 caracteres.")]
    public string? Slug { get; set; }

    [Display(Name = "Elementos que se eligen")]
    [Range(2, 20, ErrorMessage = "Entre 2 y 20.")]
    public int ItemCount { get; set; } = 3;

    [Display(Name = "Precio del paquete (MXN)")]
    [Required(ErrorMessage = "Escribe el precio.")]
    [Range(typeof(decimal), "0.01", "99999999.99", ErrorMessage = "Escribe un precio mayor que cero.")]
    public decimal? Price { get; set; }

    public static BundleFormModel From(BundleDto b, Func<DateTime, DateTime> toLocal) => new()
    {
        Id = b.Id, Name = b.Name, Slug = b.Slug, Description = b.Description, ItemCount = b.ItemCount, Price = b.Price, Scope = b.Scope,
        StartsAt = b.StartsAt is { } s ? toLocal(s) : null, EndsAt = b.EndsAt is { } e ? toLocal(e) : null, IsActive = b.IsActive,
        ItemIds = [.. b.ItemIds], RowVersion = RowVersionText.Encode(b.RowVer),
    };

    public BundleInput ToInput(int categoryId, Func<DateTime, DateTime> toUtc) =>
        new(Id, categoryId, Name.Trim(), Blank(Slug), Blank(Description), ItemCount, Price ?? 0, Scope,
            StartsAt is { } s ? toUtc(s) : null, EndsAt is { } e ? toUtc(e) : null, null, IsActive,
            Scope == "Items" ? ItemIds.Distinct().ToList() : [], RowVersionText.Decode(RowVersion));
}

/// <summary>Página de promoción o paquete: el formulario y los elementos con precio para el selector y la vista previa en vivo.</summary>
public sealed record AdminOfferFormViewModel<TForm>(AdminCategoryHeader Header, TForm Form, IReadOnlyList<ItemPickDto> Items, OfferStatus? Status)
    where TForm : OfferFormModel
{
    /// <summary>JSON para la vista previa (solo elementos con precio): id, nombre, precio y si está activo.</summary>
    public string ItemsJson => JsonSerializer.Serialize(Items.Where(i => !i.IsPriceOnRequest && i.Price is not null)
        .Select(i => new { id = i.Id, name = i.Name, price = i.Price, active = i.IsActive }));

    public static readonly IReadOnlyList<(string Value, string Label)> Scopes = [("Category", "Toda la categoría"), ("Items", "Elementos elegidos")];
}
