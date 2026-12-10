// dev.js · F1/B1.2 · Botones "Probar" y "Probar todo" del hub /dev.
// Llama a POST /dev/probar con el token antiforgery y actualiza la página con el resultado.

const STATUS = {
    Ok: { css: 'av-status av-status--done', icon: 'bi-check-circle', text: 'Correcto' },
    Warning: { css: 'av-status av-status--todo', icon: 'bi-exclamation-triangle', text: 'Advertencia' },
    Fail: { css: 'av-status av-status--rejected', icon: 'bi-x-circle', text: 'Falló' },
};

const timeFormat = new Intl.DateTimeFormat('es-MX', {
    timeZone: 'America/Mexico_City',
    day: '2-digit', month: '2-digit', year: 'numeric',
    hour: '2-digit', minute: '2-digit', second: '2-digit', hour12: false,
});

function antiforgeryToken() {
    const input = document.querySelector('#dev-antiforgery input[name="__RequestVerificationToken"]');
    return input ? input.value : '';
}

function showAlert(message) {
    const alert = document.getElementById('dev-alert');
    if (!alert) return;
    alert.textContent = message;
    alert.classList.toggle('d-none', !message);
}

function badge(status) {
    const info = STATUS[status] ?? { css: 'av-status av-status--pending', icon: 'bi-circle', text: 'Sin ejecutar' };
    const span = document.createElement('span');
    span.className = `${info.css} dev-badge`;
    span.dataset.devStatus = status;
    const icon = document.createElement('i');
    icon.className = `bi ${info.icon}`;
    icon.setAttribute('aria-hidden', 'true');
    span.append(icon, ` ${info.text}`);
    return span;
}

function renderResult(result) {
    const row = document.querySelector(`[data-check-row="${CSS.escape(result.checkId)}"]`);
    if (!row) return;
    row.querySelector('[data-field="status"]').replaceChildren(badge(result.status));
    row.querySelector('[data-field="message"]').textContent = result.message;
    row.querySelector('[data-field="meta"]').textContent =
        `· ${result.durationMs} ms · ${timeFormat.format(new Date(result.ranAtUtc))}`;
    const details = row.querySelector('[data-field="details"]');
    details.textContent = result.details ?? '';
    details.classList.toggle('d-none', !result.details);
}

async function run(button) {
    const body = new URLSearchParams();
    if (button.dataset.block) body.set('bloque', button.dataset.block);
    if (button.dataset.check) body.set('check', button.dataset.check);

    button.setAttribute('aria-busy', 'true');
    button.disabled = true;
    showAlert('');
    try {
        const response = await fetch('/dev/probar', {
            method: 'POST',
            headers: { RequestVerificationToken: antiforgeryToken() },
            body,
        });
        if (!response.ok) throw new Error(`El servidor respondió ${response.status}.`);
        const report = await response.json();

        if (button.hasAttribute('data-dev-reload') || !button.dataset.check) {
            // "Probar todo": recarga para actualizar también el estado agregado.
            window.location.reload();
            return;
        }
        report.results.forEach(renderResult);
    } catch (error) {
        showAlert(`No se pudo ejecutar la prueba. ${error.message}`);
    } finally {
        button.removeAttribute('aria-busy');
        button.disabled = false;
    }
}

document.addEventListener('click', (event) => {
    const button = event.target.closest('[data-dev-run]');
    if (button) run(button);
});
