// site.js · F1/B1.4 · Comportamiento común del sitio (módulo, JavaScript vanilla).
// - Tema: localStorage "av-theme" = auto | light | dark (el script del <head> lo aplica antes de pintar).
// - Chips: [data-av-chip] alterna aria-pressed.
// - Toasts: window.av.toast(mensaje, { icon }) y botones [data-av-toast="mensaje"].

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
export function toast(message, { icon = 'bi-check-circle', delay = 3500 } = {}) {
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
    element.append(body);
    region.append(element);

    element.addEventListener('hidden.bs.toast', () => element.remove());
    new window.bootstrap.Toast(element, { delay }).show();
}

window.av = Object.assign(window.av ?? {}, { toast, setTheme: setThemeChoice });

applyTheme(readThemeChoice());

// Toast enviado por el servidor tras una redirección (TempData "av-toast", B1.5).
const initialToast = document.querySelector('[data-av-initial-toast]');
if (initialToast) {
    toast(initialToast.dataset.avInitialToast);
}
