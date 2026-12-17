using System.Diagnostics;
using System.Security.Claims;
using System.Security.Cryptography;
using AppVentas.Web.Areas.Admin.Controllers;
using AppVentas.Web.Controllers;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Infrastructure.Settings;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace AppVentas.Web.Infrastructure.DevChecks;

// F4/B4.1 · Checks del registro e inicio de sesión de clientes y de la configuración (1A).
// El recorrido de registro escribe un usuario __dev__ (se salta en el hosting, A-017); los demás solo leen.

/// <summary>B4.1 · Reglas del registro y de los ajustes (sin BD).</summary>
public sealed class RegisterRulesCheck(PasswordPolicy policy) : IDevCheck
{
    public string Block => "B4.1";
    public string Name => "Reglas del registro y de los ajustes";
    public string Description => "Un registro válido pasa; nombre vacío, teléfono corto, correo inválido, contraseña corta y aviso sin aceptar fallan en su campo. CLABE con dígito verificador, tarjeta (Luhn) y WhatsApp de 10 dígitos.";

    public Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var problems = new List<string>();
        var good = new RegisterInput("  Ana   López ", "55 1234 5678", " Ana@Correo.MX ", "una frase larga de prueba", true);
        if (RegisterRules.Validate(good, policy).Count != 0) problems.Add("Un registro válido no pasó.");
        if (RegisterRules.NormalizeName(good.FullName) != "Ana López") problems.Add("El nombre no se normaliza.");
        if (RegisterRules.NormalizeEmail(good.Email) != "ana@correo.mx") problems.Add("El correo no se pasa a minúsculas.");
        if (RegisterRules.NormalizeEmail("  ") is not null) problems.Add("Un correo vacío no queda como «sin correo».");

        var bad = RegisterRules.Validate(new RegisterInput("", "123", "no-es-correo", "corta", false), policy);
        foreach (var field in new[] { RegisterField.FullName, RegisterField.Phone, RegisterField.Email, RegisterField.Password, RegisterField.AcceptsPrivacy })
        {
            if (bad.All(e => e.Field != field)) problems.Add($"No marcó error en {field}.");
        }

        if (RegisterRules.Validate(good with { Email = "__dev__x@check" }, policy).All(e => e.Field != RegisterField.Email))
            problems.Add("El registro público acepta correos __dev__.");

        if (!SettingRules.IsValidClabe("002010077777777771")) problems.Add("Una CLABE válida no pasó.");
        if (SettingRules.IsValidClabe("002010077777777772")) problems.Add("Una CLABE con dígito verificador erróneo pasó.");
        if (SettingRules.Check(SiteSettingKeys.TransferCard, "4111 1111 1111 1111").Value != "4111111111111111") problems.Add("La tarjeta no se normaliza.");
        if (SettingRules.Check(SiteSettingKeys.TransferCard, "4111 1111 1111 1112").IsValid) problems.Add("Una tarjeta inválida pasó.");
        if (SettingRules.Check(SiteSettingKeys.SupportWhatsApp, "+52 55 1234 5678").Value != "5512345678") problems.Add("El WhatsApp no se normaliza a 10 dígitos.");
        if (SettingRules.Check(SiteSettingKeys.SupportWhatsApp, "55 1234").IsValid) problems.Add("Un WhatsApp corto pasó.");
        if (SettingRules.Check(SiteSettingKeys.PrivacyNotice, new string('a', SettingRules.MaxLength + 1)).IsValid) problems.Add("Un aviso de más de 4,000 caracteres pasó.");

        watch.Stop();
        return Task.FromResult(problems.Count == 0
            ? DevCheckResult.Ok($"Reglas del registro (contraseña de {policy.MinLength}+ caracteres) y de los ajustes correctas.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} reglas fallaron.", watch.Elapsed, string.Join("\n", problems)));
    }
}

/// <summary>B4.1 · Registro real con un usuario __dev__: rol Cliente, sesión, duplicados e inicio de sesión. Escribe y limpia.</summary>
public sealed class RegisterRoundTripCheck(IAccountService accounts, IAuthRepository repository, DevWriteGuard guard) : IDevCheck
{
    public string Block => "B4.1";
    public string Name => "Registro de punta a punta";
    public string Description => "Registra un cliente __dev__: queda con el rol Cliente, sin Admin.Access y con su nombre en la sesión; el mismo teléfono o el mismo correo se rechazan en su campo; entra con su contraseña. Lo elimina al terminar.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        if (guard.BlockWritesResult(watch) is { } skipped) return skipped;

        var phone = RandomNumberGenerator.GetInt32(100_000_000, 999_999_999).ToString("D10");
        var email = $"{DevData.Prefix}{Guid.NewGuid():N}@check.dev";
        var password = "frase temporal " + Guid.NewGuid().ToString("N")[..10];
        var created = await accounts.RegisterAsync(new RegisterInput($"{DevData.Prefix} Cliente", phone, email, password, true), ct, devData: true);
        var userId = created.UserId;
        try
        {
            if (!created.Succeeded)
            {
                return DevCheckResult.Fail("No se pudo registrar el cliente de prueba.", watch.Elapsed, string.Join("\n", created.Errors.Select(e => $"{e.Field}: {e.Message}")));
            }

            var problems = new List<string>();
            var principal = created.Principal!;
            if (!principal.IsInRole(Roles.Customer)) problems.Add("No quedó con el rol Cliente.");
            if (principal.HasClaim(AuthClaims.Permission, Permissions.Admin.Access)) problems.Add("Un cliente recibió Admin.Access.");
            if (principal.FindFirstValue(ClaimTypes.GivenName) != $"{DevData.Prefix} Cliente") problems.Add("La sesión no trae el nombre.");

            var samePhone = await accounts.RegisterAsync(new RegisterInput($"{DevData.Prefix} Otro", phone, null, password, true), ct, devData: true);
            if (samePhone.Succeeded || samePhone.Errors.All(e => e.Field != RegisterField.Phone)) problems.Add("Se aceptó un teléfono repetido.");
            if (samePhone.UserId is { } extra1) await repository.DeleteDevUserAsync(extra1, CancellationToken.None);

            var otherPhone = RandomNumberGenerator.GetInt32(100_000_000, 999_999_999).ToString("D10");
            var sameEmail = await accounts.RegisterAsync(new RegisterInput($"{DevData.Prefix} Otro", otherPhone, email.ToUpperInvariant(), password, true), ct, devData: true);
            if (sameEmail.Succeeded || sameEmail.Errors.All(e => e.Field != RegisterField.Email)) problems.Add("Se aceptó un correo repetido (aun en mayúsculas).");
            if (sameEmail.UserId is { } extra2) await repository.DeleteDevUserAsync(extra2, CancellationToken.None);

            var login = await accounts.LoginAsync(phone, password, ct);
            if (!login.Succeeded) problems.Add($"No pudo iniciar sesión después de registrarse ({login.Status}).");

            watch.Stop();
            return problems.Count == 0
                ? DevCheckResult.Ok("Registro con rol Cliente, duplicados rechazados en su campo e inicio de sesión correcto.", watch.Elapsed)
                : DevCheckResult.Fail($"{problems.Count} problemas.", watch.Elapsed, string.Join("\n", problems));
        }
        finally
        {
            if (userId is { } id) await repository.DeleteDevUserAsync(id, CancellationToken.None);
        }
    }
}

/// <summary>B4.1 · Rutas de la cuenta y de la configuración protegidas; un solo inicio de sesión (2A); «Recordarme» (4A). Solo lee.</summary>
public sealed class AccountRoutesCheck(
    EndpointDataSource endpoints,
    IOptionsMonitor<CookieAuthenticationOptions> cookies,
    IOptions<AuthOptions> auth) : IDevCheck
{
    public string Block => "B4.1";
    public string Name => "Rutas de la cuenta";
    public string Description => "Entrar y registrarse piden el token antifalsificación y tienen límite por IP; la cookie manda a /cuenta/entrar; /admin/configuracion exige Settings.Manage; «Recordarme» dura los días configurados.";

    public Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var problems = new List<string>();
        var actions = endpoints.Endpoints
            .Select(e => (Endpoint: e, Action: e.Metadata.GetMetadata<ControllerActionDescriptor>()))
            .Where(x => x.Action is not null)
            .ToList();

        foreach (var name in new[] { nameof(AccountController.Login), nameof(AccountController.Register) })
        {
            var post = actions.FirstOrDefault(x => x.Action!.ControllerTypeInfo.AsType() == typeof(AccountController) && x.Action.ActionName == name
                && x.Endpoint.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods.Contains("POST") == true);
            if (post.Endpoint is null) { problems.Add($"No existe POST {name}."); continue; }
            if (post.Endpoint.Metadata.GetMetadata<ValidateAntiForgeryTokenAttribute>() is null) problems.Add($"{name} no pide el token antifalsificación.");
            if (post.Endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName != AuthServiceCollectionExtensions.LoginRateLimitPolicy)
                problems.Add($"{name} no tiene el límite por IP.");
        }

        var loginPath = cookies.Get(CookieAuthenticationDefaults.AuthenticationScheme).LoginPath.Value;
        if (loginPath != AccountController.LoginPath) problems.Add($"La cookie manda a {loginPath}, no a {AccountController.LoginPath}.");

        var settingsPolicy = PermissionPolicy.PolicyName(Permissions.Settings.Manage);
        var settingsActions = actions.Where(x => x.Action!.ControllerTypeInfo.AsType() == typeof(SettingsAdminController)).ToList();
        if (settingsActions.Count == 0) problems.Add("No existe /admin/configuracion.");
        if (settingsActions.Any(x => !x.Endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Policy == settingsPolicy)))
            problems.Add("/admin/configuracion no exige Settings.Manage.");

        var days = auth.Value.RememberMeDays;
        if (days < 1) problems.Add("«Recordarme» tiene 0 días.");
        watch.Stop();
        return Task.FromResult(problems.Count == 0
            ? DevCheckResult.Ok($"Rutas protegidas; un solo inicio de sesión en {AccountController.LoginPath}; «Recordarme» {days} días.", watch.Elapsed)
            : DevCheckResult.Fail($"{problems.Count} problemas.", watch.Elapsed, string.Join("\n", problems)));
    }
}

/// <summary>B4.1 · Qué ajustes ya se capturaron (aviso de privacidad, datos para transferir, WhatsApp). Solo lee.</summary>
public sealed class SettingsCaptureCheck(ISettingsEditor editor) : IDevCheck
{
    public string Block => "B4.1";
    public string Name => "Ajustes capturados";
    public string Description => "Lee los grupos Pagos, Legal y Soporte: existen todas las claves y dice cuáles siguen vacías. Advertencia si falta el aviso de privacidad o el banco, titular o CLABE (A-009).";

    private static readonly string[] Required =
        [SiteSettingKeys.PrivacyNotice, SiteSettingKeys.TransferBank, SiteSettingKeys.TransferBeneficiary, SiteSettingKeys.TransferClabe];

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var settings = (await editor.GetEditableAsync(ct)).SelectMany(g => g).ToDictionary(s => s.Key, StringComparer.Ordinal);
        watch.Stop();
        if (settings.Count == 0) return DevCheckResult.Fail("No se pudieron leer los ajustes.", watch.Elapsed);

        var expected = new[]
        {
            SiteSettingKeys.TransferBank, SiteSettingKeys.TransferBeneficiary, SiteSettingKeys.TransferClabe, SiteSettingKeys.TransferCard,
            SiteSettingKeys.TransferInstructions, SiteSettingKeys.ReceiptInstructions, SiteSettingKeys.PrivacyNotice, SiteSettingKeys.SupportWhatsApp,
        };
        var missing = expected.Where(k => !settings.ContainsKey(k)).ToList();
        if (missing.Count > 0) return DevCheckResult.Fail($"Faltan {missing.Count} claves editables.", watch.Elapsed, string.Join("\n", missing));

        var empty = expected.Where(k => string.IsNullOrWhiteSpace(settings[k].Value)).Select(k => settings[k].Label).ToList();
        var requiredEmpty = Required.Where(k => string.IsNullOrWhiteSpace(settings[k].Value)).Select(k => settings[k].Label).ToList();
        var summary = empty.Count == 0 ? "Todos los ajustes están capturados." : $"Vacíos: {string.Join(", ", empty)}.";
        return requiredEmpty.Count == 0
            ? DevCheckResult.Ok(summary, watch.Elapsed)
            : DevCheckResult.Warning($"Falta capturar: {string.Join(", ", requiredEmpty)}. Hazlo en /admin/configuracion.", watch.Elapsed, summary);
    }
}
