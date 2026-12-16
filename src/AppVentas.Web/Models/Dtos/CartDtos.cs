namespace AppVentas.Web.Models.Dtos;

// F3/B3.2 · Filas de los SPs del carrito (sales.usp_Cart_*).

/// <summary>Línea del carrito con precio vigente (sales.tvf_CartLines). Un elemento suelto o un paquete.</summary>
public sealed class CartLineDto
{
    public int CartItemId { get; init; }
    public int? ItemId { get; init; }
    public int? BundleId { get; init; }
    public string Name { get; init; } = "";
    public string Slug { get; init; } = "";
    public string CategorySlug { get; init; } = "";
    public string CategoryName { get; init; } = "";
    public string? ImagePath { get; init; }
    public int? ItemCount { get; init; }

    /// <summary>Precio normal (paquete: suma de los normales de sus componentes). Null si el elemento ya no tiene precio.</summary>
    public decimal? NormalPrice { get; init; }

    /// <summary>Lo que se paga: con la mejor promoción vigente o el precio del paquete.</summary>
    public decimal? UnitPrice { get; init; }

    public string? PromotionName { get; init; }
    public string? DeliveryType { get; init; }
    public bool IsAvailable { get; init; }
    public DateTime CreatedAt { get; init; }

    public bool IsBundle => BundleId is not null;
}

/// <summary>Elemento elegido para una línea de paquete.</summary>
public sealed class CartComponentDto
{
    public int CartItemId { get; init; }
    public int ItemId { get; init; }
    public string Name { get; init; } = "";
    public string Slug { get; init; } = "";
    public decimal? Price { get; init; }
    public bool IsAvailable { get; init; }
}

/// <summary>Línea mínima para el indicador (sales.usp_Cart_GetSummary).</summary>
public sealed class CartSummaryLineDto
{
    public int CartItemId { get; init; }
    public int? ItemId { get; init; }
    public int? BundleId { get; init; }
}

/// <summary>Elemento dentro de un paquete del carrito.</summary>
public sealed class CartSummaryComponentDto
{
    public int CartItemId { get; init; }
    public int ItemId { get; init; }
}

/// <summary>Resultado de agregar un elemento suelto.</summary>
public sealed class CartAddedRow
{
    public int CartItemId { get; init; }
    public bool Added { get; init; }
}
