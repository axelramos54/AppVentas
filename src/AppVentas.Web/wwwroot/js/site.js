// site.js · F1/B1.4 · Comportamiento común del sitio (módulo, JavaScript vanilla).
// - Tema: localStorage "av-theme" = auto | light | dark (el script del <head> lo aplica antes de pintar).
// - Chips: [data-av-chip] alterna aria-pressed.
// - Toasts: window.av.toast(mensaje, { icon }) y botones [data-av-toast="mensaje"].
// B2.2: aparición al entrar en pantalla ([data-av-reveal]), estantes con flechas ([data-av-shelf]) y
//       analítica de clics ([data-av-track] → POST /api/analitica con sendBeacon, sin bloquear la navegación).

const THEME_KEY = 'av-theme';
const darkQuery = window.matchMedia('(prefers-color-scheme: dark)');
const themeIcons = { auto: 'bi-circle-half', light: 'bi-sun', dark: 'bi-moon-stars' };

function readThemeChoice() {
    try {
        const saved = localStorage.getItem(THEME_KEY);
        return saved === 'light' || saved === 'dark' ? saved : 'auto';
    } catch {
        return 'auto';
    }
}

function resolveTheme(choice) {
    return choice === 'auto' ? (darkQuery.matches ? 'dark' : 'light') : choice;
}

function applyTheme(choice) {
    document.documentElement.setAttribute('data-bs-theme', resolveTheme(choice));

    document.querySelectorAll('[data-av-theme-set]').forEach((button) => {
        button.setAttribute('aria-pressed', String(button.dataset.avThemeSet === choice));
        button.classList.toggle('active', button.dataset.avThemeSet === choice);
    });

    document.querySelectorAll('[data-av-theme-icon]').forEach((icon) => {
        icon.className = `bi ${themeIcons[choice]}`;
    });
}

function setThemeChoice(choice) {
    try {
        if (choice === 'auto') {
            localStorage.removeItem(THEME_KEY);
        } else {
            localStorage.setItem(THEME_KEY, choice);
        }
    } catch {
        // Sin almacenamiento (modo privado estricto): el tema solo dura esta página.
    }
    applyTheme(choice);
}

document.addEventListener('click', (event) => {
    const themeButton = event.target.closest('[data-av-theme-set]');
    if (themeButton) {
        setThemeChoice(themeButton.dataset.avThemeSet);
        return;
    }

    const chip = event.target.closest('[data-av-chip]');
    if (chip) {
        chip.setAttribute('aria-pressed', String(chip.getAttribute('aria-pressed') !== 'true'));
        return;
    }

    const toastButton = event.target.closest('[data-av-toast]');
    if (toastButton) {
        toast(toastButton.dataset.avToast);
    }
});

// En "auto", sigue los cambios del sistema sin recargar.
darkQuery.addEventListener('change', () => {
    if (readThemeChoice() === 'auto') {
        applyTheme('auto');
    }
});

// También entre pestañas.
window.addEventListener('storage', (event) => {
    if (event.key === THEME_KEY) {
        applyTheme(readThemeChoice());
    }
});

/** Muestra un toast breve (éxito o aviso). Texto corto, sin signos de exclamación (§1.6). */
/** action: { text, href } añade un enlace al final (B3.2: «Ver carrito»). */
export function toast(message, { icon = 'bi-check-circle', delay = 3500, action = null } = {}) {
    const region = document.querySelector('[data-av-toasts]');
    if (!region || !message || !window.bootstrap) {
        return;
    }

    const element = document.createElement('div');
    element.className = 'toast av-toast';
    element.setAttribute('role', 'status');

    const body = document.createElement('div');
    body.className = 'toast-body';
    const iconElement = document.createElement('i');
    iconElement.className = `bi ${icon}`;
    iconElement.setAttribute('aria-hidden', 'true');
    const text = document.createElement('span');
    text.textContent = message;
    body.append(iconElement, text);
    if (action?.href && action?.text) {
        const link = document.createElement('a');
        link.className = 'av-toast-action';
        link.href = action.href;
        link.textContent = action.text;
        body.append(link);
    }
    element.append(body);
    region.append(element);

    element.addEventListener('hidden.bs.toast', () => element.remove());
    new window.bootstrap.Toast(element, { delay }).show();
}

window.av = Object.assign(window.av ?? {}, { toast, copy: (text) => copyText(text), setTheme: setThemeChoice, track: (data) => sendEvent(data) });

applyTheme(readThemeChoice());

// Toast enviado por el servidor tras una redirección (TempData "av-toast", B1.5).
const initialToast = document.querySelector('[data-av-initial-toast]');
if (initialToast) {
    // B2.7: «bi-ícono|mensaje» elige el ícono (p. ej., un aviso de error tras un POST del admin).
    const [, icon, message] = /^(bi-[a-z0-9-]+)\|([\s\S]*)$/.exec(initialToast.dataset.avInitialToast) ?? [null, undefined, initialToast.dataset.avInitialToast];
    toast(message, icon ? { icon } : undefined);
}

// ===== B2.2 · Aparición al entrar en pantalla =====
// Solo se ocultan las secciones que todavía no se ven: lo visible al cargar nunca parpadea.
// Una sola vez por sección; con "reducir movimiento" el CSS deja solo un cambio de opacidad.
function setupReveal() {
    const targets = [...document.querySelectorAll('[data-av-reveal]')];
    if (!targets.length || !('IntersectionObserver' in window)) {
        return;
    }

    const observer = new IntersectionObserver((entries) => {
        entries.forEach((entry) => {
            if (entry.isIntersecting) {
                entry.target.classList.remove('av-reveal-pending');
                observer.unobserve(entry.target);
            }
        });
    }, { rootMargin: '0px 0px -10% 0px', threshold: 0.05 });

    targets.forEach((target) => {
        if (target.getBoundingClientRect().top > window.innerHeight) {
            target.classList.add('av-reveal-pending');
            observer.observe(target);
        }
    });
}

// ===== B2.2 · Estantes =====
// Flechas: desplazan casi un ancho visible; se desactivan en los extremos.
function setupShelves() {
    document.querySelectorAll('[data-av-shelf]').forEach((shelf) => {
        const track = shelf.querySelector('[data-av-shelf-track]');
        const prev = shelf.querySelector('[data-av-shelf-prev]');
        const next = shelf.querySelector('[data-av-shelf-next]');
        if (!track || !prev || !next) {
            return;
        }

        const update = () => {
            const max = track.scrollWidth - track.clientWidth - 2;
            prev.disabled = track.scrollLeft <= 2;
            next.disabled = track.scrollLeft >= max;
        };
        const reduceMotion = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        const move = (direction) => track.scrollBy({
            left: direction * Math.max(track.clientWidth * 0.85, 160),
            behavior: reduceMotion ? 'auto' : 'smooth',
        });

        prev.addEventListener('click', () => move(-1));
        next.addEventListener('click', () => move(1));
        track.addEventListener('scroll', update, { passive: true });
        window.addEventListener('resize', update, { passive: true });
        update();
    });
}

// ===== B2.2 · Analítica de clics =====
// [data-av-track="Tipo"] + data-av-track-category / data-av-track-item. El servidor valida el tipo.
function track(element) {
    const type = element.dataset.avTrack;
    if (!type) {
        return;
    }

    sendEvent({
        type,
        category: element.dataset.avTrackCategory || null,
        item: element.dataset.avTrackItem || null,
        action: element.dataset.avTrackAction || null,
    });
}

// También desde otros módulos (B2.6, armado de paquetes): window.av.track({ type, category, item, bundle }).
function sendEvent(data) {
    const payload = JSON.stringify(data);
    try {
        const blob = new Blob([payload], { type: 'application/json' });
        if (!navigator.sendBeacon?.('/api/analitica', blob)) {
            fetch('/api/analitica', { method: 'POST', body: payload, headers: { 'Content-Type': 'application/json' }, keepalive: true })
                .catch(() => {});
        }
    } catch {
        // La analítica nunca interrumpe la navegación.
    }
}

document.addEventListener('click', (event) => {
    const tracked = event.target.closest('[data-av-track]');
    if (tracked) {
        track(tracked);
    }
});

setupReveal();
setupShelves();

// ===== B3.3 · Copiar, compartir, imprimir y envío único =====
// [data-av-copy="texto"] copia al portapapeles (data-av-copy-done = mensaje del toast).
// [data-av-share-link="url"] se muestra solo si el dispositivo puede compartir.
// [data-av-print] abre la impresión. [data-av-once="Texto…"] desactiva el botón de su formulario al enviarlo.
async function copyText(text) {
    try {
        await navigator.clipboard.writeText(text);
        return true;
    } catch {
        const area = Object.assign(document.createElement('textarea'), { value: text, readOnly: true });
        area.style.cssText = 'position:fixed;opacity:0';
        document.body.append(area);
        area.select();
        const ok = document.execCommand('copy');
        area.remove();
        return ok;
    }
}

for (const share of document.querySelectorAll('[data-av-share-link]')) {
    if (navigator.share) share.hidden = false;
}

document.addEventListener('click', async (event) => {
    const copy = event.target.closest('[data-av-copy]');
    if (copy) {
        const ok = await copyText(copy.dataset.avCopy);
        toast(ok ? (copy.dataset.avCopyDone ?? 'Copiado') : 'No se pudo copiar', { icon: ok ? 'bi-check-circle' : 'bi-exclamation-circle' });
        return;
    }

    const share = event.target.closest('[data-av-share-link]');
    if (share) {
        try {
            await navigator.share({ title: share.dataset.avShareTitle, url: share.dataset.avShareLink });
        } catch { /* cancelado */ }
        return;
    }

    if (event.target.closest('[data-av-print]')) {
        window.print();
    }
});

document.addEventListener('submit', (event) => {
    const button = event.target.querySelector('[data-av-once]');
    if (!button || event.defaultPrevented) return;
    if (event.target.dataset.avSubmitting) {
        event.preventDefault(); // segundo clic: el primero ya va en camino
        return;
    }
    event.target.dataset.avSubmitting = '1';
    button.setAttribute('aria-disabled', 'true');
    button.classList.add('is-busy');
    button.dataset.avOnceText = button.textContent;
    button.textContent = button.dataset.avOnce;
});

// Al volver con «Atrás» (bfcache), el formulario se puede enviar otra vez.
window.addEventListener('pageshow', (event) => {
    if (!event.persisted) return;
    for (const form of document.querySelectorAll('form[data-av-submitting]')) {
        delete form.dataset.avSubmitting;
        const button = form.querySelector('[data-av-once]');
        if (button?.dataset.avOnceText) {
            button.textContent = button.dataset.avOnceText;
            button.classList.remove('is-busy');
            button.removeAttribute('aria-disabled');
        }
    }
});
