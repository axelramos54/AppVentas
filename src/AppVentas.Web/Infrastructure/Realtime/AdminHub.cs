using System.Globalization;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure.Auth;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Http.Connections.Features;
using Microsoft.AspNetCore.SignalR;

namespace AppVentas.Web.Infrastructure.Realtime;

// F3/B3.5 · Avisos en tiempo real del panel de administración (SignalR).

/// <summary>
/// Hub del panel en /hubs/admin. Solo entra quien tiene Orders.View (4A); todos quedan en el grupo «orders».
/// El servidor envía un solo método al navegador, «Notice» (ver <see cref="AdminNotice"/>).
/// La sesión se revisa al conectar: si después se le quita el permiso a alguien, deja de recibir avisos al reconectar.
/// </summary>
[HasPermission(Permissions.Orders.View)]
public sealed class AdminHub(ISalesRepository repository) : Hub
{
    public const string Path = "/hubs/admin";
    public const string OrdersGroup = "orders";
    public const string NoticeMethod = "Notice";

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, OrdersGroup);
        await base.OnConnectedAsync();
    }

    /// <summary>Contador «Por atender» (1A): al conectar y al reconectar, por si llegó algo mientras tanto (7A).</summary>
    public async Task<int> GetBadge()
    {
        var notice = await repository.GetNoticeAsync(null, null, Context.ConnectionAborted);
        return notice.IsSuccess ? notice.Value.Attend : -1;
    }

    /// <summary>Transporte negociado (WebSockets, ServerSentEvents o LongPolling) para /dev y el aviso A-003.</summary>
    public string GetTransport() => TransportName(Context.Features.Get<IHttpTransportFeature>()?.TransportType);

    /// <summary>Aviso de prueba de /dev/bloque/B3.5: solo le llega a quien lo pide.</summary>
    [HasPermission(Permissions.Dev.Access)]
    public Task SendTest() =>
        Clients.Caller.SendAsync(NoticeMethod, AdminNotice.Test(DateTimeOffset.UtcNow), Context.ConnectionAborted);

    public static string TransportName(HttpTransportType? transport) => transport switch
    {
        HttpTransportType.WebSockets => "WebSockets",
        HttpTransportType.ServerSentEvents => "ServerSentEvents",
        HttpTransportType.LongPolling => "LongPolling",
        _ => "Desconocido",
    };
}
