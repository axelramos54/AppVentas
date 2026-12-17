using System.Globalization;
using System.Security.Claims;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.Auth;

/// <summary>Usuario para PasswordHasher&lt;T&gt; (el hasher no usa sus datos). F1/B1.5.</summary>
public sealed class AppUser
{
    public static readonly AppUser Instance = new();
}

/// <summary>Claims propios de la sesión.</summary>
public static class AuthClaims
{
    public const string Permission = "av:perm";
    public const string SecurityStamp = "av:stamp";
    public const string ValidatedAt = "av:validated";
    public const string MustChangePassword = "av:mcp";

    /// <summary>Nombre corto para el menú de la cuenta (B4.1): la primera palabra de FullName; null si no tiene.</summary>
    public static string? DisplayNameOf(ClaimsPrincipal? user) =>
        user?.FindFirstValue(ClaimTypes.GivenName) is { Length: > 0 } full ? full.Split(' ')[0] : null;

    public static int? UserIdOf(ClaimsPrincipal? user) =>
        int.TryParse(user?.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
}

/// <summary>Tipos de evento de seguridad en logs.EventLogs (T1.5.7). Nunca se guardan contraseñas.</summary>
public static class AuthEvents
{
    public const string LoginSucceeded = "Auth.LoginSucceeded";
    public const string LoginFailed = "Auth.LoginFailed";
    public const string LockedOut = "Auth.LockedOut";
    public const string Logout = "Auth.Logout";
    public const string PasswordChanged = "Auth.PasswordChanged";
    public const string SessionRevoked = "Auth.SessionRevoked";
    public const string InitialAdminCreated = "Auth.InitialAdminCreated";
    public const string Registered = "Auth.Registered"; // B4.1
}

public enum LoginStatus
{
    Success,
    InvalidPhone,
    InvalidCredentials,
    Unavailable,
}

public sealed record LoginResult(LoginStatus Status, ClaimsPrincipal? Principal = null, bool MustChangePassword = false)
{
    public bool Succeeded => Status == LoginStatus.Success;
}

public sealed record ChangePasswordResult(bool Succeeded, IReadOnlyList<string> Errors, ClaimsPrincipal? Principal = null);

/// <summary>Datos del registro público (B4.1). Los textos llegan tal cual del formulario; el servicio los normaliza.</summary>
public sealed record RegisterInput(string? FullName, string? Phone, string? Email, string? Password, bool AcceptsPrivacy);

/// <summary>Campos del registro, para ligar cada error a su control.</summary>
public enum RegisterField
{
    General,
    FullName,
    Phone,
    Email,
    Password,
    AcceptsPrivacy,
}

public sealed record RegisterError(RegisterField Field, string Message);

public sealed record RegisterResult(IReadOnlyList<RegisterError> Errors, ClaimsPrincipal? Principal = null, int? UserId = null)
{
    public bool Succeeded => Errors.Count == 0 && Principal is not null;
}

/// <summary>Reglas del registro (B4.1) que no dependen de la BD. Públicas para las pruebas y el check.</summary>
public static class RegisterRules
{
    public const int NameMinLength = 2;
    public const int NameMaxLength = 100;
    public const int EmailMaxLength = 256;

    /// <summary>Nombre sin espacios repetidos ni en los extremos; null si queda vacío.</summary>
    public static string? NormalizeName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return null;
        return string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Correo en minúsculas y sin espacios en los extremos; null si está vacío (es opcional, decisión 3).</summary>
    public static string? NormalizeEmail(string? email) =>
        string.IsNullOrWhiteSpace(email) ? null : email.Trim().ToLowerInvariant();

    public static bool IsValidEmail(string email) =>
        email.Length <= EmailMaxLength
        && new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email)
        && email.IndexOf('@') is > 0 and var at
        && email.IndexOf('.', at) > at + 1
        && !email.EndsWith('.');

    /// <summary>Errores de formato en español (vacío si todo está bien). No revisa duplicados (eso lo hace la BD).</summary>
    public static IReadOnlyList<RegisterError> Validate(RegisterInput input, PasswordPolicy policy, bool allowDevData = false)
    {
        var errors = new List<RegisterError>();
        var name = NormalizeName(input.FullName);
        if (name is null) errors.Add(new(RegisterField.FullName, "Escribe tu nombre."));
        else if (name.Length < NameMinLength) errors.Add(new(RegisterField.FullName, "Escribe tu nombre completo."));
        else if (name.Length > NameMaxLength) errors.Add(new(RegisterField.FullName, $"Usa como máximo {NameMaxLength} caracteres."));
        else if (!allowDevData && name.StartsWith(Logging.DevData.Prefix, StringComparison.Ordinal)) errors.Add(new(RegisterField.FullName, "Ese nombre no está permitido."));

        if (string.IsNullOrWhiteSpace(input.Phone)) errors.Add(new(RegisterField.Phone, "Escribe tu teléfono."));
        else if (!PhoneNumber.TryNormalize(input.Phone, out _)) errors.Add(new(RegisterField.Phone, "Escribe un teléfono de 10 dígitos."));

        var email = NormalizeEmail(input.Email);
        if (email is not null && !IsValidEmail(email)) errors.Add(new(RegisterField.Email, "Escribe un correo válido o déjalo vacío."));
        else if (!allowDevData && email?.StartsWith(Logging.DevData.Prefix, StringComparison.Ordinal) == true) errors.Add(new(RegisterField.Email, "Ese correo no está permitido."));

        PhoneNumber.TryNormalize(input.Phone, out var e164);
        errors.AddRange(policy.Validate(input.Password, e164).Select(m => new RegisterError(RegisterField.Password, m)));

        if (!input.AcceptsPrivacy) errors.Add(new(RegisterField.AcceptsPrivacy, "Para crear tu cuenta, acepta el aviso de privacidad."));
        return errors;
    }
}

/// <summary>
/// Inicio de sesión, bloqueo, cambio de contraseña y armado de la sesión (claims). F1/B1.5.
/// Mismo resultado para teléfono inexistente, cuenta inactiva, bloqueada o contraseña errónea (sin enumeración).
/// </summary>
public interface IAccountService
{
    Task<LoginResult> LoginAsync(string? phone, string? password, CancellationToken ct);
    Task<ChangePasswordResult> ChangePasswordAsync(ClaimsPrincipal user, string? current, string? newPassword, CancellationToken ct);

    /// <summary>Registro público de clientes (B4.1): valida, crea la cuenta con el rol Cliente y arma la sesión.</summary>
    /// <param name="devData">Solo los checks de /dev: permite nombre y correo con el prefijo __dev__ (para poder limpiarlos).</param>
    Task<RegisterResult> RegisterAsync(RegisterInput input, CancellationToken ct, bool devData = false);
    Task<Result<int>> CreateUserAsync(string phone, string? email, string password, bool mustChangePassword,
        IEnumerable<string> roleCodes, int? createdBy, CancellationToken ct);

    /// <summary>Arma la sesión con los permisos y roles vigentes en la BD. Null si el usuario no existe.</summary>
    Task<ClaimsPrincipal?> BuildPrincipalAsync(int userId, CancellationToken ct);

    string HashPassword(string password);
    bool VerifyPassword(string hash, string password);
}

public sealed class AccountService(
    IAuthRepository repository,
    IPasswordHasher<AppUser> hasher,
    PasswordPolicy policy,
    IEventLogger events,
    IOptions<AuthOptions> options,
    TimeProvider time) : IAccountService
{
    public const string GenericLoginError =
        "El teléfono o la contraseña no son correctos. Después de varios intentos, el acceso se bloquea unos minutos.";

    // Hash ficticio para verificar aunque el teléfono no exista: mismo costo de tiempo (sin enumeración).
    private static readonly Lazy<string> DummyHash = new(() =>
        new PasswordHasher<AppUser>().HashPassword(AppUser.Instance, Guid.NewGuid().ToString("N")));

    public async Task<LoginResult> LoginAsync(string? phone, string? password, CancellationToken ct)
    {
        if (!PhoneNumber.TryNormalize(phone, out var e164))
        {
            return new LoginResult(LoginStatus.InvalidPhone);
        }

        password ??= "";
        var found = await repository.GetForLoginAsync(e164, ct);
        if (found.IsFailure)
        {
            return new LoginResult(LoginStatus.Unavailable);
        }

        var user = found.Value;
        if (user is null || !user.IsActive)
        {
            hasher.VerifyHashedPassword(AppUser.Instance, DummyHash.Value, password);
            await LogAsync(user, AuthEvents.LoginFailed, user is null ? "Teléfono no registrado." : "Cuenta inactiva.",
                new { phone = PhoneNumber.Mask(e164), reason = user is null ? "unknown" : "inactive" }, ct);
            return new LoginResult(LoginStatus.InvalidCredentials);
        }

        var verification = hasher.VerifyHashedPassword(AppUser.Instance, user.PasswordHash, password);

        if (IsLocked(user.LockoutEnd))
        {
            await LogAsync(user, AuthEvents.LoginFailed, "Cuenta bloqueada temporalmente.",
                new { phone = PhoneNumber.Mask(e164), reason = "locked", lockoutEnd = user.LockoutEnd }, ct);
            return new LoginResult(LoginStatus.InvalidCredentials);
        }

        if (verification == PasswordVerificationResult.Failed)
        {
            var failed = await repository.RegisterFailedLoginAsync(user.Id, options.Value.MaxFailedAttempts, options.Value.LockoutMinutes, ct);
            var lockedNow = failed.IsSuccess && failed.Value is { } f && IsLocked(f.LockoutEnd);
            await LogAsync(user, lockedNow ? AuthEvents.LockedOut : AuthEvents.LoginFailed,
                lockedNow ? $"Bloqueada {options.Value.LockoutMinutes} minutos tras {options.Value.MaxFailedAttempts} intentos." : "Contraseña incorrecta.",
                new { phone = PhoneNumber.Mask(e164), reason = "password", attempts = failed.IsSuccess ? failed.Value?.FailedAttempts : null }, ct);
            return new LoginResult(LoginStatus.InvalidCredentials);
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
        {
            await repository.UpdatePasswordAsync(user.Id, hasher.HashPassword(AppUser.Instance, password),
                user.MustChangePassword, rotateStamp: false, user.Id, ct);
        }

        await repository.RegisterSuccessfulLoginAsync(user.Id, ct);
        var principal = await BuildPrincipalAsync(user.Id, ct);
        if (principal is null)
        {
            return new LoginResult(LoginStatus.Unavailable);
        }

        await LogAsync(user, AuthEvents.LoginSucceeded, "Inicio de sesión.", new { phone = PhoneNumber.Mask(e164) }, ct);
        return new LoginResult(LoginStatus.Success, principal, user.MustChangePassword);
    }

    public async Task<ChangePasswordResult> ChangePasswordAsync(ClaimsPrincipal user, string? current, string? newPassword, CancellationToken ct)
    {
        if (AuthClaims.UserIdOf(user) is not { } userId)
        {
            return new ChangePasswordResult(false, ["Inicia sesión de nuevo."]);
        }

        var phone = user.FindFirstValue(ClaimTypes.Name);
        var found = await repository.GetForLoginAsync(phone ?? "", ct);
        if (found.IsFailure || found.Value is not { } row || row.Id != userId)
        {
            return new ChangePasswordResult(false, ["No pudimos cambiar la contraseña. Intenta de nuevo."]);
        }

        if (hasher.VerifyHashedPassword(AppUser.Instance, row.PasswordHash, current ?? "") == PasswordVerificationResult.Failed)
        {
            return new ChangePasswordResult(false, ["La contraseña actual no es correcta."]);
        }

        var errors = policy.Validate(newPassword, row.Phone).ToList();
        if (errors.Count == 0 && newPassword == current)
        {
            errors.Add("La nueva contraseña debe ser distinta de la actual.");
        }

        if (errors.Count > 0)
        {
            return new ChangePasswordResult(false, errors);
        }

        var updated = await repository.UpdatePasswordAsync(userId, hasher.HashPassword(AppUser.Instance, newPassword!),
            mustChangePassword: false, rotateStamp: true, userId, ct);
        if (updated.IsFailure)
        {
            return new ChangePasswordResult(false, ["No pudimos cambiar la contraseña. Intenta de nuevo."]);
        }

        await LogAsync(row, AuthEvents.PasswordChanged, "Cambio de contraseña.", new { phone = PhoneNumber.Mask(row.Phone) }, ct);
        return new ChangePasswordResult(true, [], await BuildPrincipalAsync(userId, ct));
    }

    public async Task<RegisterResult> RegisterAsync(RegisterInput input, CancellationToken ct, bool devData = false)
    {
        var errors = RegisterRules.Validate(input, policy, devData);
        if (errors.Count > 0)
        {
            return new RegisterResult(errors);
        }

        PhoneNumber.TryNormalize(input.Phone, out var phone);
        var name = RegisterRules.NormalizeName(input.FullName)!;
        var email = RegisterRules.NormalizeEmail(input.Email);
        var created = await repository.RegisterCustomerAsync(phone, name, email, hasher.HashPassword(AppUser.Instance, input.Password!), ct);
        if (created.IsFailure)
        {
            // 50004: el mensaje del THROW dice si se repite el teléfono o el correo (decisión 3: correo opcional, sin repetirse).
            RegisterError error = created.Code == BusinessErrorCode.Conflict
                ? created.Detail?.Contains("correo", StringComparison.OrdinalIgnoreCase) == true
                    ? new(RegisterField.Email, "Ese correo ya está en otra cuenta. Usa otro o déjalo vacío.")
                    : new(RegisterField.Phone, "Ya existe una cuenta con ese teléfono. Inicia sesión.")
                : new(RegisterField.General, "No pudimos crear tu cuenta en este momento. Intenta de nuevo en un rato.");
            return new RegisterResult([error]);
        }

        var userId = created.Value;
        await events.LogAsync(devData ? Logging.DevData.Prefix + AuthEvents.Registered : AuthEvents.Registered, "User", userId.ToString(CultureInfo.InvariantCulture), "Registro de cliente.",
            new { phone = PhoneNumber.Mask(phone), withEmail = email is not null }, userId, ct);
        await repository.RegisterSuccessfulLoginAsync(userId, ct);
        var principal = await BuildPrincipalAsync(userId, ct);
        return principal is null
            ? new RegisterResult([new(RegisterField.General, "Tu cuenta quedó creada, pero no pudimos iniciar sesión. Entra con tu teléfono y contraseña.")], UserId: userId)
            : new RegisterResult([], principal, userId);
    }

    public Task<Result<int>> CreateUserAsync(string phone, string? email, string password, bool mustChangePassword,
        IEnumerable<string> roleCodes, int? createdBy, CancellationToken ct) =>
        repository.CreateUserAsync(phone, email, hasher.HashPassword(AppUser.Instance, password), mustChangePassword, roleCodes, createdBy, ct);

    public async Task<ClaimsPrincipal?> BuildPrincipalAsync(int userId, CancellationToken ct)
    {
        var state = await repository.GetSessionStateAsync(userId, ct);
        if (state.IsFailure || state.Value is not { IsActive: true } s)
        {
            return null;
        }

        var permissions = await repository.GetPermissionsAsync(userId, ct);
        var roles = await repository.GetRolesAsync(userId, ct);
        if (permissions.IsFailure || roles.IsFailure)
        {
            return null;
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, s.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, s.Phone),
            new(AuthClaims.SecurityStamp, s.SecurityStamp.ToString("N")),
            new(AuthClaims.ValidatedAt, time.GetUtcNow().UtcTicks.ToString(CultureInfo.InvariantCulture)),
        };
        if (!string.IsNullOrWhiteSpace(s.FullName))
        {
            claims.Add(new Claim(ClaimTypes.GivenName, s.FullName));
        }

        if (s.MustChangePassword)
        {
            claims.Add(new Claim(AuthClaims.MustChangePassword, "1"));
        }

        claims.AddRange(roles.Value.Select(r => new Claim(ClaimTypes.Role, r.Code)));
        claims.AddRange(permissions.Value.Select(p => new Claim(AuthClaims.Permission, p)));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme, ClaimTypes.Name, ClaimTypes.Role));
    }

    public string HashPassword(string password) => hasher.HashPassword(AppUser.Instance, password);

    public bool VerifyPassword(string hash, string password) =>
        hasher.VerifyHashedPassword(AppUser.Instance, hash, password) != PasswordVerificationResult.Failed;

    private bool IsLocked(DateTime? lockoutEnd) =>
        lockoutEnd is { } end && DateTime.SpecifyKind(end, DateTimeKind.Utc) > time.GetUtcNow().UtcDateTime;

    /// <summary>Los usuarios de prueba (__dev__) registran sus eventos con prefijo __dev__ para que se limpien.</summary>
    private Task LogAsync(LoginUserDto? user, string eventType, string description, object data, CancellationToken ct)
    {
        var isDev = user?.Email?.StartsWith(DevData.Prefix, StringComparison.Ordinal) == true;
        return events.LogAsync(isDev ? DevData.Prefix + eventType : eventType, "User", user?.Id.ToString(CultureInfo.InvariantCulture),
            description, data, user?.Id, ct);
    }
}
