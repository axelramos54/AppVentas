namespace AppVentas.Web.Models.Dtos;

/// <summary>Fila de auth.usp_Users_GetForLogin. F1/B1.5.</summary>
public sealed class LoginUserDto
{
    public int Id { get; init; }
    public string Phone { get; init; } = "";
    public string? Email { get; init; }
    public string PasswordHash { get; init; } = "";
    public Guid SecurityStamp { get; init; }
    public int FailedAttempts { get; init; }
    public DateTime? LockoutEnd { get; init; }
    public bool MustChangePassword { get; init; }
    public bool IsActive { get; init; }
}

/// <summary>Fila de auth.usp_Users_RegisterFailedLogin.</summary>
public sealed class FailedLoginDto
{
    public int FailedAttempts { get; init; }
    public DateTime? LockoutEnd { get; init; }
}

/// <summary>Fila de auth.usp_Users_GetSessionState.</summary>
public sealed class SessionStateDto
{
    public int Id { get; init; }
    public string Phone { get; init; } = "";
    public Guid SecurityStamp { get; init; }
    public bool IsActive { get; init; }
    public DateTime? LockoutEnd { get; init; }
    public bool MustChangePassword { get; init; }

    /// <summary>Nombre del cliente (B4.1). Null en cuentas creadas antes o por el sistema.</summary>
    public string? FullName { get; init; }
}

public sealed class RoleDto
{
    public string Code { get; init; } = "";
    public string Name { get; init; } = "";
}

public sealed class PermissionDto
{
    public int Id { get; init; }
    public string Code { get; init; } = "";
    public string Description { get; init; } = "";
    public string Module { get; init; } = "";
}
