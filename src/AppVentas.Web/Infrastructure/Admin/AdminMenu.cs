using System.Security.Claims;
using AppVentas.Web.Infrastructure.Auth;

namespace AppVentas.Web.Infrastructure.Admin;

/// <summary>
/// Un elemento de la barra lateral de /admin (F1/B1.6, decisión 7A: el menú vive en código).
/// Url null = módulo todavía no construido: se muestra atenuado con «Próximamente» (decisión 3A).
/// </summary>
public sealed record AdminMenuItem(
    string Key,
    string Label,
    string Icon,
    string Permission,
    string? Url,
    string? AvailableIn,
    string Description,
    AdminMenuGroup Group = AdminMenuGroup.General)
{
    public bool IsAvailable => Url is not null;
}

public enum AdminMenuGroup
{
    General,
    Tools,
}

public static class AdminMenu
{
    public const string PanelKey = "panel";
    public const string DeveloperKey = "desarrollador";

    /// <summary>Todos los elementos, en el orden de la barra. Al construir un módulo, se le pone su Url.</summary>
    public static IReadOnlyList<AdminMenuItem> Items { get; } =
    [
        new(PanelKey, "Panel", "bi-grid-1x2", Permissions.Admin.Access, "/admin", null, "Resumen del sitio."),
        new("catalogo", "Catálogo", "bi-collection", Permissions.Catalog.View, "/admin/catalogo", null, "Categorías, elementos, acciones y promociones."),
        new("pedidos", "Pedidos", "bi-receipt", Permissions.Orders.View, "/admin/pedidos", null, "Pedidos, comprobantes y entregas."),
        new("usuarios", "Usuarios", "bi-people", Permissions.Users.Manage, null, "F5", "Cuentas de clientes y administradores."),
        new("roles", "Roles", "bi-shield-lock", Permissions.Users.ManageRoles, null, "F5", "Roles y sus permisos: qué puede hacer cada uno."),
        new("configuracion", "Configuración", "bi-sliders", Permissions.Settings.Manage, "/admin/configuracion", null, "Datos para transferir, aviso de privacidad y soporte (B4.1); lo demás en B5.3."),
        new("logs", "Logs", "bi-journal-text", Permissions.Logs.View, null, "F5", "Errores y eventos importantes."),
        new("estadisticas", "Estadísticas", "bi-bar-chart", Permissions.Stats.View, null, "F5", "Ventas, visitas y pedidos."),
        new(DeveloperKey, "Desarrollador", "bi-code-slash", Permissions.Dev.Access, "/dev", null, "Hub /dev con los checks de cada bloque.", AdminMenuGroup.Tools),
    ];

    /// <summary>Elementos que el usuario puede ver: los de sus permisos. Sin Admin.Access, ninguno.</summary>
    public static IReadOnlyList<AdminMenuItem> For(ClaimsPrincipal? user)
    {
        if (user?.HasClaim(AuthClaims.Permission, Permissions.Admin.Access) != true)
        {
            return [];
        }

        return Items.Where(i => user.HasClaim(AuthClaims.Permission, i.Permission)).ToList();
    }

    /// <summary>Tarjetas del panel provisional: módulos visibles que aún no existen.</summary>
    public static IReadOnlyList<AdminMenuItem> PendingModulesFor(ClaimsPrincipal? user) =>
        For(user).Where(i => !i.IsAvailable && i.Group == AdminMenuGroup.General).ToList();
}

/// <summary>Modelo de la barra lateral: elementos visibles y la clave del activo.</summary>
public sealed record AdminSidebarModel(IReadOnlyList<AdminMenuItem> Items, string ActiveKey);
