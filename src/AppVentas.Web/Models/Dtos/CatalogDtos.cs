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
