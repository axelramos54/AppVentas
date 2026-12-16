namespace AppVentas.Web.Models.Dtos;

/// <summary>Fila de catalog.usp_Categories_GetAll. F2/B2.1.</summary>
public sealed class CategoryDto
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Slug { get; init; } = "";
    public string? Description { get; init; }
    public string? ImagePath { get; init; }
    public int SortOrder { get; init; }

    /// <summary>S, M o L: tamaño mínimo de tarjeta en el grid (B2.4).</summary>
    public string GridSize { get; init; } = "M";
    public bool IsActive { get; init; }
    public int ItemCount { get; init; }

    /// <summary>Todos los elementos, activos o no (admin, B2.7).</summary>
    public int TotalItemCount { get; init; }

    /// <summary>Versión de fila para el control de concurrencia (B2.7).</summary>
    public byte[] RowVer { get; init; } = [];
}

/// <summary>Fila de catalog.usp_CategoryAttributes_GetByCategory.</summary>
public sealed class CategoryAttributeDto
{
    public int Id { get; init; }
    public int CategoryId { get; init; }
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";

    /// <summary>Text, Number o Year.</summary>
    public string DataType { get; init; } = "Text";
    public bool IsFilterable { get; init; }
    public bool IsMultiValue { get; init; }
    public int SortOrder { get; init; }
    public bool IsActive { get; init; }
    public byte[] RowVer { get; init; } = [];
}

/// <summary>Fila de catalog.usp_ActionTypes_GetAll.</summary>
public sealed class ActionTypeDto
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
    public string Design { get; init; } = "";
    public string Description { get; init; } = "";
    public string DefaultLabel { get; init; } = "";
    public string DefaultIcon { get; init; } = "";
    public int SortOrder { get; init; }
}

/// <summary>Fila de catalog.usp_CategoryActions_GetByCategory.</summary>
public sealed class CategoryActionDto
{
    public int Id { get; init; }
    public int CategoryId { get; init; }
    public int ActionTypeId { get; init; }
    public string ActionTypeCode { get; init; } = "";
    public string Design { get; init; } = "";
    public string Label { get; init; } = "";
    public string Icon { get; init; } = "";
    public bool IsEnabled { get; init; }
    public int SortOrder { get; init; }
    public string? Config { get; init; }
    public byte[] RowVer { get; init; } = [];
}

/// <summary>Fila de catalog.usp_Items_GetPaged / usp_Items_GetRecommended (tarjeta del grid).</summary>
public sealed class ItemSummaryDto
{
    public int Id { get; init; }
    public int CategoryId { get; init; }
    public string Name { get; init; } = "";
    public string Slug { get; init; } = "";
    public string? ShortDescription { get; init; }
    public string? ImagePath { get; init; }
    public decimal? Price { get; init; }
    public bool IsPriceOnRequest { get; init; }

    /// <summary>File, Key o Link.</summary>
    public string DeliveryType { get; init; } = "";
    public bool IsCollection { get; init; }
    public bool IsFeatured { get; init; }
    public int OrderCount { get; init; }
    public DateTime CreatedAt { get; init; }

    /// <summary>Precio con la mejor promoción vigente (B2.6); null si no hay.</summary>
    public decimal? PromoPrice { get; init; }
    public int? PromotionId { get; init; }

    /// <summary>Fin de la promoción aplicada (UTC); null si no termina.</summary>
    public DateTime? PromoEndsAt { get; init; }

    /// <summary>Total de elementos con los mismos filtros (igual en todas las filas de la página).</summary>
    public int TotalCount { get; init; }
}

/// <summary>Fila de catalog.usp_Items_GetBySlug / usp_Items_GetById (detalle).</summary>
public sealed class ItemDetailDto
{
    public int Id { get; init; }
    public int CategoryId { get; init; }
    public string CategorySlug { get; init; } = "";
    public string Name { get; init; } = "";
    public string Slug { get; init; } = "";
    public string? ShortDescription { get; init; }
    public string? Description { get; init; }
    public string? ImagePath { get; init; }
    public decimal? Price { get; init; }
    public bool IsPriceOnRequest { get; init; }
    public string DeliveryType { get; init; } = "";
    public bool IsCollection { get; init; }
    public bool IsFeatured { get; init; }
    public int OrderCount { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }

    /// <summary>Precio con la mejor promoción vigente (B2.6); null si no hay.</summary>
    public decimal? PromoPrice { get; init; }
    public int? PromotionId { get; init; }
    public DateTime? PromoEndsAt { get; init; }

    /// <summary>Versión de fila (solo usp_Items_GetById, B2.7).</summary>
    public byte[] RowVer { get; init; } = [];
}

/// <summary>Fila de catalog.usp_ItemAttributeValues_GetByItem.</summary>
public sealed class ItemAttributeValueDto
{
    public int AttributeId { get; init; }
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
    public string DataType { get; init; } = "Text";
    public string Value { get; init; } = "";
}

/// <summary>Fila de catalog.usp_CategoryAttributes_GetValues (opciones de un filtro).</summary>
public sealed class AttributeValueCountDto
{
    public string Value { get; init; } = "";
    public int ItemCount { get; init; }
}

/// <summary>Fila de catalog.usp_Promotions_GetActiveByCategory / usp_Promotions_GetHighlighted. F2/B2.6.</summary>
public sealed class PromotionDto
{
    public int Id { get; init; }
    public int CategoryId { get; init; }

    /// <summary>Solo en usp_Promotions_GetHighlighted (aside del Inicio).</summary>
    public string? CategorySlug { get; init; }
    public string? CategoryName { get; init; }
    public string Name { get; init; } = "";
    public string? Description { get; init; }

    /// <summary>Percent o FixedPrice.</summary>
    public string DiscountType { get; init; } = "";
    public decimal DiscountValue { get; init; }

    /// <summary>Category o Items.</summary>
    public string Scope { get; init; } = "";
    public DateTime? StartsAt { get; init; }
    public DateTime? EndsAt { get; init; }

    /// <summary>Tema de colores ligado (A-018); aún sin uso.</summary>
    public string? ThemeKey { get; init; }

    /// <summary>Elementos que esta promoción rebaja.</summary>
    public int ItemCount { get; init; }

    /// <summary>Mayor descuento en porcentaje entre esos elementos.</summary>
    public int MaxPercent { get; init; }

    // Solo en el admin (B2.7).
    public bool IsActive { get; init; } = true;
    public byte[] RowVer { get; init; } = [];

    /// <summary>Elementos elegidos ("1,2,3"; usp_Promotions_GetById).</summary>
    public string? ItemIdList { get; init; }
    public IReadOnlyList<int> ItemIds => OfferItemIds.Parse(ItemIdList);
}

/// <summary>Fila de catalog.usp_Bundles_GetActiveByCategory. F2/B2.6.</summary>
public sealed class BundleDto
{
    public int Id { get; init; }
    public int CategoryId { get; init; }
    public string Name { get; init; } = "";
    public string Slug { get; init; } = "";
    public string? Description { get; init; }

    /// <summary>Elementos que se eligen (N).</summary>
    public int ItemCount { get; init; }
    public decimal Price { get; init; }
    public string Scope { get; init; } = "";
    public DateTime? StartsAt { get; init; }
    public DateTime? EndsAt { get; init; }
    public int SortOrder { get; init; }
    public int EligibleCount { get; init; }

    /// <summary>Suma normal de los N elementos elegibles más caros.</summary>
    public decimal MaxNormalTotal { get; init; }

    /// <summary>Ahorro máximo posible (nunca negativo).</summary>
    public decimal MaxSavings => Math.Max(0, MaxNormalTotal - Price);

    // Solo en el admin (B2.7).
    public bool IsActive { get; init; } = true;
    public byte[] RowVer { get; init; } = [];

    /// <summary>Elementos elegibles elegidos ("1,2,3"; usp_Bundles_GetById).</summary>
    public string? ItemIdList { get; init; }
    public IReadOnlyList<int> ItemIds => OfferItemIds.Parse(ItemIdList);
}

/// <summary>Resultado de catalog.usp_Bundles_Quote. Savings ≤ 0: con esa selección no conviene el paquete.</summary>
public sealed class BundleQuoteDto
{
    public int BundleId { get; init; }
    public string Name { get; init; } = "";
    public int ItemCount { get; init; }
    public decimal Price { get; init; }
    public decimal NormalTotal { get; init; }
    public decimal Savings { get; init; }
}

/// <summary>Fila de catalog.usp_Items_GetPrices (F3 congela con esto el precio del pedido).</summary>
public sealed class ItemPriceDto
{
    public int Id { get; init; }
    public int CategoryId { get; init; }
    public decimal? Price { get; init; }
    public bool IsPriceOnRequest { get; init; }
    public bool IsActive { get; init; }
    public decimal? PromoPrice { get; init; }
    public int? PromotionId { get; init; }
    public DateTime? PromoEndsAt { get; init; }

    /// <summary>Lo que se cobra hoy: el precio de la promoción si la hay.</summary>
    public decimal? CurrentPrice => PromoPrice ?? Price;
}

internal static class OfferItemIds
{
    public static IReadOnlyList<int> Parse(string? list) =>
        string.IsNullOrEmpty(list) ? [] : list.Split(',').Select(s => int.TryParse(s, out var id) ? id : 0).Where(id => id > 0).ToList();
}

/// <summary>Fila de catalog.usp_Items_GetAdminPaged (lista de elementos del admin, B2.7).</summary>
public sealed class AdminItemDto
{
    public int Id { get; init; }
    public int CategoryId { get; init; }
    public string Name { get; init; } = "";
    public string Slug { get; init; } = "";
    public string? ShortDescription { get; init; }
    public string? ImagePath { get; init; }
    public decimal? Price { get; init; }
    public bool IsPriceOnRequest { get; init; }
    public string DeliveryType { get; init; } = "";
    public bool IsCollection { get; init; }
    public bool IsFeatured { get; init; }
    public int OrderCount { get; init; }
    public bool IsActive { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
    public decimal? PromoPrice { get; init; }
    public int? PromotionId { get; init; }
    public DateTime? PromoEndsAt { get; init; }
    public int TotalCount { get; init; }
}

/// <summary>Fila de catalog.usp_Items_GetPickList (selectores de promociones y paquetes, B2.7).</summary>
public sealed class ItemPickDto
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Slug { get; init; } = "";
    public string? ImagePath { get; init; }
    public decimal? Price { get; init; }
    public bool IsPriceOnRequest { get; init; }
    public bool IsActive { get; init; }
}

/// <summary>Fila de catalog.usp_ItemAttributeValues_GetSuggestions (autocompletar, B2.7).</summary>
public sealed class AttributeSuggestionDto
{
    public int AttributeId { get; init; }
    public string Value { get; init; } = "";
    public int ItemCount { get; init; }
}
