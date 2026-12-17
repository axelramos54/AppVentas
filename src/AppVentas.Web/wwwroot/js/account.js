// account.js · F4/B4.1 · Inicio de sesión y registro (módulo, JavaScript vanilla).
// - [data-av-password-toggle]: muestra u oculta la contraseña del campo vecino (aria-pressed y aria-label cambian).
// - [data-av-strength-input]: indicador de fortaleza (solo una ayuda: las reglas reales las valida el servidor).
//   Colores fríos (es información, no un control); el texto va en una región aria-live.

const COMMON = ['1234', 'qwerty', 'password', 'contraseña', 'contrasena', 'abc', 'teamo', 'admin', 'mexico', 'appventas'];

/** Nivel 0–4 a partir de la longitud, la variedad de caracteres y patrones obvios. */
export function strengthLevel(value, minLength) {
    if (!value) return 0;
    if (value.length < minLength) return 1;

    let score = 2;
    const kinds = [/[a-záéíóúñü]/, /[A-ZÁÉÍÓÚÑÜ]/, /\d/, /[^\wáéíóúñüÁÉÍÓÚÑÜ]/].filter((re) => re.test(value)).length;
    if (value.length >= minLength + 4) score += 1;
    if (kinds >= 3 || value.includes(' ')) score += 1;

    const lower = value.toLowerCase();
    if (COMMON.some((word) => lower.includes(word)) || new Set(lower).size <= 3) score -= 1;
    return Math.max(1, Math.min(4, score));
}

const LABELS = ['', 'Muy corta', 'Aceptable', 'Buena', 'Muy buena'];

function initToggles() {
    document.querySelectorAll('[data-av-password-toggle]').forEach((button) => {
        const input = button.closest('[data-av-password]')?.querySelector('input');
        if (!input) return;
        button.addEventListener('click', () => {
            const show = input.type === 'password';
            input.type = show ? 'text' : 'password';
            button.setAttribute('aria-pressed', String(show));
            button.setAttribute('aria-label', show ? 'Ocultar contraseña' : 'Mostrar contraseña');
            button.querySelector('i')?.classList.replace(show ? 'bi-eye' : 'bi-eye-slash', show ? 'bi-eye-slash' : 'bi-eye');
            input.focus();
        });
    });
}

function initStrength() {
    const input = document.querySelector('[data-av-strength-input]');
    const meter = document.querySelector('[data-av-strength]');
    const label = document.querySelector('[data-av-strength-label]');
    if (!input || !meter || !label) return;

    const minLength = Number(input.dataset.minLength) || 8;
    const update = () => {
        const level = strengthLevel(input.value, minLength);
        meter.dataset.level = String(level);
        label.textContent = level === 0 ? '' : `Seguridad: ${LABELS[level]}`;
    };
    input.addEventListener('input', update);
    update();
}

initToggles();
initStrength();
