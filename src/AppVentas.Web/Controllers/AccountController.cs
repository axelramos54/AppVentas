using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Sales;
using AppVentas.Web.Models.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace AppVentas.Web.Controllers;

/// <summary>
/// Inicio y cierre de sesión y cambio de contraseña de administración (F1/B1.5, provisional hasta B1.6/B4.1).
/// </summary>
[Route("admin")]
public sealed class AccountController(IAccountService accounts, PasswordPolicy policy, IEventLogger events, ICartService carts) : Controller
{
    [HttpGet("entrar")]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect(SafeReturnUrl(returnUrl));
        }

        return View(new LoginViewModel { ReturnUrl = returnUrl });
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

        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, result.Principal!,
            new AuthenticationProperties { IsPersistent = false, AllowRefresh = true }); // decisión 4A: sin «Recordarme»

        // B3.2 (6A): el carrito de invitado se suma al de la cuenta; la cookie del invitado ya no hace falta.
        if (CartIdentity.GuestId(HttpContext) is { } guest && AuthClaims.UserIdOf(result.Principal) is { } signedIn)
        {
            await carts.MergeAsync(guest, signedIn, ct);
            CartIdentity.Forget(HttpContext);
        }

        if (result.MustChangePassword)
        {
            return RedirectToAction(nameof(ChangePassword), new { returnUrl = model.ReturnUrl });
        }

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

        // El SecurityStamp cambió: se renueva la cookie de esta sesión; las demás se cierran al revalidar.
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, result.Principal!,
            new AuthenticationProperties { IsPersistent = false, AllowRefresh = true });
        TempData["av-toast"] = "Contraseña actualizada";
        return LocalRedirect(SafeReturnUrl(model.ReturnUrl, result.Principal));
    }

    private ChangePasswordViewModel NewChangeModel(string? returnUrl) => new()
    {
        ReturnUrl = returnUrl,
        IsRequired = User.HasClaim(AuthClaims.MustChangePassword, "1"),
        MinLength = policy.MinLength,
    };

    private static LoginViewModel Cleared(LoginViewModel model) => new() { Phone = model.Phone, ReturnUrl = model.ReturnUrl };

    /// <summary>
    /// Solo URLs locales (evita redirecciones abiertas). Por defecto (B1.6, decisión 4A): /admin con Admin.Access;
    /// si solo tiene Dev.Access, /dev; si no, el inicio.
    /// </summary>
    private string SafeReturnUrl(string? returnUrl, System.Security.Claims.ClaimsPrincipal? user = null)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) && !returnUrl.StartsWith("/admin/entrar", StringComparison.OrdinalIgnoreCase))
        {
            return returnUrl;
        }

        var who = user ?? User;
        if (who.HasClaim(AuthClaims.Permission, Permissions.Admin.Access)) return "/admin";
        return who.HasClaim(AuthClaims.Permission, Permissions.Dev.Access) ? "/dev" : "/";
    }
}
