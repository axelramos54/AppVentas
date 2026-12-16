using AppVentas.Web.Infrastructure.Admin;
using AppVentas.Web.Infrastructure.Auth;
using AppVentas.Web.Infrastructure.DevChecks;

namespace AppVentas.Tests.Unit;

// F1/B1.6 · Menú de administración según permisos.
public class B1_6_AdminUnitTests
{
    [Fact]
    public void AdminMenu_Validate_SinProblemas()
    {
        Assert.Empty(AdminMenuCheck.Validate());
    }

    [Fact]
    public void AdminMenu_SinSesion_Vacio()
    {
        Assert.Empty(AdminMenu.For(null));
    }

    [Fact]
    public void AdminMenu_Administrador_SinDesarrollador()
    {
        var all = Permissions.All.Where(p => p != Permissions.Dev.Access).ToArray();
        var keys = AdminMenu.For(AdminMenuCheck.UserWith(all)).Select(i => i.Key).ToList();

        Assert.Contains(AdminMenu.PanelKey, keys);
        Assert.DoesNotContain(AdminMenu.DeveloperKey, keys);
        Assert.Equal(AdminMenu.Items.Count - 1, keys.Count);
    }

    [Fact]
    public void AdminMenu_PermisoSuelto_SoloEseModulo()
    {
        var keys = AdminMenu.For(AdminMenuCheck.UserWith(Permissions.Admin.Access, Permissions.Orders.View)).Select(i => i.Key);

        Assert.Equal([AdminMenu.PanelKey, "pedidos"], keys);
    }

    [Fact]
    public void AdminMenu_TarjetasPendientes_SinPanelNiHerramientas()
    {
        var cards = AdminMenu.PendingModulesFor(AdminMenuCheck.UserWith([.. Permissions.All]));

        // Una tarjeta por módulo del grupo General aún no disponible (B2.7 habilitó Catálogo).
        Assert.Equal(AdminMenu.Items.Count(i => !i.IsAvailable && i.Group == AdminMenuGroup.General), cards.Count);
        Assert.NotEmpty(cards);
        Assert.All(cards, c => Assert.False(c.IsAvailable));
        Assert.DoesNotContain(cards, c => c.Key is AdminMenu.PanelKey or AdminMenu.DeveloperKey);
    }
}
