namespace AppVentas.Web.Models.Dtos;

/// <summary>Resultado de dbo.usp_System_Ping.</summary>
public sealed record DatabasePingDto
{
    public string DatabaseName { get; init; } = "";
    public string ServerVersion { get; init; } = "";
    public string ServerEdition { get; init; } = "";
    public int CompatibilityLevel { get; init; }
    public DateTime ServerUtcNow { get; init; }
}

/// <summary>Fila de dbo.SchemaVersions (dbo.usp_SchemaVersions_GetLatest).</summary>
public sealed record SchemaVersionDto
{
    public string Id { get; init; } = "";
    public DateTime AppliedAt { get; init; }
    public string Block { get; init; } = "";
    public string Description { get; init; } = "";
}
