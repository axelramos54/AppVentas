using AppVentas.Web.Infrastructure;
using AppVentas.Web.Models.Dtos;

namespace AppVentas.Web.Data.Repositories;

/// <summary>Acceso a los SPs del esquema auth. F1/B1.5.</summary>
public interface IAuthRepository
{
    Task<Result<LoginUserDto?>> GetForLoginAsync(string phone, CancellationToken ct);
    Task<Result<FailedLoginDto?>> RegisterFailedLoginAsync(int userId, int maxAttempts, int lockoutMinutes, CancellationToken ct);
    Task<Result<int>> RegisterSuccessfulLoginAsync(int userId, CancellationToken ct);
    Task<Result<SessionStateDto?>> GetSessionStateAsync(int userId, CancellationToken ct);
    Task<Result<IReadOnlyList<string>>> GetPermissionsAsync(int userId, CancellationToken ct);
    Task<Result<IReadOnlyList<RoleDto>>> GetRolesAsync(int userId, CancellationToken ct);
    Task<Result<int>> CreateUserAsync(string phone, string? email, string passwordHash, bool mustChangePassword,
        IEnumerable<string> roleCodes, int? createdBy, CancellationToken ct);
    Task<Result<int>> SetRolesAsync(int userId, IEnumerable<string> roleCodes, int? updatedBy, CancellationToken ct);
    Task<Result<Guid>> UpdatePasswordAsync(int userId, string passwordHash, bool mustChangePassword, bool rotateStamp,
        int? updatedBy, CancellationToken ct);
    Task<Result<int>> CountRealUsersAsync(CancellationToken ct);
    Task<Result<int>> DeleteDevUserAsync(int userId, CancellationToken ct);
    Task<Result<IReadOnlyList<PermissionDto>>> GetAllPermissionsAsync(CancellationToken ct);

    /// <summary>Registro público con el rol Cliente (B4.1). 50004 si el teléfono o el correo ya existen.</summary>
    Task<Result<int>> RegisterCustomerAsync(string phone, string fullName, string? email, string passwordHash, CancellationToken ct);
}

public sealed class AuthRepository(ISqlConnectionFactory connectionFactory)
    : RepositoryBase(connectionFactory), IAuthRepository
{
    public Task<Result<LoginUserDto?>> GetForLoginAsync(string phone, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<LoginUserDto>("auth.usp_Users_GetForLogin", new { Phone = phone }, ct);

    public Task<Result<FailedLoginDto?>> RegisterFailedLoginAsync(int userId, int maxAttempts, int lockoutMinutes, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<FailedLoginDto>("auth.usp_Users_RegisterFailedLogin",
            new { UserId = userId, MaxAttempts = maxAttempts, LockoutMinutes = lockoutMinutes }, ct);

    public Task<Result<int>> RegisterSuccessfulLoginAsync(int userId, CancellationToken ct) =>
        ExecuteAsync("auth.usp_Users_RegisterSuccessfulLogin", new { UserId = userId }, ct);

    public Task<Result<SessionStateDto?>> GetSessionStateAsync(int userId, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<SessionStateDto>("auth.usp_Users_GetSessionState", new { UserId = userId }, ct);

    public Task<Result<IReadOnlyList<string>>> GetPermissionsAsync(int userId, CancellationToken ct) =>
        QueryAsync<string>("auth.usp_Users_GetPermissions", new { UserId = userId }, ct);

    public Task<Result<IReadOnlyList<RoleDto>>> GetRolesAsync(int userId, CancellationToken ct) =>
        QueryAsync<RoleDto>("auth.usp_Users_GetRoles", new { UserId = userId }, ct);

    public Task<Result<int>> CreateUserAsync(string phone, string? email, string passwordHash, bool mustChangePassword,
        IEnumerable<string> roleCodes, int? createdBy, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int>("auth.usp_Users_Create", new
        {
            Phone = phone,
            Email = email,
            PasswordHash = passwordHash,
            MustChangePassword = mustChangePassword,
            RoleCodes = string.Join(',', roleCodes),
            CreatedBy = createdBy,
        }, ct);

    public Task<Result<int>> SetRolesAsync(int userId, IEnumerable<string> roleCodes, int? updatedBy, CancellationToken ct) =>
        ExecuteAsync("auth.usp_Users_SetRoles",
            new { UserId = userId, RoleCodes = string.Join(',', roleCodes), UpdatedBy = updatedBy }, ct);

    public Task<Result<Guid>> UpdatePasswordAsync(int userId, string passwordHash, bool mustChangePassword, bool rotateStamp,
        int? updatedBy, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<Guid>("auth.usp_Users_UpdatePassword", new
        {
            UserId = userId,
            PasswordHash = passwordHash,
            MustChangePassword = mustChangePassword,
            RotateStamp = rotateStamp,
            UpdatedBy = updatedBy,
        }, ct);

    public Task<Result<int>> CountRealUsersAsync(CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int>("auth.usp_Users_CountReal", null, ct);

    public Task<Result<int>> DeleteDevUserAsync(int userId, CancellationToken ct) =>
        ExecuteAsync("auth.usp_Users_DeleteDev", new { UserId = userId }, ct);

    public Task<Result<IReadOnlyList<PermissionDto>>> GetAllPermissionsAsync(CancellationToken ct) =>
        QueryAsync<PermissionDto>("auth.usp_Permissions_GetAll", null, ct);

    public Task<Result<int>> RegisterCustomerAsync(string phone, string fullName, string? email, string passwordHash, CancellationToken ct) =>
        QuerySingleOrDefaultAsync<int>("auth.usp_Users_Register",
            new { Phone = phone, FullName = fullName, Email = email, PasswordHash = passwordHash }, ct);
}
