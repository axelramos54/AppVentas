using System.ComponentModel.DataAnnotations;

namespace AppVentas.Web.Models.ViewModels;

/// <summary>Formulario de inicio de sesión de administración (provisional, B1.5; el público llega en B4.1).</summary>
public sealed class LoginViewModel
{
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
