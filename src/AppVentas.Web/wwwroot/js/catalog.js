// catalog.js · Página de categoría (F2/B2.4). Solo se carga en /servicios/{categoria}.
// - El estado (búsqueda, filtros, orden) vive en la dirección: se actualiza con replaceState y se pide la página 1
//   a /api/catalogo/{categoria}/elementos (fragmento HTML con la misma tarjeta que pinta el servidor).
// - Carga por partes con IntersectionObserver (+ botón «Cargar más»), skeletons y «No hay más elementos».
// - Al volver con Atrás: recupera las páginas cargadas y el scroll desde sessionStorage.
// - Menús de Creador/Género (hoja en móvil), control segmentado de Formato, órdenes excluyentes y «Recomiéndame algo».

const SEARCH_DELAY = 300;
const MIN_SEARCH = 2;
const SKELETONS = 8;
const COMPACT_KEY = 'av-compact';

const root = document.querySelector('[data-av-catalog]');
if (root) {
    setupCatalog(root);
}

function setupCatalog(root) {
    const slug = root.dataset.category;
    const endpoint = root.dataset.endpoint;
    const storeKey = `av-catalogo:${slug}`;
    const bar = root.querySelector('[data-av-catalog-bar]');
    const grid = root.querySelector('[data-av-grid]');
    const countEl = root.querySelector('[data-av-count]');
    const moreBtn = root.querySelector('[data-av-more]');
    const endEl = root.querySelector('[data-av-end]');
    const sentinel = root.querySelector('[data-av-sentinel]');
    const noResults = root.querySelector('[data-av-no-results]');
    const noResultsText = root.querySelector('[data-av-no-results-text]');
    const form = root.querySelector('[data-av-search]');
    const input = form.querySelector('input[name="q"]');
    const clearBtn = root.querySelector('[data-av-search-clear]');
    const activeRow = root.querySelector('[data-av-active-filters]');
    const filterKeys = (root.dataset.filterKeys || '').split(',').filter(Boolean);

    let page = Number(root.dataset.page) || 1;
    let hasMore = root.dataset.hasMore === 'true';
    let total = Number(root.dataset.total) || 0;
    let loading = false;
    let controller = null;

    // ===== Estado en la dirección =====
    const currentParams = () => {
        const params = new URLSearchParams(location.search);
        params.delete('pagina');
        params.delete('paginas');
        return params;
    };

    /** Orden estable (igual que el servidor) para que la misma búsqueda dé la misma dirección. */
    const normalizeParams = (params) => {
        const out = new URLSearchParams();
        const q = (params.get('q') || '').trim();
        if (q) out.set('q', q);
        [...new Set(filterKeys)].sort().forEach((key) => params.getAll(key).forEach((v) => out.append(key, v)));
        if (params.get('colecciones') === '1') out.set('colecciones', '1');
        const sort = params.get('orden');
        if (sort === 'nuevos' || sort === 'populares') out.set('orden', sort);
        return out;
    };

    const apply = (params) => {
        const clean = normalizeParams(params);
        const query = clean.toString();
        history.replaceState(history.state, '', query ? `${location.pathname}?${query}` : location.pathname);
        syncControls(clean);
        load(1, { replace: true });
    };

    // ===== Carga del grid =====
    const countText = (n) => (n === 0 ? 'Sin resultados' : n === 1 ? '1 servicio' : `${n.toLocaleString('es-MX')} servicios`);

    const skeletons = () => {
        const fragment = document.createDocumentFragment();
        for (let i = 0; i < SKELETONS; i += 1) {
            const li = document.createElement('li');
            li.className = 'av-item-cell';
            li.dataset.avSkeleton = '';
            li.setAttribute('aria-hidden', 'true');
            li.innerHTML = '<span class="av-skeleton av-skeleton--media"></span><span class="av-skeleton av-skeleton--text"></span><span class="av-skeleton av-skeleton--text"></span>';
            fragment.appendChild(li);
        }
        return fragment;
    };

    const removeSkeletons = () => grid?.querySelectorAll('[data-av-skeleton]').forEach((s) => s.remove());

    const updateFooter = () => {
        if (!grid) {
            return;
        }
        if (moreBtn) moreBtn.hidden = !hasMore;
        if (endEl) endEl.hidden = hasMore || total === 0;
        if (noResults) noResults.hidden = total !== 0;
        grid.hidden = total === 0;
        if (noResultsText) {
            const q = currentParams().get('q');
            noResultsText.textContent = q ? `No encontramos resultados para «${q}».` : 'No hay servicios con estos filtros.';
        }
        countEl.textContent = countText(total);
    };

    async function load(target, { replace = false, pages = null } = {}) {
        if (!grid) {
            return false;
        }
        if (!replace && (loading || !hasMore)) {
            return false;
        }

        controller?.abort();
        controller = new AbortController();
        loading = true;

        const params = currentParams();
        params.set('pagina', String(target));
        if (pages) params.set('paginas', String(pages));

        if (replace) {
            grid.classList.add('is-loading');
            grid.setAttribute('aria-busy', 'true');
        } else {
            grid.appendChild(skeletons());
        }

        try {
            const response = await fetch(`${endpoint}?${params}`, { signal: controller.signal, headers: { Accept: 'text/html' } });
            if (!response.ok) {
                throw new Error(String(response.status));
            }
            const html = await response.text();
            total = Number(response.headers.get('X-Av-Total')) || 0;
            page = Number(response.headers.get('X-Av-Page')) || target;
            hasMore = response.headers.get('X-Av-Has-More') === '1';

            removeSkeletons();
            if (replace) {
                grid.innerHTML = html;
                keepGridInView();
            } else {
                const before = grid.children.length;
                grid.insertAdjacentHTML('beforeend', html);
                [...grid.children].slice(before).forEach((li) => li.classList.add('is-new'));
            }
            updateFooter();
            return true;
        } catch (error) {
            removeSkeletons();
            if (error.name !== 'AbortError') {
                window.av?.toast?.('No se pudieron cargar los servicios. Intenta de nuevo.', { icon: 'bi-wifi-off' });
                if (moreBtn) moreBtn.hidden = !hasMore;
            }
            return false;
        } finally {
            grid.classList.remove('is-loading');
            grid.removeAttribute('aria-busy');
            loading = false;
        }
    }

    /** Tras cambiar filtros con la lista muy abajo, sube hasta el inicio del grid (bajo la barra fija). */
    const keepGridInView = () => {
        const navH = parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--av-nav-h')) || 64;
        const target = (countEl.getBoundingClientRect().top + window.scrollY) - navH - (bar?.offsetHeight || 0) - 8;
        if (window.scrollY > target) {
            window.scrollTo({ top: Math.max(0, target), behavior: 'instant' }); // :root tiene scroll-behavior: smooth (Bootstrap)
        }
    };

    moreBtn?.addEventListener('click', () => load(page + 1));

    if (sentinel && 'IntersectionObserver' in window) {
        new IntersectionObserver((entries) => {
            if (entries.some((e) => e.isIntersecting) && hasMore && !loading) {
                load(page + 1);
            }
        }, { rootMargin: '0px 0px 600px 0px' }).observe(sentinel);
    }

    // ===== Buscador (espera 300 ms entre teclas) =====
    let searchTimer = 0;
    const runSearch = () => {
        const q = input.value.trim();
        if (q.length > 0 && q.length < MIN_SEARCH) {
            return;
        }
        const params = currentParams();
        if ((params.get('q') || '') === q) {
            return;
        }
        if (q) params.set('q', q); else params.delete('q');
        apply(params);
    };

    input.addEventListener('input', () => {
        clearBtn.hidden = input.value.length === 0;
        clearTimeout(searchTimer);
        searchTimer = setTimeout(runSearch, SEARCH_DELAY);
    });

    form.addEventListener('submit', (event) => {
        event.preventDefault();
        clearTimeout(searchTimer);
        runSearch();
        input.blur(); // en móvil cierra el teclado
    });

    clearBtn.addEventListener('click', () => {
        input.value = '';
        clearBtn.hidden = true;
        clearTimeout(searchTimer);
        runSearch();
        input.focus();
    });

    // ===== Botones de la barra =====
    root.querySelectorAll('[data-av-toggle]').forEach((button) => {
        button.addEventListener('click', () => {
            const params = currentParams();
            const value = button.dataset.avToggle;
            if (value === 'colecciones') {
                if (params.get('colecciones') === '1') params.delete('colecciones'); else params.set('colecciones', '1');
            } else if (params.get('orden') === value) {
                params.delete('orden');
            } else {
                params.set('orden', value); // «Estrenos» y «Más pedidos» se excluyen (decisión 4A)
            }
            apply(params);
        });
    });

    root.querySelectorAll('[data-av-segment]').forEach((group) => {
        group.addEventListener('change', (event) => {
            const params = currentParams();
            const key = group.dataset.avSegment;
            params.delete(key);
            if (event.target.value) params.set(key, event.target.value);
            apply(params);
        });
    });

    // ===== Menús de Creador / Género =====
    const backdrop = document.querySelector('[data-av-menu-backdrop]');
    let openMenu = null;
    let openToggle = null;

    const isSheet = () => window.matchMedia('(max-width: 575.98px)').matches;

    // En móvil la hoja va en <body>: la barra fija usa backdrop-filter y encerraría un position: fixed.
    const positionMenu = (menu, toggle) => {
        if (isSheet()) {
            if (menu.parentElement !== document.body) document.body.appendChild(menu);
            return;
        }
        if (menu.parentElement !== bar) bar.appendChild(menu);
        const barBox = bar.getBoundingClientRect();
        const box = toggle.getBoundingClientRect();
        const width = menu.offsetWidth;
        const left = Math.min(box.left - barBox.left, barBox.width - width - 8);
        menu.style.left = `${Math.max(8, left)}px`;
        menu.style.top = `${box.bottom - barBox.top + 6}px`;
    };

    const closeMenu = ({ restoreFocus = true } = {}) => {
        if (!openMenu) {
            return;
        }
        openMenu.hidden = true;
        openToggle.setAttribute('aria-expanded', 'false');
        if (backdrop) backdrop.hidden = true;
        if (restoreFocus) openToggle.focus();
        openMenu = null;
        openToggle = null;
    };

    const showMenu = (toggle) => {
        const menu = document.getElementById(toggle.getAttribute('aria-controls'));
        if (!menu) {
            return;
        }
        if (openMenu === menu) {
            closeMenu();
            return;
        }
        closeMenu({ restoreFocus: false });
        menu.hidden = false;
        toggle.setAttribute('aria-expanded', 'true');
        if (backdrop) backdrop.hidden = false;
        positionMenu(menu, toggle);
        openMenu = menu;
        openToggle = toggle;
        (menu.querySelector('[data-av-menu-filter]') || menu.querySelector('input[type="checkbox"]'))?.focus({ preventScroll: true });
    };

    root.querySelectorAll('[data-av-menu-toggle]').forEach((toggle) => {
        toggle.addEventListener('click', () => showMenu(toggle));
    });

    root.querySelectorAll('[data-av-menu]').forEach((menu) => {
        const key = menu.dataset.avMenu;
        menu.addEventListener('change', (event) => {
            if (event.target.type !== 'checkbox') {
                return;
            }
            const params = currentParams();
            params.delete(key);
            menu.querySelectorAll('input[type="checkbox"]:checked').forEach((c) => params.append(key, c.value));
            apply(params);
        });

        menu.querySelectorAll('[data-av-menu-close]').forEach((b) => b.addEventListener('click', () => closeMenu()));
        menu.querySelector('[data-av-menu-clear]')?.addEventListener('click', () => {
            const params = currentParams();
            params.delete(key);
            apply(params);
        });

        // Buscador interno (sin acentos ni mayúsculas).
        const filter = menu.querySelector('[data-av-menu-filter]');
        const empty = menu.querySelector('[data-av-menu-empty]');
        filter?.addEventListener('input', () => {
            const term = fold(filter.value);
            let visible = 0;
            menu.querySelectorAll('[data-av-menu-option]').forEach((li) => {
                const show = fold(li.dataset.avMenuOption).includes(term);
                li.hidden = !show;
                if (show) visible += 1;
            });
            if (empty) empty.hidden = visible > 0;
        });
    });

    backdrop?.addEventListener('click', () => closeMenu());
    document.addEventListener('keydown', (event) => {
        if (event.key === 'Escape' && openMenu) {
            event.preventDefault();
            closeMenu();
        }
    });
    document.addEventListener('pointerdown', (event) => {
        if (openMenu && !openMenu.contains(event.target) && !openToggle.contains(event.target) && event.target !== backdrop) {
            closeMenu({ restoreFocus: false });
        }
    });
    window.addEventListener('resize', () => openMenu && positionMenu(openMenu, openToggle), { passive: true });

    // ===== Chips de filtros elegidos (×) y «Quitar búsqueda y filtros» =====
    activeRow?.addEventListener('click', (event) => {
        const chip = event.target.closest('[data-av-remove]');
        if (!chip) {
            return;
        }
        const params = currentParams();
        const key = chip.dataset.avRemove;
        const rest = params.getAll(key).filter((v) => v !== chip.dataset.avValue);
        params.delete(key);
        rest.forEach((v) => params.append(key, v));
        apply(params);
    });

    root.querySelector('[data-av-clear-all]')?.addEventListener('click', () => {
        input.value = '';
        clearBtn.hidden = true;
        apply(new URLSearchParams());
    });

    /** Refleja el estado en todos los controles (botones, menús, segmentado, chips, buscador). */
    function syncControls(params) {
        const q = params.get('q') || '';
        if (document.activeElement !== input) input.value = q;
        clearBtn.hidden = input.value.length === 0;

        root.querySelectorAll('[data-av-toggle]').forEach((button) => {
            const value = button.dataset.avToggle;
            const on = value === 'colecciones' ? params.get('colecciones') === '1' : params.get('orden') === value;
            button.classList.toggle('is-active', on);
            button.setAttribute('aria-pressed', String(on));
        });

        root.querySelectorAll('[data-av-segment]').forEach((group) => {
            const value = params.get(group.dataset.avSegment) || '';
            group.querySelectorAll('input[type="radio"]').forEach((r) => { r.checked = r.value === value; });
        });

        root.querySelectorAll('[data-av-menu-toggle]').forEach((toggle) => {
            const key = toggle.dataset.avKey;
            const selected = params.getAll(key);
            toggle.classList.toggle('is-active', selected.length > 0);
            const badge = toggle.querySelector('[data-av-chip-count]');
            if (badge) {
                badge.textContent = String(selected.length);
                badge.hidden = selected.length === 0;
            }
            const menu = document.getElementById(toggle.getAttribute('aria-controls'));
            menu?.querySelectorAll('input[type="checkbox"]').forEach((c) => { c.checked = selected.includes(c.value); });
        });

        if (activeRow) {
            activeRow.replaceChildren();
            root.querySelectorAll('[data-av-menu-toggle]').forEach((toggle) => {
                const key = toggle.dataset.avKey;
                params.getAll(key).forEach((value) => {
                    const chip = document.createElement('button');
                    chip.type = 'button';
                    chip.className = 'av-chip is-active';
                    chip.dataset.avRemove = key;
                    chip.dataset.avValue = value;
                    chip.setAttribute('aria-label', `Quitar ${value}`);
                    const text = document.createElement('span');
                    text.textContent = value;
                    const x = document.createElement('i');
                    x.className = 'bi bi-x';
                    x.setAttribute('aria-hidden', 'true');
                    chip.append(text, x);
                    activeRow.appendChild(chip);
                });
            });
            activeRow.hidden = activeRow.children.length === 0;
        }
    }

    // ===== Barra de botones: indicador de que hay más (móvil) =====
    const actionsWrap = root.querySelector('[data-av-actions-wrap]');
    const actions = root.querySelector('[data-av-actions]');
    const updateActionsFade = () => {
        if (!actionsWrap || !actions) {
            return;
        }
        const max = actions.scrollWidth - actions.clientWidth;
        actionsWrap.classList.toggle('has-more-start', actions.scrollLeft > 2);
        actionsWrap.classList.toggle('has-more-end', actions.scrollLeft < max - 2);
    };
    actions?.addEventListener('scroll', updateActionsFade, { passive: true });
    window.addEventListener('resize', updateActionsFade, { passive: true });
    updateActionsFade();

    // Barra fija: línea inferior solo cuando ya está pegada arriba.
    const updateStuck = () => {
        if (!bar) {
            return;
        }
        const navH = parseFloat(getComputedStyle(bar).top) || 0;
        bar.classList.toggle('is-stuck', bar.getBoundingClientRect().top <= navH + 0.5 && window.scrollY > 0);
    };
    window.addEventListener('scroll', updateStuck, { passive: true });
    updateStuck();

    // ===== Vista compacta (localStorage) =====
    const compact = root.querySelector('[data-av-compact]');
    const setCompact = (on) => {
        root.querySelectorAll('.av-item-grid').forEach((g) => g.classList.toggle('is-compact', on));
        if (compact) compact.checked = on;
    };
    setCompact(readStorage(localStorage, COMPACT_KEY) === '1');
    compact?.addEventListener('change', () => {
        setCompact(compact.checked);
        writeStorage(localStorage, COMPACT_KEY, compact.checked ? '1' : '0');
    });

    // ===== «Recomiéndame algo» =====
    const recommend = root.querySelector('[data-av-recommend]');
    const recommendList = root.querySelector('[data-av-recommend-list]');
    const recommendOpen = root.querySelector('[data-av-recommend-open]');
    const loadRecommendations = async () => {
        try {
            recommendList.classList.add('is-loading');
            const response = await fetch(root.dataset.recommendEndpoint, { headers: { Accept: 'text/html' } });
            if (!response.ok) {
                throw new Error(String(response.status));
            }
            recommendList.innerHTML = await response.text();
            recommendList.querySelectorAll('.av-item-cell').forEach((li) => li.classList.add('is-new'));
            recommend.hidden = false;
            recommendOpen?.setAttribute('aria-expanded', 'true');
        } catch {
            window.av?.toast?.('No pudimos sugerirte algo ahora. Intenta de nuevo.', { icon: 'bi-wifi-off' });
        } finally {
            recommendList.classList.remove('is-loading');
        }
    };
    recommendOpen?.addEventListener('click', async () => {
        await loadRecommendations();
        recommend.scrollIntoView({ block: 'nearest', behavior: matchMedia('(prefers-reduced-motion: reduce)').matches ? 'auto' : 'smooth' });
    });
    root.querySelector('[data-av-recommend-again]')?.addEventListener('click', loadRecommendations);
    root.querySelector('[data-av-recommend-close]')?.addEventListener('click', () => {
        recommend.hidden = true;
        recommendOpen?.setAttribute('aria-expanded', 'false');
        recommendOpen?.focus();
    });

    // ===== Restaurar posición al volver (decisión 2A + T2.4.7) =====
    const navigation = performance.getEntriesByType?.('navigation')?.[0];
    const isBack = navigation?.type === 'back_forward';
    if ('scrollRestoration' in history) {
        history.scrollRestoration = 'manual';
    }

    const save = () => writeStorage(sessionStorage, storeKey, JSON.stringify({ search: location.search, page, y: Math.round(window.scrollY) }));
    window.addEventListener('pagehide', save);
    document.addEventListener('visibilitychange', () => document.visibilityState === 'hidden' && save());

    const restore = async () => {
        let saved = null;
        try {
            saved = JSON.parse(readStorage(sessionStorage, storeKey) || 'null');
        } catch {
            saved = null;
        }
        if (!isBack || !saved || saved.search !== location.search) {
            return;
        }
        if (saved.page > 1 && grid) {
            hasMore = true;
            await load(1, { replace: true, pages: saved.page });
        }
        window.scrollTo({ top: saved.y || 0, behavior: 'instant' });
    };

    // bfcache: la página vuelve tal cual; solo se recalcula la barra.
    window.addEventListener('pageshow', (event) => {
        if (event.persisted) {
            updateStuck();
            updateActionsFade();
        }
    });

    restore();
}

/** Minúsculas y sin acentos (buscador interno de los menús). */
function fold(text) {
    return (text || '').normalize('NFD').replace(/[̀-ͯ]/g, '').toLowerCase().trim();
}

function readStorage(storage, key) {
    try {
        return storage.getItem(key);
    } catch {
        return null;
    }
}

function writeStorage(storage, key, value) {
    try {
        storage.setItem(key, value);
    } catch {
        // almacenamiento lleno o bloqueado: se ignora
    }
}

