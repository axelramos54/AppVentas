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
    const bundleSlug = root.dataset.bundle || null;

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
        if (params.get('promociones') === '1') out.set('promociones', '1');
        if (bundleSlug) out.set('paquete', bundleSlug); // el modo armado se conserva al buscar y filtrar (B2.6)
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
            if (value === 'colecciones' || value === 'promociones') {
                if (params.get(value) === '1') params.delete(value); else params.set(value, '1');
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
            const on = value === 'colecciones' || value === 'promociones' ? params.get(value) === '1' : params.get('orden') === value;
            button.classList.toggle('is-active', on);
            button.setAttribute('aria-pressed', String(on));
            const cta = button.querySelector('.av-offer-cta'); // tarjeta «Promociones» (B2.6)
            if (cta) cta.innerHTML = on ? 'Ver todo <i class="bi bi-x-lg"></i>' : 'Ver ofertas <i class="bi bi-arrow-right"></i>';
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

    // ===== Hoja de detalle (B2.5): «Más de…» y los atributos filtran la lista =====
    setupDetailSheet(root, (key, value) => {
        input.value = '';
        clearBtn.hidden = true;
        const params = new URLSearchParams();
        params.append(key, value);
        apply(params);
    });

    // ===== Modo armado de un paquete (B2.6 6A) =====
    if (bundleSlug) {
        setupBundle(root, grid);
    }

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


// ===== B2.5 · Hoja de detalle =====
// Abrir desde una tarjeta: pushState a /servicios/{categoria}/{elemento} y fragmento de /api/catalogo/{categoria}/detalle/{elemento}.
// Cerrar (×, Esc, fondo, deslizar): history.back() → la lista queda intacta. Atrás con la hoja abierta la cierra.
// Entrada directa: la hoja ya viene pintada; al cerrar, replaceState a la categoría (sin paso extra en el historial).
function setupDetailSheet(root, applyFilter) {
    const sheet = document.querySelector('[data-av-detail-sheet]');
    const body = sheet?.querySelector('[data-av-detail-body]');
    if (!sheet || !body || !window.bootstrap?.Modal) {
        return;
    }

    const modal = window.bootstrap.Modal.getOrCreateInstance(sheet);
    const categoryPath = new URL(sheet.dataset.categoryUrl, location.href).pathname;
    const endpoint = sheet.dataset.detailEndpoint;
    const baseTitle = `${root.querySelector('.av-catalog-head h1')?.textContent?.trim() || 'Servicios'} · appventas`;
    let trigger = null;          // tarjeta que abrió la hoja (regresa el foco)
    let closingFromHistory = false;
    let pendingFilter = null;    // «Más de…» o atributo: se aplica ya de vuelta en la categoría
    let requestId = 0;

    const itemSlugFrom = (path) => path.replace(/\/+$/, '').split('/').pop();
    const isOpen = () => sheet.classList.contains('show');

    const setTitle = () => {
        const name = body.querySelector('[data-av-detail-title]')?.dataset.avDetailTitle;
        if (name) document.title = `${name} · appventas`;
    };

    const skeleton = '<div class="av-detail-skeleton" aria-hidden="true"><span class="av-skeleton av-skeleton--media" style="aspect-ratio:16/10"></span>'
        + '<span class="av-skeleton av-skeleton--text"></span><span class="av-skeleton av-skeleton--text"></span></div>';

    async function loadDetail(path) {
        const current = ++requestId;
        body.innerHTML = skeleton;
        body.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(`${endpoint}${encodeURIComponent(itemSlugFrom(path))}`, { headers: { Accept: 'text/html' } });
            if (current !== requestId) {
                return;
            }
            if (response.status === 404) {
                window.av?.toast?.('Este servicio ya no está disponible.', { icon: 'bi-info-circle' });
                modal.hide();
                return;
            }
            if (!response.ok) {
                throw new Error(String(response.status));
            }
            body.innerHTML = await response.text();
            window.av?.cart?.sync?.(body); // B3.2: «En tu carrito» si ya está
            body.scrollTop = 0;
            setTitle();
        } catch {
            if (current === requestId) {
                window.av?.toast?.('No se pudo abrir el detalle. Intenta de nuevo.', { icon: 'bi-wifi-off' });
                modal.hide();
            }
        } finally {
            body.removeAttribute('aria-busy');
        }
    }

    const open = (href, card) => {
        trigger = card;
        const path = new URL(href, location.href).pathname;
        history.pushState({ avDetail: path }, '', path + location.search);
        modal.show();
        loadDetail(path);
    };

    // Tarjetas del grid y de las sugerencias (clic normal; Ctrl/⌘ o botón central abren pestaña como siempre).
    root.addEventListener('click', (event) => {
        const card = event.target.closest('a.av-card');
        if (!card || sheet.contains(card) || event.defaultPrevented || event.button !== 0
            || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) {
            return;
        }
        event.preventDefault();
        open(card.getAttribute('href'), card);
    });

    // Al cerrar: si la hoja tiene su propia entrada en el historial se regresa; si fue entrada directa, se reemplaza.
    sheet.addEventListener('hide.bs.modal', () => {
        if (closingFromHistory) {
            return;
        }
        const state = history.state;
        if (state?.avDetail && !state.direct) {
            history.back();
        } else if (location.pathname !== categoryPath) {
            history.replaceState(null, '', categoryPath + location.search);
        }
    });

    sheet.addEventListener('hidden.bs.modal', () => {
        closingFromHistory = false;
        requestId += 1;
        body.innerHTML = '';
        document.title = baseTitle;
        sheet.querySelector('.modal-dialog').style.transform = '';
        const focusTarget = trigger;
        trigger = null;
        if (pendingFilter) {
            const { key, value } = pendingFilter;
            pendingFilter = null;
            whenAtCategory(() => applyFilter(key, value));
        } else {
            focusTarget?.focus({ preventScroll: true });
        }
    });

    sheet.addEventListener('shown.bs.modal', setTitle);

    const whenAtCategory = (fn) => {
        if (location.pathname === categoryPath) {
            fn();
            return;
        }
        window.addEventListener('popstate', () => setTimeout(fn, 0), { once: true });
    };

    window.addEventListener('popstate', (event) => {
        const state = event.state;
        if (state?.avDetail && !isOpen()) {
            modal.show(); // Adelante: se vuelve a abrir
            loadDetail(state.avDetail);
        } else if (!state?.avDetail && isOpen()) {
            closingFromHistory = true; // Atrás: cierra sin tocar el historial
            modal.hide();
        }
    });

    // «Más de {creador}» y valores de atributos: cierran la hoja y filtran la categoría.
    sheet.addEventListener('click', async (event) => {
        const filter = event.target.closest('[data-av-apply-filter]');
        if (filter && event.button === 0 && !event.metaKey && !event.ctrlKey) {
            event.preventDefault();
            pendingFilter = { key: filter.dataset.avKey, value: filter.dataset.avValue };
            modal.hide();
            return;
        }

        const share = event.target.closest('[data-av-share]');
        if (share) {
            const url = new URL(share.dataset.avShareUrl, location.origin).href;
            if (navigator.share) {
                try {
                    await navigator.share({ title: share.dataset.avShareTitle, text: share.dataset.avShareText, url });
                } catch {
                    // cancelado por la persona: nada que hacer
                }
                return;
            }
            try {
                await navigator.clipboard.writeText(url);
                window.av?.toast?.('Enlace copiado.', { icon: 'bi-link-45deg' });
            } catch {
                window.av?.toast?.('No se pudo copiar el enlace.', { icon: 'bi-exclamation-circle' });
            }
        }
    });

    // Deslizar hacia abajo para cerrar (móvil).
    const grab = sheet.querySelector('[data-av-sheet-grab]');
    const dialog = sheet.querySelector('.modal-dialog');
    let startY = null;
    let lastY = 0;
    let startTime = 0;
    grab?.addEventListener('pointerdown', (event) => {
        startY = event.clientY;
        lastY = event.clientY;
        startTime = performance.now();
        sheet.classList.add('is-dragging');
        grab.setPointerCapture(event.pointerId);
    });
    grab?.addEventListener('pointermove', (event) => {
        if (startY === null) {
            return;
        }
        lastY = event.clientY;
        dialog.style.transform = `translateY(${Math.max(0, lastY - startY)}px)`;
    });
    const release = () => {
        if (startY === null) {
            return;
        }
        const distance = lastY - startY;
        const speed = distance / Math.max(1, performance.now() - startTime);
        startY = null;
        sheet.classList.remove('is-dragging');
        if (distance > 120 || (distance > 40 && speed > 0.6)) {
            dialog.style.transform = 'translateY(100%)';
            modal.hide();
        } else {
            dialog.style.transform = '';
        }
    };
    grab?.addEventListener('pointerup', release);
    grab?.addEventListener('pointercancel', release);

    // Entrada directa: la hoja viene pintada desde el servidor.
    if (sheet.dataset.openOnLoad === 'true') {
        history.replaceState({ avDetail: location.pathname, direct: true }, '', location.pathname + location.search);
        modal.show();
    }
}

// ===== B2.6 · Modo armado de un paquete =====
// «Elige N por $X»: botón + en cada elegible, barra inferior con progreso («2 de 5 elegidos»), los elegidos y el ahorro
// sobre los precios normales (decisión 7A). La selección vive en sessionStorage para ir al detalle o a otra página y volver.
// «Agregar paquete al carrito» (B3.2) lo valida y guarda el servidor (/api/carrito/paquetes, vía cart.js).
// «Cambiar selección» desde /carrito (7A) llega con la selección cargada y el Id de la línea en sessionStorage: se reemplaza esa línea.
function setupBundle(root, grid) {
    const category = root.dataset.category;
    const bundle = root.dataset.bundle;
    const needed = Number(root.dataset.bundleCount) || 0;
    const price = Number(root.dataset.bundlePrice) || 0;
    const bar = document.querySelector('[data-av-bundle-bar]');
    if (!bar || !needed) {
        return;
    }

    const countEl = bar.querySelector('[data-av-bundle-count]');
    const meter = bar.querySelector('[data-av-bundle-meter]');
    const note = bar.querySelector('[data-av-bundle-note]');
    const chosenList = bar.querySelector('[data-av-bundle-chosen]');
    const addBtn = bar.querySelector('[data-av-bundle-add]');
    const storeKey = `av-paquete:${category}:${bundle}`;
    const replaceKey = `av-paquete-cambiar:${category}:${bundle}`;
    const replaceId = Number(readStorage(sessionStorage, replaceKey)) || null;
    if (replaceId) {
        const label = addBtn.querySelector('[data-av-bundle-add-label]');
        if (label) label.textContent = 'Actualizar paquete en el carrito';
    }
    const money = (n) => n.toLocaleString('es-MX', { style: 'currency', currency: 'MXN' });

    let chosen = [];
    try {
        const saved = JSON.parse(readStorage(sessionStorage, storeKey) || '[]');
        chosen = Array.isArray(saved) ? saved.filter((c) => c && typeof c.slug === 'string' && Number.isFinite(c.price)).slice(0, needed) : [];
    } catch {
        chosen = [];
    }

    const save = () => writeStorage(sessionStorage, storeKey, JSON.stringify(chosen));
    const isChosen = (slug) => chosen.some((c) => c.slug === slug);
    const track = (type, item) => window.av?.track?.({ type, category, bundle, item });

    function render() {
        const count = chosen.length;
        const complete = count === needed;
        const normal = chosen.reduce((sum, c) => sum + c.price, 0);
        const savings = Math.round((normal - price) * 100) / 100;

        countEl.textContent = `${count} de ${needed} elegidos`;
        meter.setAttribute('aria-valuenow', String(count));
        meter.firstElementChild.style.width = `${(count / needed) * 100}%`;

        note.classList.remove('is-saving', 'is-warning');
        if (!complete) {
            const left = needed - count;
            note.textContent = `Te ${left === 1 ? 'falta' : 'faltan'} ${left} · paquete: ${money(price)}`;
        } else if (savings > 0) {
            note.textContent = `Pagas ${money(price)} en lugar de ${money(normal)} · ahorras ${money(savings)}`;
            note.classList.add('is-saving');
        } else {
            note.textContent = 'Con esta selección no ahorras: cambia alguno por uno de mayor precio.';
            note.classList.add('is-warning');
        }
        addBtn.disabled = !complete || savings <= 0;

        chosenList.replaceChildren(...chosen.map((c) => {
            const li = document.createElement('li');
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'av-chip is-active';
            button.dataset.avBundleRemove = c.slug;
            button.setAttribute('aria-label', `Quitar «${c.name}» del paquete`);
            button.append(c.name);
            const x = document.createElement('i');
            x.className = 'bi bi-x';
            x.setAttribute('aria-hidden', 'true');
            button.append(x);
            li.append(button);
            return li;
        }));

        syncToggles();
    }

    function syncToggles() {
        const full = chosen.length >= needed;
        grid?.querySelectorAll('[data-av-bundle-toggle]').forEach((toggle) => {
            const on = isChosen(toggle.dataset.avBundleToggle);
            toggle.setAttribute('aria-pressed', String(on));
            toggle.setAttribute('aria-label', `${on ? 'Quitar' : 'Agregar'} «${toggle.dataset.name}» ${on ? 'del' : 'al'} paquete`);
            toggle.querySelector('i').className = `bi ${on ? 'bi-check-lg' : 'bi-plus-lg'}`;
            toggle.closest('[data-av-item-cell]')?.classList.toggle('is-chosen', on);
            if (!on && full) toggle.setAttribute('aria-disabled', 'true'); else toggle.removeAttribute('aria-disabled');
        });
    }

    function remove(slug) {
        chosen = chosen.filter((c) => c.slug !== slug);
        save();
        render();
        track('BundleItemRemove', slug);
    }

    grid?.addEventListener('click', (event) => {
        const toggle = event.target.closest('[data-av-bundle-toggle]');
        if (!toggle) {
            return;
        }
        const slug = toggle.dataset.avBundleToggle;
        if (isChosen(slug)) {
            remove(slug);
            return;
        }
        if (chosen.length >= needed) {
            window.av?.toast?.(`Ya elegiste ${needed}. Quita uno para cambiarlo.`, { icon: 'bi-info-circle' });
            return;
        }
        chosen.push({ slug, name: toggle.dataset.name, price: Number(toggle.dataset.price) });
        save();
        render();
        track('BundleItemAdd', slug);
        if (chosen.length === needed) {
            addBtn.focus({ preventScroll: true });
        }
    });

    chosenList.addEventListener('click', (event) => {
        const chip = event.target.closest('[data-av-bundle-remove]');
        if (chip) {
            remove(chip.dataset.avBundleRemove);
        }
    });

    addBtn.addEventListener('click', async () => {
        addBtn.disabled = true;
        const result = await window.av?.cart?.addBundle?.({ category, bundle, items: chosen.map((c) => c.slug), replace: replaceId });
        if (result?.ok) {
            chosen = [];
            save();
            try { sessionStorage.removeItem(replaceKey); } catch { /* sin almacenamiento */ }
            if (replaceId) {
                location.href = '/carrito';
                return;
            }
        }
        render();
    });

    // Las páginas nuevas del grid (carga por partes o filtros) llegan sin estado: se sincronizan al entrar.
    if (grid) {
        new MutationObserver(syncToggles).observe(grid, { childList: true });
    }

    render();
}
