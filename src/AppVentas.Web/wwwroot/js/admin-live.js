// admin-live.js · F3/B3.5 · Avisos en tiempo real del panel (SignalR, /hubs/admin).
// Se carga en todo el panel solo para quien tiene Orders.View (4A). El servidor envía un único método, «Notice»:
//   { kind, code, url, message, toast, attend, byUserId, status }
// - Aviso flotante con enlace al pedido (2A); a quien hizo el cambio no le aparece.
// - Contador «Por atender» en el menú (1A) y número de avisos en el título mientras la pestaña está oculta (3A).
// - Franja «Actualizar» / «Recargar» si cambia lo que estás viendo (5A, 6A); nunca recarga sola.
// - Reconexión: 0, 2, 5 y 10 s, luego cada 30 s, con un aviso discreto en la barra superior (7A).

const body = document.body;
const signalR = window.signalR;

if (body.dataset.avOrdersLive === 'on' && signalR) {
    const me = Number(body.dataset.avUserId) || null;
    const badge = document.querySelector('[data-av-orders-badge]');
    const status = document.querySelector('[data-av-live-status]');
    const banner = document.querySelector('[data-av-live-banner]');
    const bannerText = banner?.querySelector('[data-av-live-banner-text]');
    const baseTitle = document.title;
    const retryDelays = [0, 2000, 5000, 10000];
    const steadyDelay = 30000;
    let unseen = 0;
    let newOrders = 0;
    let otherChanges = 0;

    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/admin')
        .withAutomaticReconnect({ nextRetryDelayInMilliseconds: (ctx) => retryDelays[ctx.previousRetryCount] ?? steadyDelay })
        .configureLogging(signalR.LogLevel.None)
        .build();

    function setBadge(count) {
        if (!badge || typeof count !== 'number' || count < 0) return;
        badge.textContent = count > 99 ? '99+' : String(count);
        badge.hidden = count === 0;
        badge.setAttribute('aria-label', `${count} por atender`);
        badge.title = `${count} por atender`;
    }

    function setOffline(offline) {
        if (status) status.hidden = !offline;
    }

    function bumpTitle() {
        if (!document.hidden) return;
        unseen += 1;
        document.title = `(${unseen}) ${baseTitle}`;
    }

    document.addEventListener('visibilitychange', () => {
        if (document.hidden || unseen === 0) return;
        unseen = 0;
        document.title = baseTitle;
    });

    function showBanner(text) {
        if (!banner) return;
        bannerText.textContent = text;
        banner.hidden = false;
    }

    function listText() {
        const orders = newOrders === 1 ? 'Hay 1 pedido nuevo' : `Hay ${newOrders} pedidos nuevos`;
        if (newOrders > 0 && otherChanges > 0) return `${orders} y otros cambios`;
        if (newOrders > 0) return orders;
        return 'Hubo cambios en los pedidos';
    }

    function updateBanner(notice, byOther) {
        if (!banner || !notice.code) return;
        if (banner.dataset.avLiveBanner === 'list') {
            if (notice.kind === 'OrderCreated') newOrders += 1;
            else if (byOther) otherChanges += 1;
            else return;
            showBanner(listText());
        } else if (banner.dataset.avLiveBanner === 'order' && byOther && notice.code === banner.dataset.avOrderCode) {
            showBanner(notice.kind === 'PaymentReceiptReceived' ? 'Llegó un comprobante para este pedido' : 'Otra persona cambió este pedido');
        }
    }

    connection.on('Notice', (notice) => {
        if (!notice) return;
        const byOther = notice.byUserId == null || notice.byUserId !== me;
        setBadge(notice.attend);
        updateBanner(notice, byOther);
        if (notice.toast && notice.message && (byOther || notice.kind === 'Test')) {
            const icon = notice.kind === 'PaymentReceiptReceived' ? 'bi-file-earmark-check' : notice.kind === 'Test' ? 'bi-broadcast' : 'bi-bag-check';
            window.av?.toast(notice.message, { icon, delay: 8000, action: notice.url ? { text: 'Ver', href: notice.url } : null });
            bumpTitle();
        }
    });

    async function refreshBadge() {
        try {
            setBadge(await connection.invoke('GetBadge'));
        } catch {
            // Sin contador por ahora: se intenta de nuevo en la próxima reconexión.
        }
    }

    connection.onreconnecting(() => setOffline(true));
    connection.onreconnected(() => {
        setOffline(false);
        refreshBadge();
    });
    // Se cerró del todo (por ejemplo, el servidor se reinició mientras reconectaba): se vuelve a empezar.
    connection.onclose(() => {
        setOffline(true);
        setTimeout(() => start(retryDelays.length), steadyDelay);
    });

    async function start(attempt = 0) {
        try {
            await connection.start();
            setOffline(false);
            refreshBadge();
        } catch (error) {
            // Sesión vencida o sin permiso: no tiene caso reintentar (la página llevará a iniciar sesión).
            if (error?.statusCode === 401 || error?.statusCode === 403) return;
            setOffline(attempt > 0);
            setTimeout(() => start(attempt + 1), retryDelays[attempt + 1] ?? steadyDelay);
        }
    }

    start();
    window.av = Object.assign(window.av ?? {}, { live: connection });
}
