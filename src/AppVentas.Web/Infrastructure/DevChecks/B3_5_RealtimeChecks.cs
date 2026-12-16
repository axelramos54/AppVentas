using System.Diagnostics;
using System.Net;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Realtime;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;

namespace AppVentas.Web.Infrastructure.DevChecks;

// F3/B3.5 · Checks de los avisos en tiempo real. Solo leen: se pueden correr en el hosting (A-017).

/// <summary>B3.5 · El hub existe, pide Orders.View y sin sesión responde 401 (no redirige al inicio de sesión).</summary>
public sealed class AdminHubProtectionCheck(
    IHttpClientFactory httpClientFactory,
    IHttpContextAccessor httpContextAccessor,
    IServer server,
    EndpointDataSource endpoints) : IDevCheck
{
    public string Block => "B3.5";
    public string Name => "Hub del panel protegido";
    public string Description => "Revisa que /hubs/admin esté registrado con el permiso Orders.View y que negociar la conexión sin sesión responda 401.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var request = httpContextAccessor.HttpContext?.Request;
        if (request is null) return DevCheckResult.Warning("Sin petición HTTP en curso: no se puede calcular la dirección de la app.", watch.Elapsed);

        var problems = new List<string>();
        var hubEndpoints = endpoints.Endpoints.OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText?.StartsWith(AdminHub.Path.TrimStart('/'), StringComparison.OrdinalIgnoreCase) == true
                        || e.RoutePattern.RawText?.StartsWith(AdminHub.Path, StringComparison.OrdinalIgnoreCase) == true)
            .ToList();
        var policy = PermissionPolicy.PolicyName(Permissions.Orders.View);
        if (hubEndpoints.Count == 0) problems.Add($"No hay endpoints en {AdminHub.Path}.");
        else if (!hubEndpoints.All(e => e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Policy == policy)))
            problems.Add($"Algún endpoint de {AdminHub.Path} no pide {Permissions.Orders.View}.");

        var addresses = server.Features.Get<IServerAddressesFeature>()?.Addresses ?? [];
        var baseUrl = (DevApiEndpointCheck.FindHttpAddress(addresses) ?? $"{request.Scheme}://{request.Host}").TrimEnd('/') + request.PathBase;
        var client = httpClientFactory.CreateClient(DevProtectionCheck.AnonymousClientName); // sin reenvío de sesión
        var url = $"{baseUrl}{AdminHub.Path}/negotiate?negotiateVersion=1";
        var (status, location, finalUrl) = await NegotiateAsync(client, url, ct);
        if (status is null)
        {
            watch.Stop();
            return DevCheckResult.Warning($"No se pudo llamar a {finalUrl}: el certificado HTTPS de desarrollo no es de confianza. Ejecuta «dotnet dev-certs https --trust» o usa el perfil http.", watch.Elapsed);
        }
        if (status != HttpStatusCode.Unauthorized)
            problems.Add($"Sin sesión: negociar → {(int)status} {location}".TrimEnd());
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok($"{AdminHub.Path}: {hubEndpoints.Count} endpoints con {Permissions.Orders.View}; sin sesión → 401.", watch.Elapsed, finalUrl)
            : DevCheckResult.Fail($"{problems.Count} problemas en el hub del panel.", watch.Elapsed, finalUrl + "\n" + string.Join("\n", problems));
    }

    /// <summary>
    /// Negocia sin sesión. Con el perfil https, la dirección HTTP redirige /hubs a HTTPS (307; solo /dev/api se queda en HTTP):
    /// se sigue esa redirección una vez, dentro de la misma app, para medir la respuesta real del hub.
    /// Devuelve null en el estado si el certificado de desarrollo no es de confianza.
    /// </summary>
    public static async Task<(HttpStatusCode? Status, Uri? Location, string Url)> NegotiateAsync(HttpClient client, string url, CancellationToken ct)
    {
        using var first = await client.PostAsync(url, null, ct);
        if (first.StatusCode is not (HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            || first.Headers.Location is not { IsAbsoluteUri: true, Scheme: "https" } secure
            || !string.Equals(secure.Host, new Uri(url).Host, StringComparison.OrdinalIgnoreCase))
        {
            return (first.StatusCode, first.Headers.Location, url);
        }

        try
        {
            using var second = await client.PostAsync(secure, null, ct);
            return (second.StatusCode, second.Headers.Location, secure.ToString());
        }
        catch (HttpRequestException ex) when (ex.InnerException is System.Security.Authentication.AuthenticationException)
        {
            return (null, null, secure.ToString());
        }
    }
}

/// <summary>B3.5 · Los datos del aviso salen de la BD y el texto no lleva datos sensibles.</summary>
public sealed class AdminNoticeCheck(ISalesRepository repository) : IDevCheck
{
    public string Block => "B3.5";
    public string Name => "Contenido de los avisos";
    public string Description => "Lee el contador «Por atender» con sales.usp_Orders_GetNotice, revisa que un pedido inexistente no rompa el aviso y que el texto lleve código, nombre abreviado, total y canal, pero nunca el teléfono. No escribe en la BD.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var problems = new List<string>();

        var badge = await repository.GetNoticeAsync(null, null, ct);
        if (badge.IsFailure) return DevCheckResult.Fail($"sales.usp_Orders_GetNotice falló: {badge.Message}", watch.Elapsed);
        var missing = await repository.GetNoticeAsync(-1, null, ct);
        if (missing.IsFailure || missing.Value.Order is not null) problems.Add("Un pedido inexistente devolvió datos o un error.");
        else if (AdminNotice.From(OrderNoticeKind.OrderChanged, null, missing.Value.Attend, null) is not { Toast: false, Code: null }) problems.Add("Un aviso sin pedido no quedó vacío.");

        var sample = new OrderNoticeDto { Id = 1, Code = "AV-2612-PRB1", CustomerName = "Laura Méndez Ruiz", Total = 287m, Channel = "Web", Status = "PendingPayment", StatusName = "Pendiente de pago" };
        var created = AdminNotice.From(OrderNoticeKind.OrderCreated, sample, 3, null);
        if (created.Message != "Pedido nuevo AV-2612-PRB1 · Laura R. · $287.00 · Sitio") problems.Add($"Texto inesperado: «{created.Message}».");
        if (created.Url != "/admin/pedidos/AV-2612-PRB1" || !created.Toast || created.Attend != 3) problems.Add("Enlace, aviso flotante o contador incorrectos.");
        var changed = AdminNotice.From(OrderNoticeKind.OrderChanged, sample, 3, 7);
        if (changed.Toast || changed.Message is not null) problems.Add("Un cambio de otro administrador mostró un aviso flotante (6A).");
        watch.Stop();

        return problems.Count == 0
            ? DevCheckResult.Ok($"«Por atender»: {badge.Value.Attend}. Textos y datos del aviso correctos.", watch.Elapsed, created.Message)
            : DevCheckResult.Fail($"{problems.Count} problemas en los avisos.", watch.Elapsed, string.Join("\n", problems));
    }
}
