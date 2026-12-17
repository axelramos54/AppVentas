using System.Security.Claims;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Controllers;

/// <summary>
/// Cuenta (F1/B1.5; pública desde F4/B4.1, decisión 2A): un solo inicio de sesión para clientes y equipo en /cuenta/entrar,
/// registro de clientes, salir y cambio de contraseña. Las rutas viejas de /admin redirigen aquí.
/// </summary>
[Route("cuenta")]
public sealed class AccountController(
    IAccountService accounts,
    PasswordPolicy policy,
    IEventLogger events,
    ICartService carts,
    IOptions<AuthOptions> authOptions) : Controller
{
    public const string LoginPath = "/cuenta/entrar";
    public const string RegisterPath = "/cuenta/registro";
    public const string LogoutPath = "/cuenta/salir";
    public const string ChangePasswordPath = "/cuenta/contrasena";

    [HttpGet("entrar")]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect(SafeReturnUrl(returnUrl));
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl, RememberMe = true });
    }

    [HttpPost("entrar")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(AuthServiceCollectionExtensions.LoginRateLimitPolicy)]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await accounts.LoginAsync(model.Phone, model.Password, ct);
        switch (result.Status)
        {
            case LoginStatus.InvalidPhone:
                ModelState.AddModelError(nameof(model.Phone), "Escribe un teléfono de 10 dígitos.");
                return View(model);
            case LoginStatus.InvalidCredentials:
                ModelState.AddModelError(string.Empty, AccountService.GenericLoginError);
                return View(Cleared(model));
            case LoginStatus.Unavailable:
                ModelState.AddModelError(string.Empty, "No pudimos iniciar sesión en este momento. Intenta de nuevo en un rato.");
                return View(Cleared(model));
        }

        await SignInAsync(result.Principal!, model.RememberMe, ct);

        if (result.MustChangePassword)
        {
            return RedirectToAction(nameof(ChangePassword), new { returnUrl = model.ReturnUrl });
        }

        return LocalRedirect(SafeReturnUrl(model.ReturnUrl, result.Principal));
    }

    [HttpGet("registro")]
    [AllowAnonymous]
    public IActionResult Register(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect(SafeReturnUrl(returnUrl));
        }

        return View(new RegisterViewModel { ReturnUrl = returnUrl, MinPasswordLength = policy.MinLength });
    }

    [HttpPost("registro")]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [EnableRateLimiting(AuthServiceCollectionExtensions.LoginRateLimitPolicy)]
    public async Task<IActionResult> Register(RegisterViewModel model, CancellationToken ct)
    {
        model.MinPasswordLength = policy.MinLength;
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect(SafeReturnUrl(model.ReturnUrl));
        }

        // El servidor valida todo (los atributos del modelo solo ayudan al navegador).
        var result = await accounts.RegisterAsync(
            new RegisterInput(model.FullName, model.Phone, model.Email, model.Password, model.AcceptsPrivacy), ct);
        if (!result.Succeeded)
        {
            ModelState.Clear();
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(FieldName(error.Field), error.Message);
            }

            if (result.UserId is not null)
            {
                // La cuenta se creó pero la sesión no: se manda a entrar con su teléfono.
                TempData["av-toast"] = "Tu cuenta quedó creada. Inicia sesión.";
                return Redirect($"{LoginPath}?returnUrl={Uri.EscapeDataString(model.ReturnUrl ?? "")}");
            }

            model.Password = null;
            return View(model);
        }

        await SignInAsync(result.Principal!, rememberMe: true, ct);
        TempData["av-toast"] = "Tu cuenta está lista";
        return LocalRedirect(SafeReturnUrl(model.ReturnUrl, result.Principal));
    }

    [HttpPost("salir")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var userId = AuthClaims.UserIdOf(User);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (userId is not null)
        {
            await events.LogAsync(AuthEvents.Logout, "User", userId.ToString(), "Cierre de sesión.", userId: userId);
        }

        return LocalRedirect("/");
    }

    [HttpGet("contrasena")]
    [Authorize]
    public IActionResult ChangePassword(string? returnUrl) => View(NewChangeModel(returnUrl));

    [HttpPost("contrasena")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model, CancellationToken ct)
    {
        var view = NewChangeModel(model.ReturnUrl);
        if (!ModelState.IsValid)
        {
            return View(view);
        }

        var result = await accounts.ChangePasswordAsync(User, model.CurrentPassword, model.NewPassword, ct);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(error.Contains("actual", StringComparison.Ordinal) ? nameof(model.CurrentPassword) : nameof(model.NewPassword), error);
            }

            return View(view);
        }

        // El SecurityStamp cambió: se renueva la cookie de esta sesión (conserva «Recordarme»); las demás se cierran al revalidar.
        var current = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, result.Principal!,
            SessionProperties(current.Properties?.IsPersistent == true));
        TempData["av-toast"] = "Contraseña actualizada";
        return LocalRedirect(SafeReturnUrl(model.ReturnUrl, result.Principal));
    }

    /// <summary>Rutas de B1.5: los enlaces y marcadores viejos llegan al lugar nuevo (decisión 2A).</summary>
    [HttpGet("/admin/entrar")]
    [AllowAnonymous]
    public IActionResult LegacyLogin() => Redirect(LoginPath + Request.QueryString);

    [HttpGet("/admin/contrasena")]
    [AllowAnonymous]
    public IActionResult LegacyChangePassword() => Redirect(ChangePasswordPath + Request.QueryString);

    /// <summary>
    /// Inicia la sesión. «Recordarme» (4A): cookie persistente por <see cref="AuthOptions.RememberMeDays"/> días, deslizante;
    /// sin él, la sesión termina al cerrar el navegador. Después suma el carrito de invitado al de la cuenta (B3.2 6A, T4.1.4).
    /// </summary>
    private async Task SignInAsync(ClaimsPrincipal principal, bool rememberMe, CancellationToken ct)
    {
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal, SessionProperties(rememberMe));

        if (CartIdentity.GuestId(HttpContext) is { } guest && AuthClaims.UserIdOf(principal) is { } signedIn)
        {
            await carts.MergeAsync(guest, signedIn, ct);
            CartIdentity.Forget(HttpContext);
        }
    }

    private AuthenticationProperties SessionProperties(bool rememberMe) => rememberMe
        ? new AuthenticationProperties
        {
            IsPersistent = true,
            AllowRefresh = true,
            ExpiresUtc = DateTimeOffset.UtcNow.AddDays(Math.Max(1, authOptions.Value.RememberMeDays)),
        }
        : new AuthenticationProperties { IsPersistent = false, AllowRefresh = true };

    private static string FieldName(RegisterField field) => field switch
    {
        RegisterField.FullName => nameof(RegisterViewModel.FullName),
        RegisterField.Phone => nameof(RegisterViewModel.Phone),
        RegisterField.Email => nameof(RegisterViewModel.Email),
        RegisterField.Password => nameof(RegisterViewModel.Password),
        RegisterField.AcceptsPrivacy => nameof(RegisterViewModel.AcceptsPrivacy),
        _ => string.Empty,
    };

    private ChangePasswordViewModel NewChangeModel(string? returnUrl) => new()
    {
        ReturnUrl = returnUrl,
        IsRequired = User.HasClaim(AuthClaims.MustChangePassword, "1"),
        MinLength = policy.MinLength,
    };

    private static LoginViewModel Cleared(LoginViewModel model) =>
        new() { Phone = model.Phone, ReturnUrl = model.ReturnUrl, RememberMe = model.RememberMe };

    /// <summary>
    /// Solo URLs locales (evita redirecciones abiertas) y nunca de vuelta a entrar o registrarse. Por defecto (B1.6 4A):
    /// /admin con Admin.Access; si solo tiene Dev.Access, /dev; un cliente, el inicio.
    /// </summary>
    private string SafeReturnUrl(string? returnUrl, ClaimsPrincipal? user = null)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            && !returnUrl.StartsWith(LoginPath, StringComparison.OrdinalIgnoreCase)
            && !returnUrl.StartsWith(RegisterPath, StringComparison.OrdinalIgnoreCase)
            && !returnUrl.StartsWith("/admin/entrar", StringComparison.OrdinalIgnoreCase))
        {
            return returnUrl;
        }

        var who = user ?? User;
        if (who.HasClaim(AuthClaims.Permission, Permissions.Admin.Access)) return "/admin";
        return who.HasClaim(AuthClaims.Permission, Permissions.Dev.Access) ? "/dev" : "/";
    }
}
