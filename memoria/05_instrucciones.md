# Instrucciones por fase y bloque — AppVentas

> **Léelo al inicio de cada fase y de cada bloque:** la sección 1 (general) la primera vez en cada sesión; la sección de la fase al empezarla; la del bloque antes de presentarlo al usuario.
> Solo se modifica si el usuario aprueba una decisión que cambia cómo se hará un bloque futuro (con su entrada en `02_cambios.md`).
> Creado el 2026-12-05.

---

# 1. Instrucciones generales (aplican siempre)

## 1.1 Código C# (.NET 10)
- *Nullable* activado; `async`/`await` de punta a punta con `CancellationToken`.
- **Capas:** controladores delgados → servicios (reglas de negocio) → repositorios (solo llaman SPs con Dapper).
- Inyección de dependencias para todo. Configuración con el patrón *Options* (`IOptions<T>`).
- DTOs y ViewModels como `record` cuando sea posible. Nunca pases entidades de BD directamente a las vistas.
- **Validación:** DataAnnotations en ViewModels + validación en el servidor siempre. La validación del cliente es solo una ayuda.
- **Errores de negocio:** un tipo `Result`/`Result<T>` con código y mensaje en español; las excepciones son para lo inesperado.
- Todo POST lleva token antiforgery (formularios con *tag helpers*; `fetch` con el encabezado `RequestVerificationToken`).
- Fechas: UTC en BD y servicios; conversión a `America/Mexico_City` solo al mostrar.
- Dinero: `decimal`, formateado con cultura `es-MX` ("$1,234.00 MXN").

## 1.2 Base de datos y SPs
- Lee el protocolo del prompt (§9.2) antes de tocar la BD.
- Parámetros tipados; listas como *table-valued parameters* cuando haga falta.
- **Paginación:** `OFFSET … ROWS FETCH NEXT … ROWS ONLY` con orden estable (nombre + Id).
- **Códigos de error de negocio** (`THROW`), traducidos a mensajes en español en el servicio:

| Código | Significado |
|---|---|
| 50001 | No encontrado |
| 50002 | Datos inválidos |
| 50003 | Transición de estado no permitida |
| 50004 | Conflicto (duplicado o versión desactualizada) |
| 50005 | Sin permiso para la operación |

- **Encabezado de cada SP** (comentario ligero):
  ```sql
  /* catalog.usp_Items_GetPagedByCategory · F2/B2.1 · AAAA-MM-DD
     Devuelve elementos activos de una categoría, paginados y ordenados por nombre. */
  ```
- Índices para toda columna usada en filtros u orden frecuentes. Claves foráneas siempre declaradas.
- Columnas de auditoría en tablas de negocio: `CreatedAt`, `CreatedBy`, `UpdatedAt`, `UpdatedBy`.
- Borrado lógico (`IsActive` / `IsDeleted`) en catálogo, usuarios y pedidos. No se borran físicamente.

## 1.3 Front-end
- Vistas Razor + *partials* + *View Components*. JavaScript **vanilla** en módulos (`wwwroot/js/<modulo>.js`); jQuery solo para la validación que trae la plantilla.
- **Orden de CSS:** `tokens.css` → `bootstrap-overrides.css` → `components.css` → CSS por página.
- Clases propias con prefijo `av-` (`av-card`, `av-chip`, `av-sheet`).
- Sin estilos en línea ni `<script>` en línea, salvo el script de tema en el `<head>` (evita el parpadeo).
- Imágenes con `loading="lazy"`, dimensiones declaradas y `alt` en español.

## 1.4 Tokens de diseño

**Color**

| Token | Claro | Oscuro | Uso |
|---|---|---|---|
| `--av-bg` | `#FFFFFF` | `#0F0F10` | Fondo principal |
| `--av-surface` | `#F5F5F7` | `#1C1C1E` | Secciones, tarjetas |
| `--av-surface-2` | `#FAFAFA` | `#2C2C2E` | Capas elevadas, hoja de detalle |
| `--av-text` | `#1D1D1F` | `#F5F5F7` | Texto principal |
| `--av-text-2` | `#6E6E73` | `#A1A1A6` | Texto secundario |
| `--av-cold` | `#5B6B7F` | `#8FA9C4` | Acento frío no interactivo |
| `--av-border` | `#D2D2D7` | `#38383A` | Divisores y bordes |
| `--av-coral` | `#C8432F` | `#FF6F61` | **Solo interactivos**: botón principal, enlaces, chip activo |
| `--av-coral-hover` | `#B23A28` | `#FF8A7A` | Hover y presionado |
| `--av-coral-soft` | `#E8553F` | `#FF6F61` | Anillo de foco, íconos interactivos |
| `--av-on-coral` | `#FFFFFF` | `#1D1D1F` | Texto sobre botón coral |

Contrastes verificados: texto blanco sobre `#C8432F` 4.88:1; `#1D1D1F` sobre `#FF6F61` 6.17:1; `#FF8A7A` sobre `#1C1C1E` 7.43:1. `#FF6F61` sobre blanco es 2.73:1, así que **nunca** se usa para texto en modo claro.

**Tipografía** (Inter + respaldo `system-ui, -apple-system, "Segoe UI", Roboto, sans-serif`)

| Token | Valor |
|---|---|
| `--av-fs-sm` | `clamp(0.875rem, 0.85rem + 0.1vw, 0.9375rem)` |
| `--av-fs-base` | `clamp(1rem, 0.96rem + 0.2vw, 1.125rem)` |
| `--av-fs-lg` | `clamp(1.125rem, 1.05rem + 0.35vw, 1.3125rem)` |
| `--av-fs-h3` | `clamp(1.25rem, 1.1rem + 0.75vw, 1.75rem)` |
| `--av-fs-h2` | `clamp(1.5rem, 1.2rem + 1.5vw, 2.5rem)` |
| `--av-fs-h1` | `clamp(2rem, 1.4rem + 3vw, 3.5rem)` |

Interlineado 1.5 en texto y 1.15 en títulos; `letter-spacing: -0.01em` en títulos. Pesos 400, 500, 600 y 700. Ningún texto por debajo de 12 px.

**Espaciado, forma y movimiento**

| Grupo | Valores |
|---|---|
| Espaciado (base 4 px) | 4 · 8 · 12 · 16 · 24 · 32 · 48 · 64 · 96 |
| Radios | `--av-r-sm` 8 px · `--av-r-md` 12 px · `--av-r-lg` 20 px · `--av-r-pill` 999 px |
| Sombras (claro) | `--av-shadow-1: 0 1px 2px rgb(0 0 0/.06), 0 1px 3px rgb(0 0 0/.08)` · `--av-shadow-2: 0 8px 24px rgb(0 0 0/.08)`; en oscuro se reemplazan por bordes |
| Duraciones | `--av-dur-fast` 150 ms · `--av-dur-base` 250 ms · `--av-dur-slow` 350 ms |
| Curvas | `--av-ease-out: cubic-bezier(0.22, 1, 0.36, 1)` · `--av-ease-in-out: cubic-bezier(0.65, 0, 0.35, 1)` |
| Puntos de quiebre | Los de Bootstrap: 576 · 768 · 992 · 1200 · 1400 px |
| Áreas táctiles | Mínimo 44 × 44 px |
| Tamaños de tarjeta del grid | S 150 px · M 200 px · L 260 px (ancho mínimo); vista compacta = 75 % |

## 1.5 Reglas de color (obligatorias)
- **Coral solo en elementos interactivos:** botones, enlaces, chips y controles seleccionables, foco, indicador del carrito.
- **Fríos para información no interactiva:** etiquetas, íconos informativos, insignias de estado.
- **Estados de pedido:** tonos fríos (azul, teal, violeta, gris) + ícono + texto, con contraste ≥ 4.5:1. Los valores exactos se proponen al usuario en B1.4.
- **Errores:** propuesta para aprobar en B1.4. El error se marca **en el control afectado** (borde e ícono coral oscuro, que es interactivo) y el mensaje va en texto normal con ícono, sin bloques rojos.
- Fondos siempre en la gama de blancos (claro) o grises neutros (oscuro). Sin degradados llamativos.

## 1.6 UX
- **Cada interacción tiene respuesta:** hover, presionado (escala 0.97), foco visible, cargando (*skeleton* o indicador), éxito (toast breve) y error (mensaje junto al control).
- **Animación solo en lo interactivo o importante:** apertura de la hoja, aparición de resultados, carrito, toasts. Lo demás aparece sin animación o con un *fade* muy breve.
- **Desenfoque translúcido** (`backdrop-filter`) solo en la barra de navegación y en el fondo de la hoja.
- `prefers-reduced-motion: reduce` → sin desplazamientos ni escalas; solo cambios de opacidad.
- **Estados vacíos** con título, una línea y una acción ("Prueba otra búsqueda").
- **Textos:** frases cortas, verbo primero en botones ("Agregar al carrito", "Ver detalle"), sin signos de exclamación en mensajes del sistema, tuteo.
- **Mejora progresiva opcional:** View Transitions API para navegar entre páginas, con alternativa sin animación.

## 1.7 Accesibilidad
- Contraste AA mínimo; foco visible siempre (`:focus-visible` con `--av-coral-soft`).
- Todo se puede usar con teclado; la hoja y los modales atrapan el foco y cierran con Esc.
- `aria-label` en botones de solo ícono; `aria-live` para resultados de búsqueda y toasts.
- Etiquetas `<label>` en todos los campos; mensajes de error asociados con `aria-describedby`.

## 1.8 Seguridad
- Cookies de sesión `HttpOnly`, `Secure` y `SameSite=Lax`. HTTPS obligatorio fuera de local.
- Autorización por **permisos** en controladores y acciones; nunca solo por ocultar botones.
- **Archivos subidos:** validar extensión **y** contenido, límite de tamaño, nombre aleatorio y carpeta fuera de `wwwroot`. Se sirven por un controlador que verifica el permiso o el token.
- Tokens de acceso (pedido, vinculación): aleatorios criptográficamente seguros; en BD solo su hash SHA-256.
- Nunca registres en logs contraseñas, tokens, claves entregadas ni datos de pago.
- Límite de intentos en el inicio de sesión y en los endpoints públicos sensibles.

## 1.9 Rendimiento
- Caché en memoria para catálogo, configuración y permisos, con invalidación explícita al editar.
- Respuestas de carga dinámica: solo el HTML parcial o JSON necesario (páginas de 24 elementos).
- Compresión de respuestas y caché de archivos estáticos.

## 1.10 Hub `/dev` y *checks*
```csharp
public interface IDevCheck
{
    string Block { get; }        // "B2.4"
    string Name { get; }         // "Búsqueda por nombre"
    string Description { get; }
    Task<DevCheckResult> RunAsync(CancellationToken ct);
}
// DevCheckResult: Status (Ok | Warning | Fail), Message, Duration, Details opcional
```
- Los *checks* usan los mismos servicios que la app. Si escriben datos, los crean con un prefijo `__dev__` y los limpian al terminar.
- Cada página de bloque muestra: *checks* con botón "Probar", "Probar todo", últimos 20 errores del log relacionados y enlaces a las páginas del bloque.

## 1.11 Pruebas
- Nombres: `Metodo_Escenario_ResultadoEsperado`.
- Las pruebas de integración usan `AppVentas_Test`, recreada con `herramientas/recrear-bd.ps1` antes de cada ronda.
- **Lista manual base** (en todo bloque con interfaz): anchos 360 · 390 · 768 · 1024 · 1280 · 1920 px; vertical y horizontal en móvil y tablet; modo claro y oscuro; navegación con teclado; `prefers-reduced-motion`.

## 1.12 Git
- Commit al cerrar cada bloque: `[F#/B#.#] Descripción`. Etiqueta `fase-N` al cerrar cada fase.
- Si hay repositorio remoto, *push* después de cada commit confirmado.
- Nunca se suben secretos, la carpeta de almacenamiento ni archivos de configuración local.

---

# 2. Instrucciones por fase y bloque

## F0 — Preparación del proyecto
Sigue el prompt §8 al pie de la letra. No hay hub `/dev` todavía: la verificación es compilar, ejecutar y `dotnet test`.

**Decisiones aprobadas por el usuario (2026-12-05) que ajustan §8:**
- Raíz del proyecto: `C:\Users\axelv\Documents\Code\AppVentas`.
- Carpeta de scripts de BD: `scripts_db/` (en vez de `scripts bd/`). Ver A-015.
- LibMan CLI como **herramienta local** del repositorio (`dotnet new tool-manifest` + `dotnet tool install Microsoft.Web.LibraryManager.Cli`; se restaura con `dotnet tool restore`). La instalación se confirma con el usuario en B0.2/B0.3.
- Fuente Inter: proveedor `jsdelivr` de LibMan con el paquete `@fontsource-variable/inter` (`.woff2` + licencia OFL en `wwwroot/fonts/`). Ver A-013.
- Cadena de conexión: la de la web en `user-secrets`; las pruebas usan `tests/AppVentas.Tests/appsettings.Test.json` (sin secretos, apunta a `AppVentas_Test`) con opción de sobrescribirla por variable de entorno.

**Criterios de cierre de F0:** memoria creada y registrada; herramientas verificadas; solución compilando; la plantilla abre en el navegador; `dotnet test` en verde; commit y etiqueta `fase-0`.

---

## F1 — Fundamentos
**Propósito:** dejar listo todo lo que las demás fases usan. Ningún bloque de F2 en adelante debe necesitar rehacer algo de aquí.

### B1.1 — Base de datos y acceso a datos
- **Consultar al usuario:** nombre de la instancia SQL local (si no es `.\SQLEXPRESS`).
- `00_crear_bd.sql` usa `$(NombreBD)` (variable de `sqlcmd`). Los scripts `01`–`04` **no** mencionan el nombre de la BD; se ejecutan con `-d`.
- `recrear-bd.ps1`:
  - parámetros `-Servidor` (por defecto `.\SQLEXPRESS`), `-Base`, `-SinDemo` y `-Forzar`;
  - elimina la BD si existe (solo si se llama `AppVentas_Test` o se confirma con `-Forzar`);
  - ejecuta `00`–`04` con `sqlcmd -C -b -f 65001` y reporta éxito o el script que falló.
- `dbo.SchemaVersions`: `Id` (nombre del script), `AppliedAt`, `Block`, `Description`.
- `ISqlConnectionFactory` lee la cadena desde la configuración (`ConnectionStrings:AppVentas`).
- **Criterios:** ambas BD creadas; `recrear-bd.ps1` funciona dos veces seguidas; la prueba de integración llama `usp_System_Ping`.
- ***Checks*:** conexión a la BD; versión de SQL Server; últimos scripts aplicados.

### B1.2 — Hub `/dev`
- Sigue §1.10. Diseño provisional (se reestiliza en B1.4).
- El índice muestra todas las fases y bloques de `03_pasos.md` (lista estática en código o JSON), con el estado de sus *checks*.
- **Criterios:** `/dev`, `/dev/bloque/B1.1`, `/dev/bloque/B1.2` y `/dev/api/checks?bloque=B1.1` funcionan; en un entorno distinto de `Development` responden 404.
- ***Checks*:** descubrimiento de *checks*; endpoint JSON.

### B1.3 — Logs y manejo de errores
- `logs.ErrorLogs`: `OccurredAt`, `Level`, `Source`, `Message`, `StackTrace`, `Path`, `UserId`, `RequestId`, `Block` (opcional).
- `logs.EventLogs`: `OccurredAt`, `EventType`, `Entity`, `EntityId`, `UserId`, `Description`, `Data` (JSON).
- `logs.AnalyticsEvents`: `OccurredAt`, `EventType` (PageView, Search, SearchNoResults, ActionClick, ItemView, AddToCart, OrderCreated…), `Channel` (Web, Telegram, WhatsApp), `SessionId`, `UserId`, `Data` (JSON). Sin IP en claro.
- El registro de errores usa una ruta alternativa si la BD falla (log de archivo del framework) y nunca lanza excepciones.
- Páginas 404/500 con el estilo del sitio (provisional hasta B1.4), mensaje claro y botón a Inicio. La 500 muestra el `RequestId`.
- **Criterios:** un error provocado desde `/dev` aparece en el visor con su `RequestId`; el usuario ve la página 500 amigable.
- ***Checks*:** escribir y leer un error de prueba; un evento; un evento de analítica.

### B1.4 — Sistema de diseño y layout
- **Consultar al usuario:** colores de estados de pedido y tratamiento de errores (§1.5); contenido inicial del `aside`; logotipo o texto del nombre.
- Implementa los tokens de §1.4 como variables CSS en `:root` y `[data-bs-theme="dark"]`.
- Mapea los tokens a Bootstrap (`--bs-body-bg`, `--bs-body-color`, `--bs-link-color`, `--bs-primary`, `--bs-border-color`, etc.) **sin compilar Sass**.
- Tema: `localStorage` (`av-theme`: `auto` | `light` | `dark`); en `auto` sigue `prefers-color-scheme`; el script del `<head>` lo aplica antes de pintar.
- **Componentes:**

| Componente | Notas |
|---|---|
| Botón principal | Coral, píldora |
| Botón secundario | Borde neutro, texto coral |
| Botón de ícono | Área táctil de 44 px |
| Chip | Normal / activo (relleno coral) |
| Control segmentado | |
| Tarjeta de elemento | Imagen, título, dato frío, precio |
| Tarjeta destacada | Para Promociones y Arma tu paquete |
| Campos | Con estado de error según §1.5 |
| Toast | |
| *Skeleton* | |
| Insignia de estado | Tonos fríos |
| Hoja (*sheet*) | 80 % en escritorio, desde abajo en móvil |
| Modal | |

- **Layout público:**
  - `nav` fija con desenfoque translúcido, menú colapsable en móvil, selector de tema e indicador del carrito;
  - `aside` a la derecha en escritorio, debajo del contenido en móvil;
  - pie sencillo.
- **Criterios:** `/dev/diseno` muestra todos los componentes en ambos temas; contraste verificado; sin parpadeo al recargar en oscuro; el usuario aprueba la lista responsiva.
- ***Checks*:** los archivos CSS y la fuente cargan; el script de tema existe en el layout.

### B1.5 — Autenticación, roles y permisos
- Tablas: `auth.Users` (`Phone` único en formato E.164, `Email` opcional, `PasswordHash`, `SecurityStamp`, `FailedAttempts`, `LockoutEnd`, `MustChangePassword`, `IsActive`), `auth.Roles`, `auth.Permissions` (`Code`, `Description`, `Module`), `auth.RolePermissions`, `auth.UserRoles`.
- `PasswordHasher<T>` viene en el framework compartido de ASP.NET Core; si no se resuelve, consulta antes de agregar `Microsoft.Extensions.Identity.Core`.
- **Bloqueo:** 5 intentos fallidos → 15 minutos (valores en configuración).
- **Permisos:**
  - se cargan como *claims* al iniciar sesión;
  - `SecurityStamp` se revisa periódicamente; si cambió (roles, permisos o contraseña), la sesión se renueva o se cierra;
  - política dinámica (`IAuthorizationPolicyProvider`) + atributo `[HasPermission("Orders.Confirm")]`;
  - constantes de permisos en una clase `Permissions` agrupada por módulo.
- **Permisos base:** `Dev.Access`, `Admin.Access`, `Catalog.View`, `Catalog.Edit`, `Orders.View`, `Orders.Confirm`, `Orders.Deliver`, `Users.Manage`, `Roles.Manage`, `Settings.Manage`, `Logs.View`, `Stats.View`.
- **Usuario inicial:** teléfono y contraseña temporal los escribe el usuario en `user-secrets` (`Seed:AdminPhone`, `Seed:AdminPassword`); se crea con los roles Administrador y Desarrollador y `MustChangePassword = 1`.
- Vista de inicio de sesión provisional para administración (la pública se hace en B4.1).
- **Criterios:** `/dev` exige `Dev.Access`; un usuario sin permiso recibe 403; el bloqueo funciona; quitar un permiso surte efecto sin volver a compilar. Resolver A-004.
- ***Checks*:** hash y verificación; política de permisos; bloqueo (con usuario `__dev__`).

### B1.6 — Área de administración (base)
- Layout propio: barra lateral colapsable con íconos y texto, encabezado con usuario y tema.
- Menú construido según los permisos del usuario.
- Panel provisional con tarjetas vacías ("Disponible en F5").
- **Criterios:** solo entra quien tiene `Admin.Access`; el menú cambia según los permisos.

### B1.7 — Publicación de prueba (opcional)
- **Consultar al usuario:** si quiere hacerla ahora (recomendado para detectar pronto problemas del hosting).
- Guía paso a paso: crear sitio y BD en el panel, pedir HTTPS por ticket, obtener el perfil de publicación o los datos FTP, ejecutar `01`–`03` en la BD del hosting.
- Agrega en `/dev` un hub de SignalR de prueba que muestre el transporte negociado.
- **Criterios:** el sitio abre en `*.runasp.net`; inicio de sesión correcto; `/dev` accesible solo con el permiso y la configuración; transporte de SignalR anotado en A-003.

---

## F2 — Catálogo
**Propósito:** el sitio público que el visitante explora, y su administración. Aquí se concentra la experiencia "tipo Apple": claridad, espacio y animación solo donde ayuda.

### B2.1 — Modelo del catálogo
- **Consultar al usuario:** el modelo completo antes de crear tablas.
- **Propuesta base:**

| Tabla | Contenido |
|---|---|
| `catalog.Categories` | `Name`, `Slug`, `Description`, `ImagePath`, `SortOrder`, `GridSize` (S/M/L), `IsActive` |
| `catalog.CategoryAttributes` | Atributos propios de cada categoría: `Key`, `Label`, `DataType`, `IsFilterable`, `SortOrder` (p. ej., Películas: `director`, `actors`, `genre`, `year`, `quality`) |
| `catalog.Items` | `CategoryId`, `Name`, `Slug`, `ShortDescription`, `Description`, `ImagePath`, `Price`, `DeliveryType` (File / Key / Link), `IsFeatured`, `IsActive` |
| `catalog.ItemAttributeValues` | `ItemId`, `AttributeId`, `Value` |
| `catalog.ActionTypes` | Los 9 tipos de botón y su comportamiento |
| `catalog.CategoryActions` | `CategoryId`, `ActionTypeId`, `Label`, `Icon`, `IsEnabled`, `SortOrder`, `Config` (JSON) |

- **Los 9 tipos de acción** (todos disponibles en cualquier categoría; la etiqueta y la configuración cambian por categoría):

| # | Tipo | Diseño | Comportamiento | Ejemplo de configuración |
|---|---|---|---|---|
| 1 | Creator | Chip | Filtra por un atributo de persona | Películas → `director`/`actors` · Música → `artist` · Programas/Apps → `developer` |
| 2 | Genre | Chip con menú | Filtra por un atributo de categoría | `genre` o `category` |
| 3 | Collections | Chip | Muestra conjuntos completos | Series completas / Discografías / Suites / Packs |
| 4 | New | Chip | Recientes por fecha de alta o atributo de año/versión | Estrenos / Lanzamientos / Nuevas versiones |
| 5 | Format | Control segmentado | Filtra por un atributo de formato | Calidad HD/4K · MP3/FLAC · Windows/Mac · Android/iOS |
| 6 | Popular | Chip | Ordena por número de pedidos | Más pedidos |
| 7 | Promotions | Tarjeta destacada | Muestra elementos en promoción (B2.6) | Promociones |
| 8 | Bundle | Tarjeta destacada | Abre el armador de paquetes (B2.6) | Arma tu paquete |
| 9 | Recommend | Botón con ícono | Sugiere elementos aleatorios destacados | Recomiéndame algo |

- Imágenes: subcarpeta `catalogo/` dentro de `Storage:RootPath` (fuera de `wwwroot`), servidas por un controlador con caché. Formatos JPG, PNG y WebP; máximo 2 MB (en configuración).
- **Datos demo:** 4 categorías (Películas, Música, Programas, Aplicaciones), ≥ 40 elementos ficticios cada una con atributos, para probar la carga dinámica y los filtros. Sin marcas ni títulos reales.
- **Criterios:** SP paginado ordenado por nombre; búsqueda por nombre y atributos; filtros por tipo de acción; pruebas de integración de cada SP.
- ***Checks*:** conteo por categoría; página 1 y 2 sin repetidos; búsqueda; cada tipo de filtro.

### B2.2 — Inicio
- Sección principal: título grande, una o dos líneas de descripción y botón principal "Ver servicios". Mucho espacio en blanco.
- Ejemplos: un estante horizontal por categoría con elementos destacados (desplazamiento táctil, flechas en escritorio).
- `aside`: contenido de la configuración (semilla ahora; editable en B5.3). Por ejemplo, "Cómo comprar en 3 pasos" y la promoción vigente.
- Animación de entrada: aparición suave de las secciones al entrar en pantalla (una vez, sin rebotes).
- **Criterios:** carga rápida; legible a 360 px; aprobado por el usuario.

### B2.3 — Servicios
- Grid de tarjetas de categoría (imagen, nombre y descripción corta), con hover sutil.
- URL: `/servicios` y `/servicios/{slug}`.

### B2.4 — Página de categoría
- **Buscador:** debajo de la barra de navegación, `position: sticky`; espera 300 ms entre teclas; botón para limpiar; los resultados reemplazan el grid con transición suave; `aria-live` anuncia el número de resultados.
- **Barra de botones:**
  - solo las acciones activas de la categoría, en su orden;
  - en móvil, fila desplazable horizontalmente con indicador de que hay más;
  - un filtro activo se ve como chip coral con "×" para quitarlo;
  - los filtros se combinan con la búsqueda.
- **Grid:** `repeat(auto-fill, minmax(var(--av-card-min), 1fr))`; `--av-card-min` según el `GridSize` de la categoría. Interruptor "Vista compacta" (75 %) guardado en `localStorage`.
- **Carga dinámica:** páginas de 24; `IntersectionObserver` en un centinela al final; *skeletons* mientras carga; "No hay más elementos" al terminar; botón "Cargar más" como alternativa accesible.
- **Restaurar posición:** al ir a otra página (por ejemplo el carrito) y volver, recuperar desde `sessionStorage` la búsqueda, los filtros, las páginas cargadas y el scroll.
- **Analítica:** búsqueda (texto normalizado), sin resultados, clic en cada acción.
- **Lista manual extra:** búsqueda + filtro + scroll profundo + ir al carrito + volver = mismo estado.
- ***Checks*:** endpoint de página 1/2/3; búsqueda; cada acción activa de la categoría demo.

### B2.5 — Panel de detalle (80 %)
- **Consultar al usuario:** en móvil, ¿hoja desde abajo al 90–100 % de alto? (propuesta: sí; el 80 % aplica en escritorio y tablet).
- **Apertura:**
  - sin salir de la página: fondo con desenfoque y la hoja entra con `--av-dur-slow` y `--av-ease-out`;
  - `history.pushState` a `/servicios/{categoria}/{elemento}`; el botón Atrás o Esc la cierra y la lista queda intacta.
- **Entrada directa por URL:** se renderiza la categoría y la hoja abierta.
- **Contenido:** imagen grande, nombre, precio (o promoción con el precio anterior tachado), descripción, atributos de la categoría y tipo de entrega con ícono ("Recibes una clave").
- **Botones:** "Agregar al carrito" (principal; en F2 muestra "Disponible pronto" hasta B3.2), "Compartir" (Web Share API con alternativa de copiar enlace) y "Más de {creador}" (cierra la hoja y aplica el filtro).
- ***Checks*:** URL de detalle directa; datos del elemento; 404 amable si no existe.

### B2.6 — Promociones y "Arma tu paquete"
- **Consultar al usuario (obligatorio antes de diseñar):**
  - promociones: ¿precio fijo, porcentaje, vigencia, por elemento o por categoría?
  - paquetes: ¿N elementos por precio fijo, descuento por cantidad, solo dentro de una categoría?
- Propón un modelo mínimo según sus respuestas (por ejemplo `catalog.Promotions` y `catalog.Bundles`) y la experiencia: el armador muestra el progreso ("2 de 5 elegidos") y el ahorro.

### B2.7 — Administración del catálogo
- Listas con búsqueda y paginación; formularios en páginas propias (no modales largos); vista previa de la imagen; confirmación antes de desactivar.
- **Botones por categoría:** tabla con interruptor por acción, etiqueta editable, ícono (selector de Bootstrap Icons), orden (subir/bajar) y configuración guiada según el tipo (sin pedir JSON a mano).
- El tamaño del grid se elige con una vista previa.
- Cada cambio invalida la caché del catálogo y queda en `logs.EventLogs`.
- **Criterios:** un cambio en el admin se ve de inmediato en el sitio público; sin `Catalog.Edit` no se puede editar.

---

## F3 — Carrito y pedidos
**Propósito:** el flujo de compra por transferencia de punta a punta (contexto general §5.1).

### B3.1 — Modelo de ventas
- **Consultar al usuario:** modelo y máquina de estados; formato del código de pedido; datos para transferir (se capturan después en B5.3; ahora van en datos iniciales).
- **Propuesta:**

| Tabla | Contenido |
|---|---|
| `sales.Carts` / `sales.CartItems` | Carrito por `AnonymousId` (cookie) o `UserId` |
| `sales.Orders` | `Code` (p. ej., `AV-2612-7K4Q`), `AccessTokenHash`, `UserId` (opcional), `CustomerName`, `Phone`, `Email`, `Notes`, `Status`, `Total`, `PaymentMethod` (Transfer / Gateway), `Channel` |
| `sales.OrderItems` | Copia de nombre y precio al momento de comprar, `DeliveryType` |
| `sales.OrderStatusHistory` | Línea de tiempo con usuario y comentario |
| `sales.PaymentReceipts` | Ruta del comprobante, origen (Admin / Telegram / WhatsApp), fecha |
| `sales.Deliveries` | Por línea: tipo y valor (ruta de archivo, clave cifrada o enlace) |
| `sales.Payments` | Preparada para la pasarela (sin uso) |
| `sales.OrderStatusTransitions` | Transiciones permitidas |

- Las **claves entregadas** se guardan cifradas (ASP.NET Core Data Protection), no en texto plano.
- Transiciones validadas en el SP (error 50003 si no está permitida).
- `IPaymentGateway` con métodos de creación y confirmación, **sin implementación** (la registra un `NotImplementedGateway` desactivado por configuración).

### B3.2 — Carrito
- Elementos digitales: cantidad 1 por elemento; los paquetes entran como una línea con sus componentes.
- Al agregar: animación del ícono del carrito (pequeño rebote o contador) y toast con "Ver carrito".
- La página del carrito muestra el resumen, el total en MXN y dos opciones: "Agendar pedido" (principal) y "Pagar en línea — Próximamente" (deshabilitada visualmente, con explicación).

### B3.3 — Agendar pedido y ticket
- Teléfono: México por defecto (+52, 10 dígitos), guardado en E.164.
- **Ticket** (`/pedido/{codigo}?t={token}`):
  - código grande con botón copiar, estado con insignia, detalle, total;
  - instrucciones de transferencia desde la configuración;
  - "Guarda este enlace para consultar tu pedido";
  - versión para imprimir (CSS `@media print`).
- Si el usuario inició sesión, el pedido se asocia a su cuenta.
- Botones "Recibir en Telegram" y "Recibir en WhatsApp" con la etiqueta "Próximamente" hasta B6.4.
- **Criterios:** un invitado crea un pedido y vuelve a verlo solo con su enlace; sin el token correcto recibe 404.

### B3.4 — Gestión de pedidos (admin)
- Listado con insignias de estado, filtros y búsqueda por código o teléfono; los pendientes primero.
- Detalle: datos del cliente, líneas, comprobantes (vista previa), entregas y línea de tiempo.
- Acciones visibles según el estado y los permisos; las irreversibles piden confirmación.
- Entrega: por línea, según su tipo; al completar todas, "Marcar como enviada".
- **Criterios:** recorrer todos los estados desde el admin; una transición inválida muestra un error claro.

### B3.5 — Notificaciones en tiempo real
- Hub `/hubs/admin` con autorización `Orders.View`. Eventos: `OrderCreated` y `PaymentReceiptReceived`.
- En el panel: toast con enlace al pedido y contador en el menú "Pedidos". Reconexión automática con aviso discreto si se pierde la conexión.
- En `/dev/bloque/B3.5`: botón "Enviar aviso de prueba" y transporte negociado.

### B3.6 — Entrega al cliente
- En el ticket y (desde F4) en el historial: sección "Tus entregables" con archivo (botón "Descargar", enlace firmado y temporal), clave (oculta con botón "Mostrar" y "Copiar") o enlace ("Abrir").
- Cada descarga o revelación queda en `logs.EventLogs`.

---

## F4 — Cuenta de usuario
**Propósito:** que el cliente tenga su espacio sin que la cuenta sea obligatoria para comprar.

### B4.1 — Registro e inicio de sesión de clientes
- Registro breve: nombre, teléfono, correo opcional, contraseña (mínimo 8 caracteres, indicador de fortaleza) y casilla de aceptación del aviso de privacidad.
- Inicio de sesión con teléfono y contraseña; "Recordarme".
- Al iniciar sesión, el carrito de invitado se fusiona con el de la cuenta.
- **Consultar al usuario:** texto del aviso de privacidad (A-009); si el correo será obligatorio en el futuro.

### B4.2 — Perfil
- Secciones: Datos personales · Seguridad · Vinculaciones (B4.6/B6.4) · Métodos de pago (B4.6).
- Cambiar contraseña pide la actual y actualiza `SecurityStamp`.

### B4.3 — Historial de compras
- Lista con código, fecha, total e insignia de estado; detalle igual al ticket, con entregables.

### B4.4 — Vincular pedidos de invitado
- **Consultar al usuario** las opciones de A-008 antes de implementar.
- Implementación mínima segura: formulario "Agregar un pedido a mi cuenta" con código + token (o pegando el enlace del ticket).

### B4.5 — Recuperación de contraseña
- Sin correo (A-001): el admin genera una contraseña temporal desde B5.2 (o un acceso provisional en este bloque) y el usuario debe cambiarla al entrar.
- Deja preparado el servicio de códigos de recuperación para que F6 lo envíe por bot.

### B4.6 — Secciones preparadas
- Tarjetas con "Próximamente" y una línea explicativa. Sin botones falsos que parezcan funcionar.

---

## F5 — Administración y estadísticas
**Propósito:** que el administrador opere todo el sitio sin tocar código ni la BD.

### B5.1 — Panel principal
- Tarjetas: pedidos pendientes por estado (cada una lleva a la lista filtrada), ingresos del día y la semana, visitas del día, búsquedas sin resultados de la semana.

### B5.2 — Usuarios, roles y permisos
- Matriz de permisos: filas = permisos agrupados por módulo, columnas = roles, casillas con guardado inmediato y confirmación.
- No se puede quitar el último usuario con `Users.Manage` ni `Dev.Access` (protección contra bloqueo total).

### B5.3 — Herramientas del sitio
- Configuración en `dbo.SiteSettings` (clave/valor tipado) con caché. Editor agrupado: General · Inicio · Aside · Pagos por transferencia · Bots · Legal · Mantenimiento.
- **Modo mantenimiento:** el sitio público muestra una página de mantenimiento; admin y `/dev` siguen funcionando.
- **Visor de logs:** filtros por tipo, fecha, texto y usuario; detalle con stack trace (solo con `Logs.View`).
- **Depuración:** borrar logs anteriores a N días, con vista previa de cuántos registros se eliminarán y confirmación.

### B5.4 — Estadísticas
- **Métricas:**
  - visitas por día y canal;
  - búsquedas más frecuentes y **sin resultados**;
  - elementos más vistos vs. más pedidos;
  - clics por botón de categoría;
  - conversión carrito → pedido;
  - pedidos por estado;
  - ingresos en MXN por periodo;
  - tiempo promedio de comprobante → confirmación y de confirmación → entrega.
- SPs de agregación con rango de fechas; las gráficas se adaptan al tema (colores de los tokens; el coral solo para resaltar la serie seleccionada).
- Exportación CSV por gráfica.

---

## F6 — Bots
**Propósito:** que el cliente pueda explorar, recibir su ticket, enviar su comprobante y recibir su entrega por Telegram o WhatsApp, con los mismos datos y servicios que el sitio.

**Al iniciar F6:** revisar A-002, A-005, A-006 y A-007; confirmar que el hosting tiene HTTPS; confirmar con el usuario qué bot va primero (propuesta: Telegram, por costo cero).

### B6.1 — Núcleo de bots
- `bot.Links` (canal, chat/teléfono, `UserId` u `OrderId`, fecha, activo), `bot.LinkCodes` (código, destino, expiración de 30 min, usado), `bot.Messages` (entrada/salida, resumen sin datos sensibles).
- `IMessagingChannel` (enviar texto, enviar documento, enviar botones) y un `BotCommandRouter` compartido. Comandos: vincular, catálogo, buscar, mis pedidos, enviar comprobante, ayuda.
- Los bots **solo inician mensajes** a chats vinculados.

### B6.2 — Telegram
- **Consultar al usuario:** agregar el paquete `Telegram.Bot` (recomendado) o usar HTTP directo.
- Token en secretos (`Telegram:BotToken`); *secret token* del webhook en secretos.
- Local: servicio en segundo plano con long polling (solo en `Development`). Producción: endpoint `/webhooks/telegram`.
- Menú con botones en línea; las fichas de catálogo incluyen el enlace al sitio.
- Comprobante (foto o documento) de un pedido vinculado → se guarda, el pedido pasa a "Comprobante recibido" y SignalR avisa al panel.

### B6.3 — WhatsApp
- **Consultar al usuario:** costos (A-005) y si usará plantillas para avisos fuera de 24 h.
- Endpoint `/webhooks/whatsapp`: verificación GET (`hub.challenge`) y validación de la firma `X-Hub-Signature-256` en cada POST.
- Envíos por la API de Graph con `HttpClient` tipado; registrar cada mensaje cobrable en `bot.Messages` para estimar costos.

### B6.4 — Integración en el sitio
- Botones activos en el ticket y en el perfil: generan el código y abren `t.me/...` o `wa.me/...`; la página consulta el estado y muestra "Vinculado" al completarse.
- Opción "Desvincular" en el perfil.

---

## F7 — Publicación
**Propósito:** dejar la versión 1.0 funcionando en MonsterASP.

### B7.1 — Preparación de producción
- Lista de verificación de configuración de producción: cadena, secretos, rutas de almacenamiento, `Dev:EnabledInProduction=false`, modo de bots (webhook), cultura y zona horaria.
- Comparar `SchemaVersions` local vs. hosting y aplicar los incrementales faltantes en orden.

### B7.2 — Publicación y verificación
- Pruebas de humo por fase: navegar el catálogo, crear un pedido, recorrer estados desde el admin, recibir aviso SignalR, descargar un entregable, vincular un bot y enviar un comprobante.
- Registrar resultados en Avisos (resolver los que apliquen) y etiquetar `v1.0`.

---

## F8 — Pasarela de pago
No se implementa. Cuando el usuario elija la plataforma, se planifican sus bloques con él y se agregan a `03_pasos.md` con aprobación.
