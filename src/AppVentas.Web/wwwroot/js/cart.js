// AppVentas · Carrito (F3/B3.2).
// - Indicador de la barra: contador (oculto en 0) que rebota al agregar; sin rebote con «reducir movimiento» (CSS).
// - Detalle: «Agregar al carrito» → «En tu carrito · Ver carrito» o «En un paquete de tu carrito» (decisión 4A).
// - Armador de paquetes (catalog.js): window.av.cart.addBundle({ category, bundle, items, replace }).
// - /carrito: quitar sin recargar (con formulario normal si no hay JavaScript) y «Cambiar selección» de un paquete (7A).
// Las peticiones que modifican llevan el token antifalsificación del indicador (cabecera RequestVerificationToken).

const indicator = document.querySelector('[data-av-cart]');
const countEl = indicator?.querySelector('[data-av-cart-count]');
const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)');

const ids = (value) => new Set(String(value || '').split(',').filter(Boolean).map(Number));
let state = {
    itemIds: ids(indicator?.dataset.avCartItems),
    bundledItemIds: ids(indicator?.dataset.avCartBundled),
};

const toast = (message, options) => window.av?.toast?.(message, options);
const viewCart = { text: 'Ver carrito', href: '/carrito' };
const PENDING_TOAST = 'av-carrito-aviso';

/** Aplica el resumen que devuelve el servidor al indicador y a los botones de la página. */
function applySummary(summary, { bump = false } = {}) {
    if (!summary) return;
    state = { itemIds: new Set(summary.itemIds), bundledItemIds: new Set(summary.bundledItemIds) };
    if (indicator && countEl) {
        countEl.textContent = String(summary.count);
        countEl.hidden = summary.count === 0;
        indicator.setAttribute('aria-label', summary.label);
        if (bump && !reduceMotion.matches) {
            indicator.classList.remove('is-bump');
            void indicator.offsetWidth; // reinicia la animación
            indicator.classList.add('is-bump');
        }
    }
    sync(document);
}

/** Petición JSON con el token; devuelve { ok, status, data }. */
async function send(method, url, body) {
    try {
        const response = await fetch(url, {
            method,
            credentials: 'same-origin',
            headers: {
                Accept: 'application/json',
                'Content-Type': 'application/json',
                RequestVerificationToken: indicator?.dataset.avCsrf ?? '',
            },
            body: body === undefined ? undefined : JSON.stringify(body),
        });
        const data = await response.json().catch(() => ({}));
        if (response.status === 429) {
            data.message = 'Vas muy rápido. Espera un momento e intenta de nuevo.';
        }
        return { ok: response.ok, status: response.status, data };
    } catch {
        return { ok: false, status: 0, data: { message: 'Sin conexión. Intenta de nuevo.' } };
    }
}

function failure(result, fallback) {
    const offline = result.status === 0;
    toast(result.data?.message || fallback, { icon: offline ? 'bi-wifi-off' : 'bi-exclamation-circle', delay: 5000 });
}

// ===== Botón del detalle =====
function setButton(button, mode) {
    const icon = button.querySelector('i');
    const label = button.querySelector('span');
    button.dataset.avCartState = mode;
    button.classList.toggle('btn-primary', mode === 'add');
    button.classList.toggle('av-btn-secondary', mode !== 'add');
    if (mode === 'add') {
        icon.className = 'bi bi-bag-plus';
        label.textContent = 'Agregar al carrito';
    } else if (mode === 'in-cart') {
        icon.className = 'bi bi-bag-check';
        label.textContent = 'En tu carrito · Ver carrito';
    } else {
        icon.className = 'bi bi-box-seam';
        label.textContent = 'En un paquete de tu carrito · Ver carrito';
    }
}

/** Ajusta los botones «Agregar al carrito» de un fragmento (el detalle llega por fetch). */
export function sync(root = document) {
    root.querySelectorAll('[data-av-cart-add]').forEach((button) => {
        const id = Number(button.dataset.avCartAdd);
        setButton(button, state.itemIds.has(id) ? 'in-cart' : state.bundledItemIds.has(id) ? 'in-bundle' : 'add');
    });
}

document.addEventListener('click', async (event) => {
    const button = event.target.closest('[data-av-cart-add]');
    if (!button) return;
    if (button.dataset.avCartState && button.dataset.avCartState !== 'add') {
        location.href = '/carrito';
        return;
    }
    if (button.getAttribute('aria-busy') === 'true') return;

    button.setAttribute('aria-busy', 'true');
    const result = await send('POST', '/api/carrito/elementos', { itemId: Number(button.dataset.avCartAdd) });
    button.removeAttribute('aria-busy');
    if (!result.ok) {
        failure(result, 'No se pudo agregar. Intenta de nuevo.');
        return;
    }
    applySummary(result.data.summary, { bump: result.data.changed });
    toast(result.data.message, { icon: 'bi-bag-check', action: viewCart });
});

/** Para el armador de paquetes (catalog.js). Devuelve { ok }. */
async function addBundle({ category, bundle, items, replace = null }) {
    const result = await send('POST', '/api/carrito/paquetes', { category, bundle, items, replace });
    if (!result.ok) {
        failure(result, 'No se pudo agregar el paquete. Intenta de nuevo.');
        return { ok: false };
    }
    applySummary(result.data.summary, { bump: true });
    if (replace) {
        // Se vuelve a /carrito: el aviso se muestra al llegar.
        try { sessionStorage.setItem(PENDING_TOAST, result.data.message); } catch { /* sin almacenamiento */ }
    } else {
        toast(result.data.message, { icon: 'bi-bag-check', delay: 5000, action: viewCart });
    }
    return { ok: true };
}

// ===== Página /carrito =====
const page = document.querySelector('[data-av-cart-page]');

async function refreshPage() {
    try {
        const response = await fetch('/carrito', { headers: { Accept: 'text/html' }, credentials: 'same-origin' });
        if (!response.ok) throw new Error(String(response.status));
        const html = new DOMParser().parseFromString(await response.text(), 'text/html');
        const fresh = html.querySelector('[data-av-cart-page]');
        if (fresh) page.replaceChildren(...fresh.childNodes);
    } catch {
        location.reload();
    }
}

if (page) {
    page.addEventListener('submit', async (event) => {
        const form = event.target.closest('[data-av-cart-remove]');
        if (!form) return;
        event.preventDefault();
        const line = form.closest('[data-av-cart-line]');
        line?.classList.add('is-leaving');
        const result = await send('DELETE', `/api/carrito/lineas/${form.dataset.avCartRemove}`);
        if (!result.ok && result.status !== 404) {
            line?.classList.remove('is-leaving');
            failure(result, 'No se pudo quitar. Intenta de nuevo.');
            return;
        }
        applySummary(result.data.summary);
        toast(result.data.message || 'Quitado del carrito', { icon: 'bi-trash3' });
        // Deja terminar la salida y vuelve a pintar el resumen con los totales del servidor.
        setTimeout(refreshPage, reduceMotion.matches ? 0 : 220);
    });

    // «Cambiar selección» (7A): abre el armador con el paquete marcado; al confirmar, reemplaza la línea.
    page.addEventListener('click', (event) => {
        const change = event.target.closest('[data-av-cart-change]');
        if (!change) return;
        event.preventDefault();
        const { category, bundle } = change.dataset;
        try {
            sessionStorage.setItem(`av-paquete:${category}:${bundle}`, change.dataset.components || '[]');
            sessionStorage.setItem(`av-paquete-cambiar:${category}:${bundle}`, change.dataset.avCartChange);
        } catch {
            // Sin sessionStorage: se abre el armador vacío y se agrega como paquete nuevo.
        }
        location.href = change.href;
    });
}

window.av = Object.assign(window.av ?? {}, { cart: { sync, addBundle, applySummary } });
sync(document);

try {
    const pending = sessionStorage.getItem(PENDING_TOAST);
    if (pending && page) {
        sessionStorage.removeItem(PENDING_TOAST);
        toast(pending, { icon: 'bi-bag-check', delay: 5000 });
    }
} catch { /* sin almacenamiento */ }
