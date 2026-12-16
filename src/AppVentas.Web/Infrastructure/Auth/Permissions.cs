namespace AppVentas.Web.Infrastructure.Auth;

/// <summary>
/// Códigos de permiso (auth.Permissions.Code), agrupados por módulo. F1/B1.5.
/// Al agregar uno aquí, agrégalo también en scripts_db (incremental + 03_datos_iniciales.sql).
/// </summary>
public static class Permissions
{
    public static class Dev
    {
        public const string Access = "Dev.Access";
    }

    public static class Admin
    {
        public const string Access = "Admin.Access";
    }

    public static class Catalog
    {
        public const string View = "Catalog.View";
        public const string Edit = "Catalog.Edit";
    }

    public static class Orders
    {
        public const string View = "Orders.View";
        public const string Confirm = "Orders.Confirm";
        public const string Deliver = "Orders.Deliver";
        public const string Cancel = "Orders.Cancel"; // F3/B3.1 (9A)
    }

    public static class Users
    {
        public const string Manage = "Users.Manage";
        public const string ManageRoles = "Roles.Manage";
    }

    public static class Settings
    {
        public const string Manage = "Settings.Manage";
    }

    public static class Logs
    {
        public const string View = "Logs.View";
    }

    public static class Stats
    {
        public const string View = "Stats.View";
    }

    /// <summary>Todos los códigos (por reflexión sobre las constantes de esta clase).</summary>
    public static IReadOnlyList<string> All { get; } = typeof(Permissions)
        .GetNestedTypes()
        .SelectMany(t => t.GetFields())
        .Where(f => f.IsLiteral && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!)
        .OrderBy(c => c, StringComparer.Ordinal)
        .ToList();
}

/// <summary>Códigos de rol (auth.Roles.Code).</summary>
public static class Roles
{
    public const string Developer = "Developer";
    public const string Administrator = "Administrator";
    public const string Customer = "Customer";
}
