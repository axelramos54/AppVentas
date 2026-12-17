namespace AppVentas.Web.Infrastructure.DevChecks;

public sealed record DevLink(string Text, string Url);

public sealed record DevBlock(string Id, string Name, IReadOnlyList<DevLink> Links)
{
    /// <summary>Vista parcial propia del bloque en /dev/bloque/{id} (por ejemplo, la prueba de SignalR de B3.5).</summary>
    public string? Panel { get; init; }
}

public sealed record DevPhase(string Id, string Name, IReadOnlyList<DevBlock> Blocks);

/// <summary>
/// Fases y bloques del plan (memoria/03_pasos.md) para el hub /dev. F1/B1.2 (decisión 1A).
/// Al agregar o renombrar un bloque en Pasos, actualiza también esta lista.
/// </summary>
public static class DevCatalog
{
    private static DevBlock B(string id, string name, params DevLink[] links) => new(id, name, links);

    private static DevLink L(string text, string url) => new(text, url);

    public static IReadOnlyList<DevPhase> Phases { get; } =
    [
        new("F0", "Preparación del proyecto",
        [
            B("B0.1", "Memoria del proyecto"),
            B("B0.2", "Verificación de herramientas"),
            B("B0.3", "Plantilla base MVC", L("Inicio", "/")),
        ]),
        new("F1", "Fundamentos",
        [
            B("B1.1", "Base de datos y acceso a datos", L("JSON de checks", "/dev/api/checks?bloque=B1.1")),
            B("B1.2", "Hub de desarrollador /dev", L("Índice /dev", "/dev"), L("JSON de todos los checks", "/dev/api/checks")),
            B("B1.3", "Logs y manejo de errores", L("Visor de errores", "/dev/errores"), L("Página 404", "/no-existe"), L("Página 500 (vista directa)", "/error/500"), L("JSON de checks", "/dev/api/checks?bloque=B1.3")),
            B("B1.4", "Sistema de diseño y layout", L("Sistema de diseño", "/dev/diseno"), L("Inicio con el layout", "/"), L("Página 404", "/no-existe"), L("JSON de checks", "/dev/api/checks?bloque=B1.4")),
            B("B1.5", "Autenticación, roles y permisos", L("Iniciar sesión", "/cuenta/entrar"), L("Cambiar contraseña", "/cuenta/contrasena"), L("JSON de checks", "/dev/api/checks?bloque=B1.5")),
            B("B1.6", "Área de administración (base)", L("Panel de administración", "/admin"), L("JSON de checks", "/dev/api/checks?bloque=B1.6")),
            B("B1.7", "Publicación de prueba en MonsterASP (opcional)"),
        ]),
        new("F2", "Catálogo",
        [
            B("B2.1", "Modelo del catálogo", L("JSON de checks", "/dev/api/checks?bloque=B2.1")),
            B("B2.2", "Inicio", L("Inicio", "/"), L("JSON de checks", "/dev/api/checks?bloque=B2.2")),
            B("B2.3", "Servicios (categorías)", L("Servicios", "/servicios"), L("JSON de checks", "/dev/api/checks?bloque=B2.3")),
            B("B2.4", "Página de categoría", L("Películas", "/servicios/peliculas"), L("Página 2 (fragmento)", "/api/catalogo/peliculas/elementos?pagina=2"), L("JSON de checks", "/dev/api/checks?bloque=B2.4")),
            B("B2.5", "Panel de detalle (80 %)", L("Detalle directo", "/servicios/peliculas/ecos-de-ambar"), L("Fragmento de la hoja", "/api/catalogo/peliculas/detalle/ecos-de-ambar"), L("JSON de checks", "/dev/api/checks?bloque=B2.5")),
            B("B2.6", "Promociones y \"Arma tu paquete\"", L("Promociones de Programas", "/servicios/programas?promociones=1"), L("Armar «3 programas por $349»", "/servicios/programas?paquete=tres-programas"), L("Cotizar (ejemplo)", "/api/catalogo/programas/paquetes/tres-programas/cotizar?elementos=kora-editor,kora-lab,kora-studio"), L("JSON de checks", "/dev/api/checks?bloque=B2.6")),
            B("B2.7", "Administración del catálogo", L("Catálogo en el admin", "/admin/catalogo"), L("Botones de Películas", "/admin/catalogo/1/botones"), L("Vista previa del grid (S)", "/admin/catalogo/1/vista-previa?tam=S"), L("JSON de checks", "/dev/api/checks?bloque=B2.7")),
        ]),
        new("F3", "Carrito y pedidos",
        [
            B("B3.1", "Modelo de ventas", L("JSON de checks", "/dev/api/checks?bloque=B3.1")),
            B("B3.2", "Carrito", L("Ver el carrito", "/carrito"), L("JSON de checks", "/dev/api/checks?bloque=B3.2")),
            B("B3.3", "Agendar pedido y ticket", L("Agendar (con algo en el carrito)", "/carrito/agendar"), L("Aviso de privacidad", "/privacidad"), L("JSON de checks", "/dev/api/checks?bloque=B3.3")),
            B("B3.4", "Gestión de pedidos (admin)", L("Pedidos", "/admin/pedidos"), L("Por atender", "/admin/pedidos?vista=por-atender"), L("JSON de checks", "/dev/api/checks?bloque=B3.4")),
            B("B3.5", "Notificaciones en tiempo real", L("Pedidos", "/admin/pedidos"), L("JSON de checks", "/dev/api/checks?bloque=B3.5")) with { Panel = "_DevRealtime" },
            B("B3.6", "Entrega al cliente", L("Pedidos", "/admin/pedidos"), L("JSON de checks", "/dev/api/checks?bloque=B3.6")),
        ]),
        new("F4", "Cuenta de usuario",
        [
            B("B4.1", "Registro e inicio de sesión de clientes", L("Crear cuenta", "/cuenta/registro"), L("Iniciar sesión", "/cuenta/entrar"), L("Configuración", "/admin/configuracion"), L("Aviso de privacidad", "/privacidad"), L("JSON de checks", "/dev/api/checks?bloque=B4.1")),
            B("B4.2", "Perfil"),
            B("B4.3", "Historial de compras"),
            B("B4.4", "Vincular pedidos de invitado"),
            B("B4.5", "Recuperación de contraseña"),
            B("B4.6", "Secciones preparadas"),
        ]),
        new("F5", "Administración y estadísticas",
        [
            B("B5.1", "Panel principal"),
            B("B5.2", "Usuarios, roles y permisos"),
            B("B5.3", "Herramientas del sitio"),
            B("B5.4", "Estadísticas"),
        ]),
        new("F6", "Bots",
        [
            B("B6.1", "Núcleo de bots"),
            B("B6.2", "Telegram"),
            B("B6.3", "WhatsApp"),
            B("B6.4", "Integración en el sitio"),
        ]),
        new("F7", "Publicación",
        [
            B("B7.1", "Preparación de producción"),
            B("B7.2", "Publicación y verificación"),
        ]),
        new("F8", "Pasarela de pago (futuro)",
        [
            B("B8.1", "Por planificar"),
        ]),
    ];

    public static DevBlock? FindBlock(string? id) =>
        string.IsNullOrWhiteSpace(id)
            ? null
            : Phases.SelectMany(p => p.Blocks).FirstOrDefault(b => string.Equals(b.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));

    public static bool ContainsBlock(string? id) => FindBlock(id) is not null;
}
