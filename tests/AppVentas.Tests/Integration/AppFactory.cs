using AppVentas.Web.Infrastructure.DevChecks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AppVentas.Tests.Integration;

/// <summary>
/// Levanta la app en memoria para pruebas de punta a punta (F1/B1.2).
/// Usa AppVentas_Test (appsettings.Test.json) y el entorno indicado (Development por defecto).
/// </summary>
public sealed class AppFactory : WebApplicationFactory<Program>
{
    public string Environment { get; init; } = "Development";

    /// <summary>Valores de configuración que se aplican al final (p. ej., una cadena vacía).</summary>
    public Dictionary<string, string?> Overrides { get; init; } = [];

    /// <summary>
    /// Storage:RootPath de esta instancia (B1.3): una carpeta temporal propia, para que el archivo
    /// alternativo de errores de las pruebas no llegue a src/AppVentas.Web/almacen.
    /// </summary>
    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "AppVentas.Tests", Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(Environment);

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.Test.json"), optional: false);
            config.AddEnvironmentVariables(prefix: "APPVENTAS_");
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["Storage:RootPath"] = StorageRoot });
            config.AddInMemoryCollection(Overrides);
        });

        builder.ConfigureTestServices(services =>
        {
            // El check del endpoint JSON se llama a sí mismo: en pruebas, por el servidor en memoria.
            services.AddHttpClient(DevServiceCollectionExtensions.SelfHttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => Server.CreateHandler());
        });
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        try
        {
            if (Directory.Exists(StorageRoot)) Directory.Delete(StorageRoot, recursive: true);
        }
        catch (IOException)
        {
            // Carpeta temporal: si algo la tiene abierta, se queda en %TEMP%.
        }
    }
}
