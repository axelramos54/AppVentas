using System.Globalization;
using System.Text.Json;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.Dtos;
using Microsoft.Extensions.Caching.Memory;

namespace AppVentas.Web.Infrastructure.Settings;

/// <summary>Claves de dbo.SiteSettings (deben existir en la semilla de 03_datos_iniciales.sql). F2/B2.2.</summary>
public static class SiteSettingKeys
{
    public const string HeroEyebrow = "Home.HeroEyebrow";
    public const string HeroTitle = "Home.HeroTitle";
    public const string HeroDescription = "Home.HeroDescription";
    public const string HeroButton = "Home.HeroButton";
    public const string ShelfMaxItems = "Home.ShelfMaxItems";
    public const string AsideStepsTitle = "Aside.StepsTitle";
    public const string AsideSteps = "Aside.Steps";
    public const string AsideSupportHours = "Aside.SupportHours";
    public const string ServicesTitle = "Services.Title";             // B2.3
    public const string ServicesDescription = "Services.Description"; // B2.3
    public const string TransferBank = "Payment.TransferBank";                 // B3.1 (8A)
    public const string TransferBeneficiary = "Payment.TransferBeneficiary";
    public const string TransferClabe = "Payment.TransferClabe";
    public const string TransferCard = "Payment.TransferCard";
    public const string TransferInstructions = "Payment.TransferInstructions";
    public const string ReceiptInstructions = "Payment.ReceiptInstructions";   // B3.3 (5A)
    public const string PrivacyNotice = "Legal.PrivacyNotice";                 // B3.3 (7A, A-009)
    public const string SupportWhatsApp = "Support.WhatsApp";                  // B3.6 (6A)

    public static readonly IReadOnlyList<string> All =
        [HeroEyebrow, HeroTitle, HeroDescription, HeroButton, ShelfMaxItems, AsideStepsTitle, AsideSteps, AsideSupportHours,
         ServicesTitle, ServicesDescription, TransferBank, TransferBeneficiary, TransferClabe, TransferCard, TransferInstructions,
         ReceiptInstructions, PrivacyNotice];
}

/// <summary>Un paso del aside: texto en negritas + resto.</summary>
public sealed record AsideStep(string Strong, string Text);

/// <summary>Instantánea inmutable de los ajustes con lectura tipada y valores por defecto si falta o es inválido.</summary>
public sealed class SiteSettingsSnapshot(IReadOnlyDictionary<string, SiteSettingDto> settings)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static SiteSettingsSnapshot Empty { get; } = new(new Dictionary<string, SiteSettingDto>());

    public IReadOnlyDictionary<string, SiteSettingDto> All => settings;

    public string Text(string key, string fallback = "") =>
        settings.TryGetValue(key, out var s) && !string.IsNullOrWhiteSpace(s.Value) ? s.Value.Trim() : fallback;

    /// <summary>Texto o null si está vacío (para ocultar partes opcionales).</summary>
    public string? OptionalText(string key) => settings.TryGetValue(key, out var s) && !string.IsNullOrWhiteSpace(s.Value) ? s.Value.Trim() : null;

    public int Int(string key, int fallback, int min = int.MinValue, int max = int.MaxValue) =>
        settings.TryGetValue(key, out var s) && int.TryParse(s.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)
            ? Math.Clamp(n, min, max)
            : fallback;

    public T? JsonValue<T>(string key)
    {
        if (!settings.TryGetValue(key, out var s) || string.IsNullOrWhiteSpace(s.Value)) return default;
        try
        {
            return JsonSerializer.Deserialize<T>(s.Value, Json);
        }
        catch (JsonException)
        {
            return default;
        }
    }
}

public interface ISiteSettingsService
{
    /// <summary>Ajustes actuales (caché). Si la BD falla, devuelve una instantánea vacía: el sitio usa los textos por defecto.</summary>
    Task<SiteSettingsSnapshot> GetAsync(CancellationToken ct);

    /// <summary>Cambia un valor (B5.3), invalida la caché y lo registra en logs.EventLogs.</summary>
    Task<Result> SetAsync(string key, string? value, int? userId, CancellationToken ct);
}

/// <summary>Configuración del sitio en dbo.SiteSettings con caché en memoria. F2/B2.2.</summary>
public sealed class SiteSettingsService(
    ISiteSettingsRepository repository,
    IMemoryCache cache,
    IEventLogger events,
    ILogger<SiteSettingsService> logger) : ISiteSettingsService
{
    public const string CacheKey = "site-settings";
    public const string SettingChangedEvent = "Settings.Changed";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    public async Task<SiteSettingsSnapshot> GetAsync(CancellationToken ct)
    {
        if (cache.TryGetValue(CacheKey, out SiteSettingsSnapshot? cached) && cached is not null) return cached;
        try
        {
            var rows = await repository.GetAllAsync(ct);
            if (rows.IsFailure) return SiteSettingsSnapshot.Empty;
            var snapshot = new SiteSettingsSnapshot(rows.Value.ToDictionary(r => r.Key, StringComparer.Ordinal));
            cache.Set(CacheKey, snapshot, CacheDuration);
            return snapshot;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // Sin BD el sitio sigue mostrando los textos por defecto; no se cachea el fallo.
            logger.LogWarning(ex, "No se pudo leer la configuración del sitio.");
            return SiteSettingsSnapshot.Empty;
        }
    }

    public async Task<Result> SetAsync(string key, string? value, int? userId, CancellationToken ct)
    {
        var result = await repository.SetValueAsync(key, value, userId, ct);
        if (result.IsFailure) return result;
        cache.Remove(CacheKey);
        // B4.1: sin el valor (puede ser la CLABE o la tarjeta, §1.8, o un texto largo): solo la clave y su longitud.
        await events.LogAsync(SettingChangedEvent, "SiteSetting", key, $"Ajuste «{key}» actualizado.", new { key, length = value?.Length ?? 0 }, userId, ct);
        return Result.Success();
    }
}
