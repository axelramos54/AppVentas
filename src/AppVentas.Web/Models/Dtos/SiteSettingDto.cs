namespace AppVentas.Web.Models.Dtos;

/// <summary>Fila de dbo.usp_SiteSettings_GetAll. F2/B2.2.</summary>
public sealed class SiteSettingDto
{
    public string Key { get; init; } = "";
    public string? Value { get; init; }

    /// <summary>Text, Int, Bool o Json.</summary>
    public string DataType { get; init; } = "Text";
    public string GroupName { get; init; } = "";
    public string Label { get; init; } = "";
    public string? Description { get; init; }
    public int SortOrder { get; init; }
    public DateTime? UpdatedAt { get; init; }
}
