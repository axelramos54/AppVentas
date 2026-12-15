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

/// <summary>
/// Inicio de sesión, bloqueo, cambio de contraseña y armado de la sesión (claims). F1/B1.5.
/// Mismo resultado para teléfono inexistente, cuenta inactiva, bloqueada o contraseña errónea (sin enumeración).
/// </summary>
public interface IAccountService
{
    Task<LoginResult> LoginAsync(string? phone, string? password, CancellationToken ct);
    Task<ChangePasswordResult> ChangePasswordAsync(ClaimsPrincipal user, string? current, string? newPassword, CancellationToken ct);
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
