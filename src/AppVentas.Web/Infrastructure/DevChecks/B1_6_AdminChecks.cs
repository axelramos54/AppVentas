using System.Diagnostics;
using System.Security.Claims;
using AppVentas.Web.Infrastructure.Admin;
using AppVentas.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace AppVentas.Web.Infrastructure.DevChecks;

/// <summary>B1.6 · El menú usa permisos existentes y se filtra según los permisos del usuario.</summary>
public sealed class AdminMenuCheck : IDevCheck
{
    public string Block => "B1.6";
    public string Name => "Menú según permisos";
    public string Description => "Cada elemento del menú usa un permiso existente; con solo Admin.Access se ve el Panel; con todos, el menú completo; sin Admin.Access, nada.";

    public Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var problems = Validate();
        watch.Stop();

        return Task.FromResult(problems.Count == 0
            ? DevCheckResult.Ok($"{AdminMenu.Items.Count} elementos; {AdminMenu.Items.Count(i => i.IsAvailable)} disponibles y {AdminMenu.Items.Count(i => !i.IsAvailable)} próximamente.", watch.Elapsed,
                string.Join(", ", AdminMenu.Items.Select(i => $"{i.Label} ({i.Permission})")))
            : DevCheckResult.Fail($"{problems.Count} problemas en el menú.", watch.Elapsed, string.Join("\n", problems)));
    }

    public static ClaimsPrincipal UserWith(params string[] permissions) =>
        new(new ClaimsIdentity(permissions.Select(p => new Claim(AuthClaims.Permission, p)), "Check"));

    /// <summary>Público para las pruebas unitarias.</summary>
    public static List<string> Validate()
    {
        var problems = new List<string>();
        foreach (var item in AdminMenu.Items.Where(i => !Permissions.All.Contains(i.Permission)))
        {
            problems.Add($"«{item.Label}» usa el permiso {item.Permission}, que no existe.");
        }

        foreach (var key in AdminMenu.Items.GroupBy(i => i.Key).Where(g => g.Count() > 1).Select(g => g.Key))
        {
            problems.Add($"Clave repetida: {key}.");
        }

        foreach (var item in AdminMenu.Items.Where(i => !i.IsAvailable && string.IsNullOrEmpty(i.AvailableIn)))
        {
            problems.Add($"«{item.Label}» no tiene ruta ni fase en la que estará disponible.");
        }

        var onlyAdmin = AdminMenu.For(UserWith(Permissions.Admin.Access)).Select(i => i.Key).ToList();
        if (!onlyAdmin.SequenceEqual([AdminMenu.PanelKey]))
        {
            problems.Add($"Con solo Admin.Access se ven: {string.Join(", ", onlyAdmin)} (se esperaba solo el Panel).");
        }

        if (AdminMenu.For(UserWith([.. Permissions.All])).Count != AdminMenu.Items.Count)
        {
            problems.Add("Con todos los permisos no se ve el menú completo.");
        }

        if (AdminMenu.For(UserWith(Permissions.Dev.Access, Permissions.Orders.View)).Count != 0)
        {
            problems.Add("Sin Admin.Access el menú no está vacío.");
        }

        return problems;
    }
}

/// <summary>B1.6 · Todas las rutas del área Admin exigen Admin.Access (revisa los endpoints registrados).</summary>
public sealed class AdminRoutesProtectedCheck(
    EndpointDataSource endpoints,
    IAuthorizationPolicyProvider policies,
    IAuthorizationService authorization) : IDevCheck
{
    public string Block => "B1.6";
    public string Name => "/admin protegido";
    public string Description => "Cada acción del área Admin tiene la política perm:Admin.Access; un usuario sin sesión y un Cliente no la cumplen; un Administrador sí.";

    public async Task<DevCheckResult> RunAsync(CancellationToken ct)
    {
        var watch = Stopwatch.StartNew();
        var actions = endpoints.Endpoints
            .Where(e => e.Metadata.GetMetadata<ControllerActionDescriptor>() is { } d
                        && d.RouteValues.TryGetValue("area", out var area) && area == "Admin")
            .ToList();
        if (actions.Count == 0)
        {
            return DevCheckResult.Fail("No hay acciones registradas en el área Admin.", watch.Elapsed);
        }

        var expected = PermissionPolicy.PolicyName(Permissions.Admin.Access);
        var unprotected = actions
            .Where(e => !e.Metadata.GetOrderedMetadata<IAuthorizeData>().Any(a => a.Policy == expected)
                        || e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.DisplayName ?? "?")
            .ToList();
        if (unprotected.Count > 0)
        {
            return DevCheckResult.Fail($"{unprotected.Count} acciones de /admin sin Admin.Access.", watch.Elapsed, string.Join("\n", unprotected));
        }

        var policy = await policies.GetPolicyAsync(expected);
        var anonymous = await authorization.AuthorizeAsync(new ClaimsPrincipal(new ClaimsIdentity()), policy!);
        var customer = await authorization.AuthorizeAsync(AdminMenuCheck.UserWith(Permissions.Catalog.View), policy!);
        var admin = await authorization.AuthorizeAsync(AdminMenuCheck.UserWith(Permissions.Admin.Access), policy!);
        watch.Stop();

        if (anonymous.Succeeded || customer.Succeeded || !admin.Succeeded)
        {
            return DevCheckResult.Fail("La política no se comporta como se espera.", watch.Elapsed,
                $"Sin sesión: {anonymous.Succeeded} · Cliente: {customer.Succeeded} · Administrador: {admin.Succeeded}");
        }

        return DevCheckResult.Ok($"{actions.Count} acciones de /admin con Admin.Access; sin sesión y Cliente: denegado; Administrador: permitido.",
            watch.Elapsed, string.Join("\n", actions.Select(e => e.DisplayName)));
    }
}
