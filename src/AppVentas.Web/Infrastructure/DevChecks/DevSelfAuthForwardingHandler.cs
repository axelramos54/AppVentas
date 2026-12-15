using AppVentas.Web.Infrastructure.Auth;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>
/// Los checks que se llaman a sí mismos por HTTP (B1.2 «Endpoint JSON de checks», B1.4 «Layout y script de tema»)
/// reenvían la sesión de quien los ejecuta: la cookie y, si vino, la clave X-Dev-Key. Así siguen funcionando con
/// /dev protegido por Dev.Access (B1.5) sin credenciales propias.
/// </summary>
public sealed class DevSelfAuthForwardingHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var incoming = accessor.HttpContext?.Request;
        if (incoming is not null)
        {
            if (incoming.Headers.TryGetValue("Cookie", out var cookie) && !request.Headers.Contains("Cookie"))
            {
                request.Headers.TryAddWithoutValidation("Cookie", cookie.ToString());
            }

            if (incoming.Headers.TryGetValue(DevApiKeyAuthentication.HeaderName, out var key))
            {
                request.Headers.TryAddWithoutValidation(DevApiKeyAuthentication.HeaderName, key.ToString());
            }
        }

        return base.SendAsync(request, cancellationToken);
    }
}
