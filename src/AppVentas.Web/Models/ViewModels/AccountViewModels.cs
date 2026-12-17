using System.ComponentModel.DataAnnotations;

namespace AppVentas.Web.Models.ViewModels;

/// <summary>Inicio de sesión (B1.5; público y único desde B4.1, decisión 2A).</summary>
public sealed class LoginViewModel
{
    /// <summary>«Recordarme» (B4.1, 4A): la sesión dura 30 días aunque se cierre el navegador.</summary>
    [Display(Name = "Recordarme en este dispositivo")]
    public bool RememberMe { get; set; }

    [Display(Name = "Teléfono")]
    [Required(ErrorMessage = "Escribe tu teléfono.")]
    [StringLength(20)]
    public string? Phone { get; set; }

    [Display(Name = "Contraseña")]
    [Required(ErrorMessage = "Escribe tu contraseña.")]
    [StringLength(128)]
    [DataType(DataType.Password)]
    public string? Password { get; set; }

    public string? ReturnUrl { get; set; }
}

/// <summary>
/// Registro de clientes (B4.1): nombre, teléfono, correo opcional (3: sin repetirse), contraseña y aviso de privacidad.
/// Los atributos solo ayudan al navegador; las reglas reales están en RegisterRules (servidor).
/// </summary>
public sealed class RegisterViewModel
{
    [Display(Name = "Nombre")]
    [Required(ErrorMessage = "Escribe tu nombre.")]
    [StringLength(100, ErrorMessage = "Usa como máximo 100 caracteres.")]
    public string? FullName { get; set; }

    [Display(Name = "Teléfono")]
    [Required(ErrorMessage = "Escribe tu teléfono.")]
    [StringLength(20)]
    public string? Phone { get; set; }

    [Display(Name = "Correo (opcional)")]
    [EmailAddress(ErrorMessage = "Escribe un correo válido o déjalo vacío.")]
    [StringLength(256)]
    public string? Email { get; set; }

    [Display(Name = "Contraseña")]
    [Required(ErrorMessage = "Escribe una contraseña.")]
    [StringLength(128)]
    [DataType(DataType.Password)]
    public string? Password { get; set; }

    [Display(Name = "Acepto el aviso de privacidad")]
    public bool AcceptsPrivacy { get; set; }

    public string? ReturnUrl { get; set; }

    public int MinPasswordLength { get; set; }
}

/// <summary>Cambio de contraseña (obligatorio para el usuario inicial).</summary>
public sealed class ChangePasswordViewModel
{
    [Display(Name = "Contraseña actual")]
    [Required(ErrorMessage = "Escribe tu contraseña actual.")]
    [DataType(DataType.Password)]
    public string? CurrentPassword { get; set; }

    [Display(Name = "Nueva contraseña")]
    [Required(ErrorMessage = "Escribe la nueva contraseña.")]
    [DataType(DataType.Password)]
    public string? NewPassword { get; set; }

    [Display(Name = "Confirma la nueva contraseña")]
    [Required(ErrorMessage = "Confirma la nueva contraseña.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Las contraseñas no coinciden.")]
    [DataType(DataType.Password)]
    public string? ConfirmPassword { get; set; }

    public string? ReturnUrl { get; set; }

    public bool IsRequired { get; set; }

    public int MinLength { get; set; }
}
