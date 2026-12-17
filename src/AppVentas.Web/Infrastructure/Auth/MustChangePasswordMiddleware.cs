namespace AppVentas.Web.Infrastructure.Auth;

/// <summary>
/// Con MustChangePassword (usuario inicial), /dev y /admin solo permiten cambiar la contraseña o salir. F1/B1.5.
/// </summary>
public sealed class MustChangePasswordMiddleware(RequestDelegate next)
{
    public const string ChangePasswordPath = Controllers.AccountController.ChangePasswordPath; // B4.1: /cuenta/contrasena
    public const string LogoutPath = Controllers.AccountController.LogoutPath;

    public Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path;
        var guarded = path.StartsWithSegments("/dev") || path.StartsWithSegments("/admin");
        if (!guarded
            || path.StartsWithSegments(ChangePasswordPath)
            || path.StartsWithSegments(LogoutPath)
            || path.StartsWithSegments("/admin/entrar") // redirige a /cuenta/entrar
            || !context.User.HasClaim(AuthClaims.MustChangePassword, "1"))
        {
            return next(context);
        }

        if (SessionValidator.IsApi(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        context.Response.Redirect($"{ChangePasswordPath}?returnUrl={Uri.EscapeDataString(path + context.Request.QueryString)}");
        return Task.CompletedTask;
    }
}
