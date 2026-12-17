using AppVentas.Web.Models.Dtos;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>
/// Retención de los archivos entregados (sección "DeliveryRetention"). F3/B3.6, regla 3C aprobada:
/// 30 días si el pedido suma hasta 50 MB y 5 archivos; 15 si pasa de alguno. Se cuenta desde la última vez que el pedido pasó a
/// «Enviada» (o «Cancelada»). Solo se borran archivos subidos; claves y enlaces se quedan. F5 permitirá ajustarlo en el panel.
/// </summary>
public sealed class DeliveryRetentionOptions
{
    public const string SectionName = "DeliveryRetention";

    public int LongDays { get; set; } = 30;
    public int ShortDays { get; set; } = 15;
    public long LongMaxBytes { get; set; } = 50L * 1024 * 1024;
    public int LongMaxFiles { get; set; } = 5;

    /// <summary>La limpieza corre al arrancar (tras este retraso) y cada CleanupEveryHours mientras la app está encendida.</summary>
    public bool CleanupEnabled { get; set; } = true;
    public int CleanupStartupDelaySeconds { get; set; } = 60;
    public int CleanupEveryHours { get; set; } = 6;
}

/// <summary>Plazo de los archivos de un pedido: días que aplican, desde cuándo y hasta cuándo (null mientras no se envía).</summary>
public sealed record DeliveryRetentionInfo(int Days, long Bytes, int Files, DateTime? BaseAt, DateTime? ExpiresAt);

public sealed class DeliveryRetention(IOptions<DeliveryRetentionOptions> options)
{
    private DeliveryRetentionOptions Settings => options.Value;

    public int DaysFor(long bytes, int files) =>
        bytes <= Settings.LongMaxBytes && files <= Settings.LongMaxFiles ? Settings.LongDays : Settings.ShortDays;

    public DateTime ExpiresAt(DateTime baseAtUtc, long bytes, int files) => baseAtUtc.AddDays(DaysFor(bytes, files));

    /// <summary>Plazo de un pedido con archivos subidos; null si no tiene ninguno. Sin fecha mientras está «Por realizar» o antes.</summary>
    public DeliveryRetentionInfo? For(OrderDetail detail)
    {
        var uploaded = detail.Deliveries.Where(d => d.DeliveryType == "File").ToList();
        if (uploaded.Count == 0) return null;

        var bytes = uploaded.Sum(d => d.SizeBytes ?? 0);
        var days = DaysFor(bytes, uploaded.Count);
        DateTime? baseAt = detail.Order.Status is OrderStatuses.Sent or OrderStatuses.Completed or OrderStatuses.Cancelled
            ? detail.History.Where(h => h.ToStatus is OrderStatuses.Sent or OrderStatuses.Cancelled).Select(h => (DateTime?)h.CreatedAt).Max()
            : null;
        return new DeliveryRetentionInfo(days, bytes, uploaded.Count, baseAt, baseAt?.AddDays(days));
    }
}
