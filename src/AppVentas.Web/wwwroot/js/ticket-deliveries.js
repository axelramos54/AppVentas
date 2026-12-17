// Ticket del cliente · «Tus entregables» (F3/B3.6, 4A).
// [data-av-key-show="url"]: pide la clave al servidor (queda registrado que se mostró) y alterna Mostrar/Ocultar.
// [data-av-key-copy]: copia la clave; si aún no se pidió, la pide primero. El valor solo vive en memoria mientras la página está abierta.
const form = document.querySelector('[data-av-key-form]');
const cache = new Map();

async function fetchKey(url) {
    if (cache.has(url)) return cache.get(url);
    const response = await fetch(url, {
        method: 'POST',
        body: new FormData(form),
        headers: { Accept: 'application/json' },
        credentials: 'same-origin',
    });
    const data = await response.json().catch(() => ({}));
    if (!response.ok || typeof data.value !== 'string') throw new Error(data.message ?? 'No se pudo mostrar la clave. Recarga la página.');
    cache.set(url, data.value);
    return data.value;
}

function parts(button) {
    const row = button.closest('[data-av-delivery]');
    const show = row.querySelector('[data-av-key-show]');
    return { row, show, url: show.dataset.avKeyShow, value: row.querySelector('[data-av-key-value]') };
}

function setVisible({ show, value }, text) {
    const visible = text !== null;
    value.textContent = visible ? text : '••••••••••••';
    value.classList.toggle('is-hidden', !visible);
    show.querySelector('span').textContent = visible ? 'Ocultar' : 'Mostrar';
    show.querySelector('.bi').className = `bi ${visible ? 'bi-eye-slash' : 'bi-eye'}`;
    show.setAttribute('aria-pressed', String(visible));
}

for (const value of document.querySelectorAll('[data-av-key-value]')) value.classList.add('is-hidden');

document.addEventListener('click', async (event) => {
    const show = event.target.closest('[data-av-key-show]');
    const copy = event.target.closest('[data-av-key-copy]');
    const button = show ?? copy;
    if (!button || !form) return;

    const p = parts(button);
    if (show && p.show.getAttribute('aria-pressed') === 'true') {
        setVisible(p, null);
        return;
    }

    button.disabled = true;
    try {
        const key = await fetchKey(p.url);
        if (show) {
            setVisible(p, key);
        } else {
            const ok = await window.av.copy(key);
            window.av.toast(ok ? 'Clave copiada' : 'No se pudo copiar', { icon: ok ? 'bi-check-circle' : 'bi-exclamation-circle' });
        }
    } catch (error) {
        window.av.toast(error.message, { icon: 'bi-exclamation-circle', delay: 6000 });
    } finally {
        button.disabled = false;
    }
});

// Al salir de la página (o volver con «Atrás») la clave vuelve a ocultarse; al imprimir nunca sale (CSS).
window.addEventListener('pagehide', () => {
    for (const s of document.querySelectorAll('[data-av-key-show][aria-pressed="true"]')) setVisible(parts(s), null);
});
