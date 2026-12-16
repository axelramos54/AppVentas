using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;

namespace AppVentas.Web.Infrastructure.Sales;

/// <summary>
/// Cifra las claves entregadas antes de guardarlas y las descifra solo al mostrarlas (decisión 6A).
/// Usa ASP.NET Core Data Protection con un propósito propio; las llaves viven en {Storage:RootPath}/llaves.
/// </summary>
public interface IDeliveryProtector
{
    string Protect(string plainText);

    /// <summary>Texto original, o null si no se puede descifrar (llaves perdidas o valor alterado).</summary>
    string? Unprotect(string protectedText);
}

public sealed class DeliveryProtector(IDataProtectionProvider provider) : IDeliveryProtector
{
    public const string Purpose = "AppVentas.Sales.DeliveryKey.v1";

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    public string Protect(string plainText) => _protector.Protect(plainText);

    public string? Unprotect(string protectedText)
    {
        try
        {
            return _protector.Unprotect(protectedText);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}

/// <summary>Registro de Data Protection con llaves persistentes (6A): sobreviven a reinicios, igual que las sesiones.</summary>
public static class DataProtectionSetup
{
    public const string ApplicationName = "AppVentas";
    public const string KeysFolder = "llaves";

    /// <summary>Carpeta absoluta de las llaves: {ContentRoot}/{Storage:RootPath}/llaves (fuera de wwwroot y del repositorio).</summary>
    public static string KeysPath(IConfiguration configuration, IWebHostEnvironment environment) =>
        Path.GetFullPath(Path.Combine(environment.ContentRootPath, configuration["Storage:RootPath"] ?? "almacen", KeysFolder));

    public static IServiceCollection AddAppDataProtection(this IServiceCollection services, IConfiguration configuration, IWebHostEnvironment environment)
    {
        services.AddDataProtection().SetApplicationName(ApplicationName);
        // La carpeta se resuelve con la configuración final (no la del arranque), igual que Storage:RootPath en el resto de la app.
        services.AddOptions<KeyManagementOptions>().Configure<IConfiguration, IWebHostEnvironment, ILoggerFactory>((options, config, env, loggers) =>
        {
            var path = KeysPath(config, env);
            Directory.CreateDirectory(path);
            options.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(path), loggers);
        });
        services.AddSingleton<IDeliveryProtector, DeliveryProtector>();
        return services;
    }
}
