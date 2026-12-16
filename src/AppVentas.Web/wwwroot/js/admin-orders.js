// admin-orders.js · F3/B3.4 · Pedidos en el admin (módulo, JavaScript vanilla).
// - filtros que se aplican al cambiar;
// - diálogos de las acciones de estado (motivos rápidos) y confirmación de «enlace nuevo»;
// - entrega por línea: cambia entre archivo, clave y enlace (solo se envía el campo visible) y revisa el tamaño antes de subir;
// - claves ocultas (6A): «Mostrar» las pide al servidor, que registra quién y cuándo; «Copiar» aparece después.

const toast = (message, options) => window.av?.toast?.(message, options);

/* ===== Filtros ===== */
document.querySelectorAll('[data-av-autosubmit]').forEach((input) => {
    input.addEventListener('change', () => input.form?.requestSubmit());
});

/* ===== Diálogos de acciones ===== */
document.addEventListener('click', (event) => {
    const opener = event.target.closest('[data-av-open-dialog]');
    if (opener) {
        const dialog = document.getElementById(opener.dataset.avOpenDialog);
        if (dialog?.showModal) {
            dialog.showModal();
            dialog.querySelector('textarea')?.focus();
        }
        return;
    }

    if (event.target.closest('[data-av-close-dialog]')) {
        event.target.closest('dialog')?.close();
        return;
    }

    const reason = event.target.closest('[data-av-reason]');
    if (reason) {
        const area = reason.closest('form')?.querySelector('textarea[name="comentario"]');
        if (!area) return;
        area.value = reason.dataset.avReason;
        reason.parentElement.querySelectorAll('[data-av-reason]').forEach((b) => b.setAttribute('aria-pressed', String(b === reason)));
        area.focus();
    }
});

// Cerrar al hacer clic fuera del contenido.
document.querySelectorAll('dialog.av-order-dialog').forEach((dialog) => {
    dialog.addEventListener('click', (event) => { if (event.target === dialog) dialog.close(); });
});

/* ===== Confirmación simple (enlace nuevo) ===== */
let confirmDialog;
function askConfirm(message, okLabel) {
    if (!confirmDialog) {
        confirmDialog = document.createElement('dialog');
        confirmDialog.className = 'av-dialog av-confirm';
        confirmDialog.setAttribute('aria-labelledby', 'av-confirm-text');
        confirmDialog.innerHTML = `
            <form method="dialog" class="av-dialog-inner">
                <p id="av-confirm-text" class="mb-4"></p>
                <div class="av-dialog-actions">
                    <button type="submit" value="cancel" class="btn av-btn-secondary">Cancelar</button>
                    <button type="submit" value="ok" class="btn btn-primary" data-av-confirm-ok></button>
                </div>
            </form>`;
        document.body.append(confirmDialog);
    }
    confirmDialog.querySelector('#av-confirm-text').textContent = message;
    confirmDialog.querySelector('[data-av-confirm-ok]').textContent = okLabel || 'Confirmar';
    confirmDialog.returnValue = '';
    confirmDialog.showModal();
    confirmDialog.querySelector('[value="cancel"]').focus();
    return new Promise((resolve) => confirmDialog.addEventListener('close', () => resolve(confirmDialog.returnValue === 'ok'), { once: true }));
}

document.addEventListener('submit', async (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement)) return;

    if (form.dataset.avConfirm && !form.dataset.avConfirmed) {
        event.preventDefault();
        if (await askConfirm(form.dataset.avConfirm, form.dataset.avConfirmOk)) {
            form.dataset.avConfirmed = 'true';
            form.requestSubmit();
        }
        return;
    }

    // Tamaño máximo antes de subir: evita esperar una subida que el servidor va a rechazar.
    const max = Number(form.dataset.avMaxBytes || 0);
    if (max > 0) {
        const input = [...form.querySelectorAll('input[type="file"]')].find((i) => !i.closest('[hidden]') && i.files?.length);
        const file = input?.files[0];
        if (file && file.size > max) {
            event.preventDefault();
            event.stopImmediatePropagation();
            const mb = (max / 1048576).toLocaleString('es-MX', { maximumFractionDigits: 1 });
            toast(`El archivo pesa más de ${mb} MB.${form.matches('[data-av-delivery-form]') ? ' Usa un enlace externo.' : ''}`, { icon: 'bi-exclamation-circle' });
        }
    }
}, { capture: true });

/* ===== Modo de entrega ===== */
function applyMode(form) {
    const checked = form.querySelector('[data-av-delivery-mode]:checked');
    if (!checked) return;
    form.querySelectorAll('[data-av-mode-field]').forEach((field) => {
        const active = field.dataset.avModeField === checked.value;
        field.hidden = !active;
        field.querySelectorAll('input, textarea').forEach((input) => { input.disabled = !active; });
    });
}

document.querySelectorAll('[data-av-delivery-form]').forEach((form) => {
    applyMode(form);
    form.addEventListener('change', (event) => {
        if (event.target.matches('[data-av-delivery-mode]')) {
            applyMode(form);
            form.querySelector('[data-av-mode-field]:not([hidden]) input, [data-av-mode-field]:not([hidden]) textarea')?.focus();
        }
    });
});

/* ===== Claves (6A) ===== */
document.addEventListener('click', async (event) => {
    const reveal = event.target.closest('[data-av-reveal]');
    if (reveal) {
        const box = reveal.closest('[data-av-key]');
        const value = box.querySelector('[data-av-key-value]');
        if (value.classList.contains('is-revealed')) {
            value.textContent = '••••••••••';
            value.classList.remove('is-revealed');
            value.setAttribute('aria-label', 'Clave oculta');
            reveal.innerHTML = '<i class="bi bi-eye" aria-hidden="true"></i> Mostrar';
            box.querySelector('[data-av-key-copy]').hidden = true;
            delete box.dataset.avKeyText;
            return;
        }

        const body = new FormData(document.querySelector('[data-av-reveal-token]') ?? undefined);
        reveal.disabled = true;
        try {
            const response = await fetch(reveal.dataset.avReveal, { method: 'POST', body, headers: { Accept: 'application/json' }, credentials: 'same-origin' });
            const data = await response.json().catch(() => ({}));
            if (!response.ok) throw new Error(data.message || 'No se pudo mostrar la clave.');
            value.textContent = data.value;
            value.classList.add('is-revealed');
            value.removeAttribute('aria-label');
            box.dataset.avKeyText = data.value;
            reveal.innerHTML = '<i class="bi bi-eye-slash" aria-hidden="true"></i> Ocultar';
            box.querySelector('[data-av-key-copy]').hidden = false;
        } catch (error) {
            toast(error.message, { icon: 'bi-exclamation-circle' });
        } finally {
            reveal.disabled = false;
        }
        return;
    }

    const copy = event.target.closest('[data-av-key-copy]');
    if (copy) {
        const text = copy.closest('[data-av-key]')?.dataset.avKeyText;
        if (!text) return;
        try {
            await navigator.clipboard.writeText(text);
            toast('Clave copiada');
        } catch {
            toast('No se pudo copiar', { icon: 'bi-exclamation-circle' });
        }
    }
});

/* ===== Enlace nuevo (7A) ===== */
// La página llega por POST a …/enlace: la dirección vuelve a la del pedido para que recargar no falle (el enlace no se vuelve a mostrar).
if (document.querySelector('[data-av-new-link]') && location.pathname.endsWith('/enlace')) {
    history.replaceState(null, '', location.pathname.replace(/\/enlace$/, ''));
}
