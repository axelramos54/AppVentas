using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using AppVentas.Web.Models.ViewModels;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B1.2 · Los checks se descubren y todos pertenecen a un bloque del catálogo.</summary>
public sealed class DevCheckDiscoveryCheck(IServiceProvider services) : IDevCheck
{
    public string Block => "B1.2";
    public string Name => "Descubrimiento de checks";
    public string Description => "Encuentra las implementaciones de IDevCheck y valida que su bloque exista en el catálogo.";

    public Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var types = DevServiceCollectionExtensions.DiscoverCheckTypes(typeof(IDevCheck).Assembly);
        var registered = services.GetServices<IDevCheck>().ToList();
        watch.Stop();

        var unknown = registered.Where(c => !DevCatalog.ContainsBlock(c.Block)).ToList();
        var details = string.Join(Environment.NewLine, registered
            .GroupBy(c => c.Block)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => $"{g.Key}: {g.Count()} · {string.Join(", ", g.Select(c => c.GetType().Name))}"));

        if (registered.Count == 0)
        {
            return Task.FromResult(DevCheckResult.Fail("No se encontró ningún check.", watch.Elapsed));
        }

        if (unknown.Count > 0)
        {
            return Task.FromResult(DevCheckResult.Fail(
                $"Checks con bloque inexistente: {string.Join(", ", unknown.Select(c => $"{c.GetType().Name} ({c.Block})"))}.",
                watch.Elapsed, details));
        }

        if (registered.Count != types.Count)
        {
            return Task.FromResult(DevCheckResult.Warning(
                $"Hay {types.Count} clases de check, pero {registered.Count} registradas en DI.", watch.Elapsed, details));
        }

        return Task.FromResult(DevCheckResult.Ok(
            $"{registered.Count} checks en {registered.Select(c => c.Block).Distinct().Count()} bloques.", watch.Elapsed, details));
    }
}

/// <summary>
/// B1.2 · El endpoint /dev/api/checks?bloque=B1.1 responde 200 con el formato esperado.
/// Hace una petición HTTP real a la propia app (misma dirección que la petición en curso).
/// </summary>
public sealed class DevApiEndpointCheck(IHttpClientFactory httpClientFactory, IHttpContextAccessor httpContextAccessor) : IDevCheck
{
    public const string TargetBlock = "B1.1";

    public string Block => "B1.2";
    public string Name => "Endpoint JSON de checks";
    public string Description => "Llama a GET /dev/api/checks?bloque=B1.1 y valida el JSON.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var request = httpContextAccessor.HttpContext?.Request;
        if (request is null)
        {
            return DevCheckResult.Warning("Sin petición HTTP en curso: no se puede calcular la dirección de la app.", watch.Elapsed);
        }

        var client = httpClientFactory.CreateClient(DevServiceCollectionExtensions.SelfHttpClientName);
        var url = $"{request.Scheme}://{request.Host}{request.PathBase}/dev/api/checks?bloque={TargetBlock}";

        using var response = await client.GetAsync(url, ct);
        if (!response.IsSuccessStatusCode)
        {
            return DevCheckResult.Fail($"GET {url} respondió {(int)response.StatusCode}.", watch.Elapsed);
        }

        var report = await response.Content.ReadFromJsonAsync<DevCheckReportDto>(
            new JsonSerializerOptions(JsonSerializerDefaults.Web), ct);
        watch.Stop();

        if (report is null || report.Bloque != TargetBlock || report.Total == 0 || report.Results.Count != report.Total)
        {
            return DevCheckResult.Fail("El JSON no tiene el formato esperado.", watch.Elapsed);
        }

        if (report.Results.Any(r => r.Block != TargetBlock))
        {
            return DevCheckResult.Fail("El JSON incluye checks de otro bloque.", watch.Elapsed);
        }

        return DevCheckResult.Ok(
            $"200 · {report.Total} checks de {TargetBlock} (ok {report.Ok}, advertencia {report.Warning}, falla {report.Fail}).",
            watch.Elapsed, url);
    }
}
