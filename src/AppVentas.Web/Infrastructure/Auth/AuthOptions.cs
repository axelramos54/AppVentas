namespace AppVentas.Web.Infrastructure.Auth;

/// <summary>Configuración de autenticación (sección "Auth"). F1/B1.5.</summary>
public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    /// <summary>Intentos fallidos antes de bloquear.</summary>
    public int MaxFailedAttempts { get; set; } = 5;

    /// <summary>Minutos de bloqueo.</summary>
    public int LockoutMinutes { get; set; } = 15;

    /// <summary>Duración de la sesión (deslizante, decisión 4A).</summary>
    public int SessionHours { get; set; } = 8;

    /// <summary>Días que dura la sesión con «Recordarme» (B4.1, decisión 4A). Deslizante: se renueva al usar el sitio.</summary>
    public int RememberMeDays { get; set; } = 30;

    /// <summary>Cada cuántos minutos se revalida la sesión contra la BD (decisión 7A). 0 = en cada petición.</summary>
    public int SessionValidationMinutes { get; set; } = 5;

    /// <summary>Intentos de inicio de sesión por minuto y por IP.</summary>
    public int LoginRateLimitPerMinute { get; set; } = 10;

    /// <summary>Longitud mínima de contraseña (decisión 5A).</summary>
    public int MinPasswordLength { get; set; } = 10;
}

/// <summary>Usuario inicial (sección "Seed", solo en user-secrets / configuración del host). Decisión 6A.</summary>
public sealed class SeedOptions
{
    public const string SectionName = "Seed";

    public string? AdminPhone { get; set; }
    public string? AdminPassword { get; set; }
}
