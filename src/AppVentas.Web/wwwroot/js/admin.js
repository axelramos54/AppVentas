// admin.js · F1/B1.6 · Barra lateral de /admin (módulo, JavaScript vanilla).
// - Escritorio (≥ 992 px): contraer/expandir a íconos; se recuerda en localStorage "av-sidebar".
//   El script del <head> (_AvHead) aplica el estado guardado antes de pintar.
// - Móvil y tableta: panel deslizable con fondo desenfocado; Esc, el fondo o un enlace lo cierran.

const STORAGE_KEY = 'av-sidebar';
const desktop = window.matchMedia('(min-width: 992px)');
const root = document.documentElement;
const sidebar = document.querySelector('[data-av-sidebar]');
const backdrop = document.querySelector('[data-av-sidebar-backdrop]');
const collapseButton = document.querySelector('[data-av-sidebar-collapse]');
const openButton = document.querySelector('[data-av-sidebar-open]');
let lastFocus = null;

function isCollapsed() {
    return root.getAttribute('data-av-sidebar') === 'collapsed';
}

function syncCollapseButton() {
    if (!collapseButton) return;
    const collapsed = isCollapsed();
    collapseButton.setAttribute('aria-expanded', String(!collapsed));
    collapseButton.setAttribute('aria-label', collapsed ? 'Expandir la barra lateral' : 'Contraer la barra lateral');
}

function setCollapsed(collapsed) {
    if (collapsed) {
        root.setAttribute('data-av-sidebar', 'collapsed');
    } else {
        root.removeAttribute('data-av-sidebar');
    }
    try {
        localStorage.setItem(STORAGE_KEY, collapsed ? 'collapsed' : 'expanded');
    } catch {
        // Sin almacenamiento: el estado solo dura esta página.
    }
    syncCollapseButton();
}

function openDrawer() {
    if (!sidebar || desktop.matches) return;
    lastFocus = document.activeElement;
    sidebar.classList.add('is-open');
    backdrop?.removeAttribute('hidden');
    document.body.classList.add('av-sidebar-locked');
    openButton?.setAttribute('aria-expanded', 'true');
    sidebar.querySelector('a, button')?.focus();
}

function closeDrawer() {
    if (!sidebar?.classList.contains('is-open')) return;
    sidebar.classList.remove('is-open');
    backdrop?.setAttribute('hidden', '');
    document.body.classList.remove('av-sidebar-locked');
    openButton?.setAttribute('aria-expanded', 'false');
    (lastFocus ?? openButton)?.focus();
}

collapseButton?.addEventListener('click', () => setCollapsed(!isCollapsed()));
openButton?.addEventListener('click', openDrawer);
document.querySelector('[data-av-sidebar-close]')?.addEventListener('click', closeDrawer);
backdrop?.addEventListener('click', closeDrawer);
sidebar?.addEventListener('click', (event) => {
    if (event.target.closest('a')) closeDrawer();
});

document.addEventListener('keydown', (event) => {
    if (event.key !== 'Escape' || !sidebar?.classList.contains('is-open')) return;
    closeDrawer();
});

// Mantiene el foco dentro del panel abierto (Tab / Shift+Tab).
sidebar?.addEventListener('keydown', (event) => {
    if (event.key !== 'Tab' || !sidebar.classList.contains('is-open')) return;
    const focusable = [...sidebar.querySelectorAll('a[href], button:not([disabled])')].filter((el) => el.offsetParent !== null);
    if (focusable.length === 0) return;
    const first = focusable[0];
    const last = focusable[focusable.length - 1];
    if (event.shiftKey && document.activeElement === first) {
        event.preventDefault();
        last.focus();
    } else if (!event.shiftKey && document.activeElement === last) {
        event.preventDefault();
        first.focus();
    }
});

// Al pasar a escritorio, el panel móvil se cierra.
desktop.addEventListener('change', (event) => {
    if (event.matches) closeDrawer();
});

syncCollapseButton();
