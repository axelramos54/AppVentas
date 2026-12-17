// admin-settings.js · F4/B4.1 · /admin/configuracion (módulo, JavaScript vanilla).
// - Contador de caracteres en los textos largos ([data-av-counter]); el límite real lo revisa el servidor.
// - Avisa antes de salir si hay cambios sin guardar.

const form = document.querySelector('[data-av-settings-form]');

if (form) {
    const format = new Intl.NumberFormat('es-MX');

    form.querySelectorAll('[data-av-counter]').forEach((area) => {
        const label = form.querySelector(`[data-av-counter-for="${area.id}"]`);
        if (!label) return;
        const update = () => {
            const max = Number(area.getAttribute('maxlength')) || 0;
            label.textContent = `${format.format(area.value.length)} de ${format.format(max)} caracteres.`;
        };
        area.addEventListener('input', update);
        update();
    });

    let dirty = false;
    form.addEventListener('input', () => { dirty = true; });
    form.addEventListener('submit', () => { dirty = false; });
    window.addEventListener('beforeunload', (event) => {
        if (dirty) event.preventDefault();
    });
}
