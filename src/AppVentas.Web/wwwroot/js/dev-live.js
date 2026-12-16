// dev-live.js · F3/B3.5 · /dev/bloque/B3.5: conexión al hub del panel, transporte negociado (A-003) y aviso de prueba.

const panel = document.querySelector('[data-dev-realtime]');
const signalR = window.signalR;

if (panel && signalR) {
    const state = panel.querySelector('[data-dev-live-state]');
    const transport = panel.querySelector('[data-dev-live-transport]');
    const badge = panel.querySelector('[data-dev-live-badge]');
    const button = panel.querySelector('[data-dev-live-test]');
    const log = panel.querySelector('[data-dev-live-log]');
    const time = new Intl.DateTimeFormat('es-MX', { timeZone: 'America/Mexico_City', hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false });

    const connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/admin')
        .withAutomaticReconnect()
        .configureLogging(signalR.LogLevel.None)
        .build();

    function addLog(text) {
        if (log.dataset.started !== '1') {
            log.textContent = '';
            log.dataset.started = '1';
        }
        const item = document.createElement('li');
        item.textContent = `${time.format(new Date())} · ${text}`;
        log.prepend(item);
    }

    async function describe() {
        state.textContent = 'Conectado';
        button.disabled = false;
        try {
            transport.textContent = await connection.invoke('GetTransport');
            const count = await connection.invoke('GetBadge');
            badge.textContent = count < 0 ? 'No disponible' : String(count);
        } catch (error) {
            transport.textContent = 'No se pudo consultar';
        }
    }

    connection.on('Notice', (notice) => {
        addLog(`${notice.kind}${notice.code ? ` · ${notice.code}` : ''}${notice.message ? ` · ${notice.message}` : ''}`);
        if (typeof notice.attend === 'number' && notice.attend >= 0) badge.textContent = String(notice.attend);
        if (notice.kind === 'Test') window.av?.toast(notice.message, { icon: 'bi-broadcast' });
    });
    connection.onreconnecting(() => { state.textContent = 'Reconectando…'; button.disabled = true; });
    connection.onreconnected(describe);
    connection.onclose(() => { state.textContent = 'Desconectado'; button.disabled = true; });

    button.addEventListener('click', async () => {
        button.disabled = true;
        try {
            await connection.invoke('SendTest');
        } catch {
            addLog('No se pudo enviar el aviso de prueba.');
        } finally {
            button.disabled = connection.state !== signalR.HubConnectionState.Connected;
        }
    });

    connection.start().then(describe).catch((error) => {
        state.textContent = error?.statusCode === 403
            ? 'Sin permiso: el hub pide Orders.View.'
            : `No se pudo conectar (${error?.statusCode ?? error?.message ?? 'error'}).`;
    });
}
