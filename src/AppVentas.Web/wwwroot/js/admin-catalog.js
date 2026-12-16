// admin-catalog.js · F2/B2.7 · Administración del catálogo (módulo, JavaScript vanilla).
// Todo funciona sin JavaScript (formularios normales); esto solo lo hace más ágil:
// - confirmación antes de desactivar (form[data-av-confirm]);
// - interruptores de botones sin recargar (fetch con Accept JSON);
// - filtros que se aplican al cambiar; resalta la fila a la que se regresa (#id);
// - slug y clave generados del nombre; aviso al cambiar una dirección publicada; vista previa de la imagen;
// - vista previa del grid (iframes a escala) al elegir S/M/L;
// - vista previa del botón y selector de íconos con buscador (lista leída del CSS de Bootstrap Icons).

const toast = (message, options) => window.av?.toast?.(message, options);

/* ===== Utilidades ===== */

function slugify(text, separator = '-') {
    return (text ?? '')
        .normalize('NFD').replace(/[̀-ͯ]/g, '')
        .toLowerCase().replace(/ñ/g, 'n')
        .replace(/[^a-z0-9]+/g, separator)
        .replace(new RegExp(`^\\${separator}+|\\${separator}+$`, 'g'), '');
}

async function postForm(form) {
    const response = await fetch(form.action, {
        method: 'POST',
        body: new FormData(form),
        headers: { Accept: 'application/json' },
        credentials: 'same-origin',
    });
    let data = {};
    try { data = await response.json(); } catch { /* sin cuerpo */ }
    if (!response.ok) throw new Error(data.message || 'No se pudo guardar. Intenta de nuevo.');
    return data;
}

/* ===== Confirmación (decisión 2A: desactivar siempre pregunta) ===== */

let confirmDialog;
function ensureConfirmDialog() {
    if (confirmDialog) return confirmDialog;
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
    return confirmDialog;
}

function askConfirm(message, okLabel) {
    const dialog = ensureConfirmDialog();
    dialog.querySelector('#av-confirm-text').textContent = message;
    dialog.querySelector('[data-av-confirm-ok]').textContent = okLabel || 'Confirmar';
    dialog.returnValue = '';
    dialog.showModal();
    dialog.querySelector('[value="cancel"]').focus();
    return new Promise((resolve) => dialog.addEventListener('close', () => resolve(dialog.returnValue === 'ok'), { once: true }));
}

document.addEventListener('submit', async (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || !form.dataset.avConfirm || form.dataset.avConfirmed) return;
    event.preventDefault();
    if (await askConfirm(form.dataset.avConfirm, form.dataset.avConfirmOk)) {
        form.dataset.avConfirmed = 'true';
        form.requestSubmit();
    }
});

/* ===== Interruptores de botones (sin recargar) ===== */

document.addEventListener('submit', async (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement) || !form.matches('[data-av-switch-form]')) return;
    if (form.matches('[data-av-switch-reload]')) return; // envío normal: la página vuelve con el estado recalculado
    event.preventDefault();
    const button = form.querySelector('[data-av-switch]');
    const input = form.querySelector('input[name="activo"]');
    const turningOn = input.value === 'true';
    button.disabled = true;
    try {
        const data = await postForm(form);
        button.setAttribute('aria-checked', String(turningOn));
        input.value = String(!turningOn);
        form.closest('tr')?.classList.toggle('is-inactive', !turningOn);
        if (data.message) toast(data.message);
    } catch (error) {
        toast(error.message, { icon: 'bi-exclamation-circle', delay: 6000 });
    } finally {
        button.disabled = false;
    }
});

/* ===== Filtros y fila resaltada ===== */

document.querySelectorAll('[data-av-autosubmit]').forEach((input) => {
    input.addEventListener('change', () => input.form?.requestSubmit());
});

function flashRow() {
    const id = decodeURIComponent(location.hash.slice(1));
    const row = id && document.getElementById(id);
    if (!row || !row.matches('tr')) return;
    row.classList.add('is-flash');
    row.scrollIntoView({ block: 'center', behavior: 'instant' });
    row.addEventListener('animationend', () => row.classList.remove('is-flash'), { once: true });
}
flashRow();

/* ===== Formularios con slug e imagen (categoría, elemento, paquete) ===== */

// También en los formularios de elemento y paquete (slug e imagen).
const categoryForm = document.querySelector('[data-av-category-form], [data-av-item-form], [data-av-bundle-form]');
if (categoryForm) {
    const name = categoryForm.querySelector('[data-av-slug-source]');
    const slug = categoryForm.querySelector('[data-av-slug]');
    const warning = categoryForm.querySelector('[data-av-slug-warning]');
    const original = categoryForm.dataset.originalSlug || '';
    let slugTouched = Boolean(slug?.value);

    slug?.addEventListener('input', () => {
        slugTouched = slug.value.length > 0;
        if (warning) warning.hidden = !original || slugify(slug.value) === original || slug.value === '';
    });
    slug?.addEventListener('blur', () => { if (slug.value) slug.value = slugify(slug.value); });
    name?.addEventListener('input', () => {
        if (!original && !slugTouched && slug) slug.placeholder = slugify(name.value) || 'se genera del nombre';
    });

    // Vista previa de la imagen elegida (antes de subirla).
    const file = categoryForm.querySelector('[data-av-image-input]');
    const preview = categoryForm.querySelector('[data-av-image-preview]');
    const fileName = categoryForm.querySelector('[data-av-image-name]');
    file?.addEventListener('change', () => {
        const chosen = file.files?.[0];
        if (!chosen || !preview) return;
        const img = document.createElement('img');
        img.alt = 'Imagen nueva (se guarda al guardar los cambios)';
        img.src = URL.createObjectURL(chosen);
        preview.replaceChildren(img);
        if (fileName) {
            fileName.hidden = false;
            fileName.textContent = `${chosen.name} · se guarda al guardar los cambios`;
        }
    });

    // Vista previa del grid: iframes al ancho real (1200 y 375 px) reducidos a escala.
    const previewBox = categoryForm.querySelector('[data-av-grid-preview]');
    if (previewBox) {
        const viewports = [...previewBox.querySelectorAll('[data-av-preview-viewport]')];
        const fit = () => viewports.forEach((viewport) => {
            const width = Number(viewport.dataset.width);
            const scale = Math.min(1, viewport.clientWidth / width);
            const iframe = viewport.querySelector('iframe');
            iframe.style.width = `${width}px`;
            iframe.style.transform = `scale(${scale})`;
            viewport.style.height = `${Math.round(iframe.offsetHeight * scale)}px`;
        });
        new ResizeObserver(fit).observe(previewBox);
        categoryForm.querySelectorAll('[data-av-grid-size]').forEach((radio) => {
            radio.addEventListener('change', () => {
                previewBox.querySelectorAll('[data-av-preview-iframe]').forEach((iframe) => {
                    iframe.src = `${previewBox.dataset.src}?tam=${encodeURIComponent(radio.value)}`;
                });
            });
        });
        fit();
    }
}

/* ===== Formulario de atributo: clave desde la etiqueta (solo al crear) ===== */

const keySource = document.querySelector('[data-av-key-source]');
const keyInput = document.querySelector('[data-av-key]');
if (keySource && keyInput) {
    let keyTouched = Boolean(keyInput.value);
    keyInput.addEventListener('input', () => { keyTouched = keyInput.value.length > 0; });
    keySource.addEventListener('input', () => {
        if (!keyTouched) keyInput.value = slugify(keySource.value, '_').slice(0, 50);
    });
}

/* ===== Formulario de botón: vista previa y selector de íconos ===== */

const actionForm = document.querySelector('[data-av-action-form]');
const actionPreview = document.querySelector('[data-av-action-preview]');
if (actionForm && actionPreview) {
    const label = actionForm.querySelector('[data-av-preview-label]');
    const iconInput = actionForm.querySelector('[data-av-icon-input]');
    const iconCurrent = actionForm.querySelector('[data-av-icon-current]');
    const attribute = actionForm.querySelector('[data-av-preview-attribute]');
    const samples = JSON.parse(actionPreview.dataset.samples || '{}');

    const setIcon = (icon) => {
        iconInput.value = icon;
        iconCurrent.className = `bi ${icon}`;
        actionPreview.querySelectorAll('[data-av-preview-icon]').forEach((i) => { i.className = `bi ${icon}`; });
    };

    label?.addEventListener('input', () => {
        const text = label.value.trim() || label.dataset.default;
        actionPreview.querySelectorAll('[data-av-preview-text]').forEach((el) => { el.textContent = text; });
    });

    attribute?.addEventListener('change', () => {
        const segment = actionPreview.querySelector('[data-av-preview-segment]');
        if (!segment) return;
        const first = segment.firstElementChild;
        const values = (samples[attribute.value] ?? []).slice(0, 3).map((v) => {
            const span = document.createElement('span');
            span.textContent = v;
            return span;
        });
        segment.replaceChildren(first, ...values);
    });

    // Selector de íconos (7A): se carga una sola vez y se filtra en el navegador.
    const dialog = document.querySelector('[data-av-icon-dialog]');
    const grid = dialog?.querySelector('[data-av-icon-grid]');
    const search = dialog?.querySelector('[data-av-icon-search]');
    const count = dialog?.querySelector('[data-av-icon-count]');
    const MAX_SHOWN = 240;
    let icons = null;

    const render = () => {
        const term = slugify(search.value);
        const matches = icons.filter((name) => !term || name.slice(3).includes(term));
        const shown = matches.slice(0, MAX_SHOWN);
        grid.replaceChildren(...shown.map((name) => {
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'av-icon-option';
            button.setAttribute('role', 'option');
            button.setAttribute('aria-selected', String(name === iconInput.value));
            button.title = name.slice(3);
            button.dataset.icon = name;
            button.innerHTML = `<i class="bi ${name}" aria-hidden="true"></i><span class="visually-hidden">${name.slice(3)}</span>`;
            return button;
        }));
        count.textContent = matches.length === 0
            ? 'Ningún ícono coincide.'
            : matches.length > MAX_SHOWN ? `${matches.length} íconos · se muestran ${MAX_SHOWN}; escribe para acotar.` : `${matches.length} íconos`;
    };

    actionForm.querySelector('[data-av-icon-open]')?.addEventListener('click', async () => {
        dialog.showModal();
        search.focus();
        if (!icons) {
            try {
                const response = await fetch('/admin/catalogo/iconos', { headers: { Accept: 'application/json' }, credentials: 'same-origin' });
                icons = await response.json();
            } catch {
                count.textContent = 'No se pudieron cargar los íconos.';
                return;
            }
        }
        render();
    });

    let timer;
    search?.addEventListener('input', () => {
        clearTimeout(timer);
        timer = setTimeout(() => icons && render(), 120);
    });

    grid?.addEventListener('click', (event) => {
        const option = event.target.closest('[data-icon]');
        if (!option) return;
        setIcon(option.dataset.icon);
        dialog.close();
        actionForm.querySelector('[data-av-icon-open]')?.focus();
    });
}

/* ===== Formulario de elemento (5A) ===== */

const itemForm = document.querySelector('[data-av-item-form]');
if (itemForm) {
    // «Consultar precio» quita el precio fijo.
    const price = itemForm.querySelector('[data-av-price]');
    const onRequest = itemForm.querySelector('[data-av-on-request]');
    const syncPrice = () => {
        if (!price || !onRequest) return;
        price.disabled = onRequest.checked || itemForm.querySelector('fieldset')?.disabled;
        if (onRequest.checked) price.value = '';
    };
    onRequest?.addEventListener('change', () => { syncPrice(); if (!onRequest.checked) price?.focus(); });
    syncPrice();

    // Atributos con varios valores: el autocompletado sugiere para el valor que se escribe después de la última coma.
    itemForm.querySelectorAll('[data-av-attr-input="multi"][list]').forEach((input) => {
        const list = document.getElementById(input.getAttribute('list'));
        if (!list) return;
        const all = [...list.options].map((o) => o.value);
        const fold = (s) => s.normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase();
        const refresh = () => {
            const parts = input.value.split(',');
            const current = fold(parts.pop().trim());
            const chosen = new Set(parts.map((p) => fold(p.trim())).filter(Boolean));
            const prefix = parts.length ? `${parts.map((p) => p.trim()).join(', ')}, ` : '';
            const matches = all.filter((v) => !chosen.has(fold(v)) && (!current || fold(v).includes(current))).slice(0, 30);
            list.replaceChildren(...matches.map((v) => Object.assign(document.createElement('option'), { value: prefix + v })));
        };
        input.addEventListener('input', refresh);
        input.addEventListener('focus', refresh);
    });
}

/* ===== Promociones y paquetes (10A) ===== */

const offerForm = document.querySelector('[data-av-offer-form]');
if (offerForm) {
    const kind = offerForm.dataset.avOfferForm; // promotion | bundle
    const money = new Intl.NumberFormat('es-MX', { style: 'currency', currency: 'MXN' });
    const items = JSON.parse(offerForm.querySelector('[data-av-offer-items]')?.textContent || '[]');
    const warning = offerForm.querySelector('[data-av-offer-warning]');
    const picker = offerForm.querySelector('[data-av-offer-picker]');
    const scopeOf = () => offerForm.querySelector('[data-av-offer-scope]:checked')?.value ?? 'Category';
    const chosenIds = () => new Set([...offerForm.querySelectorAll('input[name="Form.ItemIds"]:checked')].map((i) => Number(i.value)));
    const inScope = () => {
        const chosen = chosenIds();
        return items.filter((i) => i.active && (scopeOf() === 'Category' || chosen.has(i.id)));
    };
    const warn = (text) => { if (warning) { warning.hidden = !text; warning.textContent = text || ''; } };

    // Estado al guardar (mismo criterio que el servidor; fechas en la hora de este equipo).
    const statusBadge = offerForm.querySelector('[data-av-offer-status]');
    const feminine = kind === 'promotion';
    const updateStatus = () => {
        if (!statusBadge) return;
        const active = offerForm.querySelector('[data-av-offer-active]')?.checked;
        const starts = offerForm.querySelector('[data-av-offer-starts]')?.value;
        const ends = offerForm.querySelector('[data-av-offer-ends]')?.value;
        const now = Date.now();
        const [label, css] = !active ? [feminine ? 'Inactiva' : 'Inactivo', 'is-off']
            : starts && new Date(starts).getTime() > now ? [feminine ? 'Programada' : 'Programado', 'is-scheduled']
            : ends && new Date(ends).getTime() <= now ? [feminine ? 'Vencida' : 'Vencido', 'is-expired']
            : ['Vigente', 'is-on'];
        statusBadge.textContent = label;
        statusBadge.className = `av-state ${css}`;
    };

    // Selector: buscar, contar y ver solo los elegidos.
    const search = offerForm.querySelector('[data-av-picker-search]');
    const count = offerForm.querySelector('[data-av-picker-count]');
    const onlyButton = offerForm.querySelector('[data-av-picker-only]');
    let onlyChosen = false;
    const filterPicker = () => {
        const text = (search?.value ?? '').normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim();
        offerForm.querySelectorAll('[data-av-picker-item]').forEach((li) => {
            const name = li.dataset.name.normalize('NFD').replace(/[̀-ͯ]/g, '');
            const checked = li.querySelector('input').checked;
            li.hidden = (text && !name.includes(text)) || (onlyChosen && !checked);
        });
        if (count) count.textContent = String(chosenIds().size);
        if (onlyButton) {
            onlyButton.hidden = false;
            onlyButton.textContent = onlyChosen ? 'Ver todos' : 'Ver solo elegidos';
            onlyButton.setAttribute('aria-pressed', String(onlyChosen));
        }
    };
    search?.addEventListener('input', filterPicker);
    onlyButton?.addEventListener('click', () => { onlyChosen = !onlyChosen; filterPicker(); });

    // Vista previa de una promoción: precio con el descuento (porcentaje redondeado a pesos, como el SP).
    const promoPrice = (type, value, price) => (type === 'Percent' ? Math.round((price * (100 - value)) / 100) : value);
    const updatePromotion = () => {
        const type = offerForm.querySelector('[data-av-discount-type]:checked')?.value ?? 'Percent';
        const label = offerForm.querySelector('[data-av-discount-label]');
        if (label) label.textContent = type === 'Percent' ? 'Descuento (%)' : 'Precio final (MXN)';
        const value = Number(offerForm.querySelector('[data-av-discount-value]')?.value);
        const summary = offerForm.querySelector('[data-av-offer-summary]');
        const table = offerForm.querySelector('[data-av-offer-table]');
        const rows = offerForm.querySelector('[data-av-offer-rows]');
        const candidates = inScope();
        warn('');
        if (!value || value <= 0 || (type === 'Percent' && value >= 100)) {
            summary.textContent = type === 'Percent' ? 'Escribe un porcentaje entre 1 y 99.' : 'Escribe el precio final.';
            table.hidden = true;
            return;
        }
        const lowered = candidates
            .map((i) => ({ ...i, promo: promoPrice(type, value, i.price) }))
            .filter((i) => i.promo < i.price)
            .sort((a, b) => (b.price - b.promo) / b.price - (a.price - a.promo) / a.price);
        if (candidates.length === 0) {
            summary.textContent = scopeOf() === 'Items' ? 'Elige los elementos a los que aplica.' : 'La categoría no tiene elementos activos con precio.';
            table.hidden = true;
            return;
        }
        if (lowered.length === 0) {
            summary.textContent = 'No rebaja ningún elemento.';
            warn('El precio final es igual o mayor que el precio normal de todos los elementos elegidos.');
            table.hidden = true;
            return;
        }
        const maxPercent = Math.round(((lowered[0].price - lowered[0].promo) * 100) / lowered[0].price);
        summary.innerHTML = '';
        summary.append(`Rebaja `, Object.assign(document.createElement('strong'), { textContent: `${lowered.length} de ${candidates.length}` }),
            ` elementos, hasta `, Object.assign(document.createElement('strong'), { textContent: `−${maxPercent} %` }), '.');
        if (lowered.length < candidates.length) warn(`${candidates.length - lowered.length} no bajan de precio con este precio final.`);
        rows.replaceChildren(...lowered.slice(0, 8).map((i) => {
            const tr = document.createElement('tr');
            const pct = Math.round(((i.price - i.promo) * 100) / i.price);
            tr.innerHTML = '<td></td><td class="text-end av-num av-muted"><s></s></td><td class="text-end av-num"><strong></strong> <span class="av-muted small"></span></td>';
            tr.cells[0].textContent = i.name;
            tr.cells[1].querySelector('s').textContent = money.format(i.price);
            tr.cells[2].querySelector('strong').textContent = money.format(i.promo);
            tr.cells[2].querySelector('span').textContent = `−${pct} %`;
            return tr;
        }));
        if (lowered.length > 8) {
            const tr = document.createElement('tr');
            tr.innerHTML = `<td colspan="3" class="av-muted small">y ${lowered.length - 8} más…</td>`;
            rows.append(tr);
        }
        table.hidden = false;
    };

    // Vista previa de un paquete: ahorro mínimo y máximo con los precios normales.
    const updateBundle = () => {
        const n = Math.trunc(Number(offerForm.querySelector('[data-av-bundle-count]')?.value));
        const price = Number(offerForm.querySelector('[data-av-bundle-price]')?.value);
        const eligible = inScope().map((i) => i.price).sort((a, b) => b - a);
        const set = (selector, text) => { const el = offerForm.querySelector(selector); if (el) el.textContent = text; };
        set('[data-av-bundle-eligible]', String(eligible.length));
        warn('');
        if (!(n >= 2 && n <= 20) || !(price > 0)) {
            set('[data-av-bundle-min]', '—');
            set('[data-av-bundle-max]', '—');
            return;
        }
        if (eligible.length < n) {
            set('[data-av-bundle-min]', '—');
            set('[data-av-bundle-max]', '—');
            warn(`Hay ${eligible.length} elementos activos con precio y el paquete pide ${n}: no se mostraría en el sitio.`);
            return;
        }
        const sum = (list) => list.reduce((total, p) => total + p, 0);
        const max = sum(eligible.slice(0, n)) - price;
        const min = sum(eligible.slice(-n)) - price;
        set('[data-av-bundle-max]', max > 0 ? money.format(max) : '—');
        set('[data-av-bundle-min]', min > 0 ? money.format(min) : money.format(0));
        if (max <= 0) warn('Con este precio no se ahorra nada: cuesta igual o más que comprar los más caros por separado.');
        else if (min <= 0) warn('Con los elementos más baratos no se ahorra: el sitio le avisará al cliente si su selección no conviene.');
    };

    const update = () => {
        if (picker) picker.hidden = scopeOf() !== 'Items';
        filterPicker();
        updateStatus();
        if (kind === 'promotion') updatePromotion(); else updateBundle();
    };
    offerForm.addEventListener('input', update);
    offerForm.addEventListener('change', update);
    update();
}
