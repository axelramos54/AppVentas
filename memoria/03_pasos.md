# Plan de pasos — AppVentas

> Todo el proyecto dividido en **fases → bloques → tareas**, para asegurar que cada bloque sea funcional, íntegro y completo antes de pasar al siguiente.
> **Solo se actualiza** cuando una tarea queda **completamente programada, probada y 100 % funcional, con confirmación del usuario**, o cuando un aviso la marca.
> Agregar, quitar o modificar tareas requiere aprobación del usuario y una entrada en `02_cambios.md`.
>
> **Leyenda:** `- [ ]` pendiente · `- [x] … ✅ AAAA-MM-DD` completada y confirmada · `⚠️ A-###` aviso abierto · `☑️ A-###` aviso resuelto
> Cada bloque incluye, aunque no se repita en sus tareas: registro en Cambios, *checks* en `/dev` (desde B1.2), ronda de pruebas y commit al cerrar.

---

## Estado actual

- **Último bloque cerrado:** B3.6 — Entrega al cliente (2026-12-16) · cierra F3
- **Bloque en curso / siguiente:** B4.1 — Registro e inicio de sesión de clientes (F4) · **implementado, en revisión del usuario** (decisiones 1A, 2A, correo opcional sin repetirse, 4A, sin vinculación automática) · falta su confirmación para cerrar
- **Fecha de inicio del proyecto:** 2026-12-05

---

## F0 — Preparación del proyecto

### B0.1 — Memoria del proyecto
- [x] T0.1.1 Crear la carpeta `memoria/` en la raíz. ✅ 2026-12-05
- [x] T0.1.2 Crear los 5 archivos de memoria desde `plantillas/` (reemplazar `{FECHA_INICIO}`). ✅ 2026-12-05
- [x] T0.1.3 Crear `CLAUDE.md` en la raíz desde `plantillas/CLAUDE_raiz.md`. ✅ 2026-12-05
- [x] T0.1.4 Registrar en Cambios la creación de la memoria. ✅ 2026-12-05

### B0.2 — Verificación de herramientas ☑️ A-012
- [x] T0.2.1 Ejecutar las verificaciones del prompt (§8.2) y anotar versiones. ✅ 2026-12-06
- [x] T0.2.2 Informar al usuario lo que falte y cómo instalarlo (sin instalar nada sin permiso). ✅ 2026-12-06
- [x] T0.2.3 Volver a verificar cuando el usuario confirme la instalación. ✅ 2026-12-06
- [x] T0.2.4 Registrar las versiones finales en Cambios. ✅ 2026-12-06

### B0.3 — Plantilla base MVC
- [x] T0.3.1 `git init`, `.gitignore` y exclusiones; preguntar por el repositorio remoto. ✅ 2026-12-06
- [x] T0.3.2 Crear la solución `AppVentas`, `src/AppVentas.Web` (MVC, net10.0) y `tests/AppVentas.Tests` (xUnit). ✅ 2026-12-06
- [x] T0.3.3 Crear la estructura de carpetas (prompt §8.3). ✅ 2026-12-06
- [x] T0.3.4 Agregar los paquetes preaprobados (Dapper, Microsoft.Data.SqlClient). ✅ 2026-12-06
- [x] T0.3.5 Instalar con LibMan: Bootstrap Icons, cliente SignalR, Chart.js, Inter (con licencia). ☑️ A-013 ✅ 2026-12-06
- [x] T0.3.6 Configurar `user-secrets`, cadena de conexión local, cultura `es-MX` y zona horaria. ⚠️ A-007 ✅ 2026-12-06
- [x] T0.3.7 Crear `scripts_db/` (00–04 con encabezado), `historial/` y el esqueleto de `herramientas/recrear-bd.ps1`. ⚠️ A-015 ✅ 2026-12-06
- [x] T0.3.8 Compilar, ejecutar la plantilla y pasar `dotnet test`. ☑️ A-016 ✅ 2026-12-06
- [x] T0.3.9 Commit `[F0/B0.3] Plantilla base MVC` y etiqueta `fase-0`. ✅ 2026-12-06

---

## F1 — Fundamentos

### B1.1 — Base de datos y acceso a datos ☑️ A-012
- [x] T1.1.1 `00_crear_bd.sql` con variable `$(NombreBD)`; crear `AppVentas` y `AppVentas_Test` en local. ✅ 2026-12-06
- [x] T1.1.2 Esquemas `auth`, `catalog`, `sales`, `bot`, `logs` y tabla `dbo.SchemaVersions`. ✅ 2026-12-06
- [x] T1.1.3 `herramientas/recrear-bd.ps1` funcional (recrea una BD desde los scripts 00–04). ✅ 2026-12-06
- [x] T1.1.4 `ISqlConnectionFactory` y base de repositorios con Dapper. ✅ 2026-12-06
- [x] T1.1.5 SP `dbo.usp_System_Ping` y servicio de salud de la BD. ✅ 2026-12-06
- [x] T1.1.6 Pruebas de integración: conexión y `SchemaVersions`. ✅ 2026-12-06
- [x] T1.1.7 *Checks* del bloque (visibles desde B1.2). ✅ 2026-12-06

### B1.2 — Hub de desarrollador `/dev` ☑️ A-004
- [x] T1.2.1 Área `Dev`, accesible solo en `Development` (temporal). ✅ 2026-12-06
- [x] T1.2.2 Contrato `IDevCheck` y descubrimiento automático por bloque. ✅ 2026-12-06
- [x] T1.2.3 Página índice `/dev` con fases, bloques y estado. ✅ 2026-12-06
- [x] T1.2.4 Página `/dev/bloque/{id}`: funciones, estado, pruebas rápidas y últimos errores. ✅ 2026-12-06
- [x] T1.2.5 Endpoint JSON `/dev/api/checks?bloque={id}`. ✅ 2026-12-06
- [x] T1.2.6 *Checks* de B1.1 y B1.2. ✅ 2026-12-06

### B1.3 — Logs y manejo de errores ⚠️ A-017
- [x] T1.3.1 Tablas y SPs `logs.ErrorLogs`, `logs.EventLogs`, `logs.AnalyticsEvents`. ✅ 2026-12-06
- [x] T1.3.2 Servicios `IErrorLogger`, `IEventLogger`, `IAnalyticsTracker` (si fallan, la app no se cae). ✅ 2026-12-06
- [x] T1.3.3 Middleware global de excepciones con `RequestId`. ✅ 2026-12-06
- [x] T1.3.4 Páginas de error 404 y 500 amigables. ✅ 2026-12-06
- [x] T1.3.5 Visor básico de errores en `/dev`. ✅ 2026-12-06
- [x] T1.3.6 Pruebas y *checks*. ✅ 2026-12-06

### B1.4 — Sistema de diseño y layout ☑️ A-013
- [x] T1.4.1 `tokens.css`: color, tipografía, espaciado, radios, sombras y movimiento, en claro y oscuro. ✅ 2026-12-09
- [x] T1.4.2 Inter autoalojada y escala tipográfica fluida. ✅ 2026-12-09
- [x] T1.4.3 Selector de tema Automático / Claro / Oscuro sin parpadeo. ✅ 2026-12-09
- [x] T1.4.4 Personalización de Bootstrap mediante variables `--bs-*`. ✅ 2026-12-09
- [x] T1.4.5 Componentes base: botones, chips, control segmentado, tarjetas, campos, toasts, *skeletons*, insignias de estado, hoja (*sheet*) y modal. ✅ 2026-12-09
- [x] T1.4.6 `_Layout` público responsivo: `nav`, `aside` y pie. ✅ 2026-12-09
- [x] T1.4.7 Microinteracciones y soporte de `prefers-reduced-motion`. ✅ 2026-12-09
- [x] T1.4.8 Página `/dev/diseno` con todos los componentes en ambos modos. ✅ 2026-12-09
- [x] T1.4.9 Lista de verificación responsiva aprobada por el usuario. ✅ 2026-12-09

### B1.5 — Autenticación, roles y permisos ⚠️ A-007
- [x] T1.5.1 Tablas y SPs del esquema `auth`. ✅ 2026-12-15
- [x] T1.5.2 Hash con `PasswordHasher<T>` y bloqueo por intentos fallidos. ✅ 2026-12-15
- [x] T1.5.3 Inicio y cierre de sesión con cookies. ✅ 2026-12-15
- [x] T1.5.4 Permisos como *claims*, política dinámica y atributo `[HasPermission]`. ✅ 2026-12-15
- [x] T1.5.5 Roles iniciales, permisos base y usuario inicial con cambio de contraseña obligatorio. ✅ 2026-12-15
- [x] T1.5.6 Proteger `/dev` con `Dev.Access`. ☑️ A-004 ✅ 2026-12-15
- [x] T1.5.7 Eventos de seguridad en `logs.EventLogs`. ✅ 2026-12-15
- [x] T1.5.8 Pruebas y *checks*. ✅ 2026-12-15

### B1.6 — Área de administración (base)
- [x] T1.6.1 Área `Admin` con layout propio y barra lateral colapsable. ✅ 2026-12-15
- [x] T1.6.2 Panel provisional y navegación según permisos. ✅ 2026-12-15
- [x] T1.6.3 *Checks*. ✅ 2026-12-15

### B1.7 — Publicación de prueba en MonsterASP (opcional, decide el usuario) — ⏭️ omitido 2026-12-15 ⚠️ A-001 ⚠️ A-002 ⚠️ A-003 ⚠️ A-010 ⚠️ A-017
- [ ] T1.7.1 Guiar al usuario para crear el sitio y la BD en MonsterASP.
- [ ] T1.7.2 Ejecutar los scripts 01–03 en la BD del hosting.
- [ ] T1.7.3 Configurar producción: cadena, secretos y `/dev` temporal.
- [ ] T1.7.4 Publicar y verificar: inicio, login, `/dev` y transporte de SignalR con un hub de prueba.
- [ ] T1.7.5 Registrar resultados y actualizar avisos.

---

## F2 — Catálogo

### B2.1 — Modelo del catálogo ☑️ A-019
- [x] T2.1.1 Proponer el modelo (categorías, elementos, atributos por categoría, tipos de acción, acciones por categoría, tipo de entrega) y obtener aprobación. ✅ 2026-12-15
- [x] T2.1.2 Tablas, índices y SPs: CRUD, paginado por nombre, búsqueda y filtros por acción. ✅ 2026-12-15
- [x] T2.1.3 Almacenamiento de imágenes (carpeta, validación de tipo y tamaño). ✅ 2026-12-15
- [x] T2.1.4 Datos iniciales (9 tipos de acción) y datos demo (4 categorías, ≥ 40 elementos cada una). ⚠️ A-011 ✅ 2026-12-15
- [x] T2.1.5 Repositorios y servicios del catálogo. ✅ 2026-12-15
- [x] T2.1.6 Pruebas y *checks*. ✅ 2026-12-15

### B2.2 — Inicio
- [x] T2.2.1 Sección principal con descripción breve y botón a Servicios. ✅ 2026-12-15
- [x] T2.2.2 Ejemplos de servicios (destacados por categoría). ✅ 2026-12-15
- [x] T2.2.3 `aside` con contenido configurable (semilla por ahora). ✅ 2026-12-15
- [x] T2.2.4 Animaciones de entrada sutiles. ✅ 2026-12-15
- [x] T2.2.5 Registro de visitas en analítica. ✅ 2026-12-15
- [x] T2.2.6 *Checks* y lista responsiva. ✅ 2026-12-15

### B2.3 — Servicios (categorías)
- [x] T2.3.1 Grid de categorías activas con tarjetas. ✅ 2026-12-15
- [x] T2.3.2 Navegación a cada categoría con URL amigable (`/servicios/{slug}`). ✅ 2026-12-15
- [x] T2.3.3 *Checks*. ✅ 2026-12-15

### B2.4 — Página de categoría
- [x] T2.4.1 Buscador fijo con espera de 300 ms entre teclas. ✅ 2026-12-15
- [x] T2.4.2 Barra de botones de acción: diseño por tipo, etiqueta por categoría, solo los activos. ✅ 2026-12-15
- [x] T2.4.3 Comportamiento de cada tipo de acción. ✅ 2026-12-15
- [x] T2.4.4 Grid con tamaño por categoría, adaptado a la resolución, y vista compacta del usuario. ✅ 2026-12-15
- [x] T2.4.5 Carga dinámica (IntersectionObserver + *skeletons*), orden ascendente por nombre. ✅ 2026-12-15
- [x] T2.4.6 Estados vacíos y "sin resultados". ✅ 2026-12-15
- [x] T2.4.7 Restaurar la posición y los elementos cargados al volver. ✅ 2026-12-15
- [x] T2.4.8 Analítica: búsquedas, búsquedas sin resultados y clics en botones. ✅ 2026-12-15
- [x] T2.4.9 Pruebas, *checks* y lista responsiva. ✅ 2026-12-15

### B2.5 — Panel de detalle (80 %)
- [x] T2.5.1 Hoja al 80 % con URL propia (`pushState`); Atrás la cierra. ✅ 2026-12-15
- [x] T2.5.2 Accesibilidad: foco dentro de la hoja, Esc para cerrar, foco de regreso. ✅ 2026-12-15
- [x] T2.5.3 Contenido: imagen, descripción, atributos, precio o promoción y tipo de entrega. ✅ 2026-12-15
- [x] T2.5.4 Botones útiles: agregar al carrito, compartir, más del mismo creador. ✅ 2026-12-15
- [x] T2.5.5 Entrada directa por URL (categoría con la hoja abierta). ✅ 2026-12-15
- [x] T2.5.6 Analítica de vistas de elementos. ✅ 2026-12-15
- [x] T2.5.7 *Checks* y lista responsiva. ✅ 2026-12-15

### B2.6 — Promociones y "Arma tu paquete" ⚠️ A-018
- [x] T2.6.1 Definir las reglas con el usuario. ✅ 2026-12-16
- [x] T2.6.2 Modelo y SPs. ✅ 2026-12-16
- [x] T2.6.3 Vistas en la página de categoría y en el detalle. ✅ 2026-12-16
- [x] T2.6.4 Pruebas y *checks*. ✅ 2026-12-16

### B2.7 — Administración del catálogo
- [x] T2.7.1 Categorías: CRUD, slug, orden, activa y tamaño del grid. ✅ 2026-12-16
- [x] T2.7.2 Atributos por categoría. ✅ 2026-12-16
- [x] T2.7.3 Elementos: CRUD con imagen, atributos, precio, promoción, tipo de entrega y estado. ✅ 2026-12-16
- [x] T2.7.4 Botones por categoría: activar/desactivar, etiqueta, ícono, orden y configuración. ✅ 2026-12-16
- [x] T2.7.5 Gestión de promociones y paquetes. ✅ 2026-12-16
- [x] T2.7.6 Permisos `Catalog.*` y registro en `logs.EventLogs`. ✅ 2026-12-16
- [x] T2.7.7 Pruebas y *checks*. ✅ 2026-12-16

---

## F3 — Carrito y pedidos

### B3.1 — Modelo de ventas
- [x] T3.1.1 Proponer el modelo y la máquina de estados; obtener aprobación. ✅ 2026-12-16
- [x] T3.1.2 Tablas y SPs con transiciones de estado validadas en la BD. ✅ 2026-12-16
- [x] T3.1.3 Código de pedido legible y token de acceso (se guarda solo su hash). ✅ 2026-12-16
- [x] T3.1.4 Preparar la pasarela: interfaz `IPaymentGateway` y tabla `sales.Payments`, sin implementación. ⚠️ A-014 ✅ 2026-12-16
- [x] T3.1.5 Pruebas de la máquina de estados y *checks*. ✅ 2026-12-16

### B3.2 — Carrito
- [x] T3.2.1 Carrito de invitado (cookie anónima) y de usuario. ✅ 2026-12-16
- [x] T3.2.2 Agregar, quitar, resumen y total en MXN. ✅ 2026-12-16
- [x] T3.2.3 Indicador animado en la barra de navegación. ✅ 2026-12-16
- [x] T3.2.4 Pruebas y *checks*. ✅ 2026-12-16

### B3.3 — Agendar pedido y ticket
- [x] T3.3.1 Formulario: nombre, teléfono (+52), correo opcional y notas, con validación. ✅ 2026-12-16
- [x] T3.3.2 Creación del pedido, registro del evento y aviso al panel (se conecta en B3.5). ✅ 2026-12-16
- [x] T3.3.3 Página del ticket: código, detalle, total, datos de transferencia, estado y versión imprimible. ✅ 2026-12-16
- [x] T3.3.4 Acceso de invitado por enlace con token. ✅ 2026-12-16
- [x] T3.3.5 "Pasarela de pago — Próximamente" y botones de bots "Próximamente". ✅ 2026-12-16
- [x] T3.3.6 Pruebas, *checks* y lista responsiva. ✅ 2026-12-16

### B3.4 — Gestión de pedidos (admin)
- [x] T3.4.1 Listado con filtros por estado, fecha y canal. ✅ 2026-12-16
- [x] T3.4.2 Detalle con línea de tiempo del pedido. ✅ 2026-12-16
- [x] T3.4.3 Registrar un comprobante manualmente (imagen) mientras no hay bots. ✅ 2026-12-16
- [x] T3.4.4 Confirmar o rechazar el pago; cancelar. ✅ 2026-12-16
- [x] T3.4.5 Registrar la entrega por línea (archivo, clave o enlace); marcar Enviada y Terminada. ✅ 2026-12-16
- [x] T3.4.6 Permisos `Orders.*` y registro en `logs.EventLogs`. ✅ 2026-12-16
- [x] T3.4.7 Pruebas y *checks*. ✅ 2026-12-16

### B3.5 — Notificaciones en tiempo real ⚠️ A-003
- [x] T3.5.1 Hub de SignalR del admin: pedido nuevo y comprobante recibido. ✅ 2026-12-16
- [x] T3.5.2 Toast y contador en el panel; reconexión automática. ✅ 2026-12-16
- [x] T3.5.3 Botón en `/dev` que dispara un aviso de prueba. ✅ 2026-12-16
- [x] T3.5.4 Mostrar en `/dev` el transporte usado (WebSockets / SSE / long polling). ✅ 2026-12-16

### B3.6 — Entrega al cliente
- [x] T3.6.1 Entregables visibles en el ticket cuando el pedido está Enviado o Terminado. ✅ 2026-12-16
- [x] T3.6.2 Descarga protegida de archivos; claves y enlaces con botón para copiar. ✅ 2026-12-16
- [x] T3.6.3 Pruebas y *checks*. ✅ 2026-12-16

---

## F4 — Cuenta de usuario

### B4.1 — Registro e inicio de sesión de clientes ⚠️ A-009
- [ ] T4.1.1 Registro: nombre, teléfono, correo opcional y contraseña, con validación.
- [ ] T4.1.2 Inicio de sesión público con el estilo del sitio.
- [ ] T4.1.3 Página de aviso de privacidad con texto configurable.
- [ ] T4.1.4 Fusión del carrito de invitado al iniciar sesión.
- [ ] T4.1.5 Pruebas y *checks*.

### B4.2 — Perfil
- [ ] T4.2.1 Ver y editar datos personales.
- [ ] T4.2.2 Cambiar contraseña (cierra las demás sesiones).
- [ ] T4.2.3 *Checks*.

### B4.3 — Historial de compras
- [ ] T4.3.1 Lista de pedidos con estado.
- [ ] T4.3.2 Detalle con entregables.
- [ ] T4.3.3 *Checks*.

### B4.4 — Vincular pedidos de invitado ⚠️ A-008
- [ ] T4.4.1 Vincular por código de pedido + token.
- [ ] T4.4.2 Proponer al usuario la vinculación por teléfono verificado (se completa en F6).
- [ ] T4.4.3 *Checks*.

### B4.5 — Recuperación de contraseña ⚠️ A-001
- [ ] T4.5.1 Reset por el administrador (contraseña temporal + cambio obligatorio).
- [ ] T4.5.2 Dejar listo el flujo por bot (se activa en B6.2 / B6.3).
- [ ] T4.5.3 *Checks*.

### B4.6 — Secciones preparadas
- [ ] T4.6.1 "Métodos de pago — Próximamente".
- [ ] T4.6.2 "Vincular Telegram / WhatsApp — Próximamente" (se activa en B6.4).

---

## F5 — Administración y estadísticas

### B5.1 — Panel principal
- [ ] T5.1.1 Indicadores del día y de la semana.
- [ ] T5.1.2 Pedidos pendientes por estado con acceso directo.
- [ ] T5.1.3 *Checks*.

### B5.2 — Usuarios, roles y permisos
- [ ] T5.2.1 Usuarios: listar, buscar, activar/desactivar, asignar roles y reset de contraseña.
- [ ] T5.2.2 Roles: crear y editar.
- [ ] T5.2.3 Matriz de permisos editable con efecto inmediato.
- [ ] T5.2.4 Registro en `logs.EventLogs`, pruebas y *checks*.

### B5.3 — Herramientas del sitio ⚠️ A-009 ⚠️ A-018
- [ ] T5.3.1 Configuración general: nombre, textos de Inicio, `aside`, datos de transferencia, aviso de privacidad y modo mantenimiento.
- [ ] T5.3.2 Visor de logs con filtros.
- [ ] T5.3.3 Depuración manual de logs por antigüedad. ⚠️ A-001
- [ ] T5.3.4 Limpiar cachés (catálogo, permisos, configuración).
- [ ] T5.3.5 Pruebas y *checks*.

### B5.4 — Estadísticas
- [ ] T5.4.1 SPs de agregación por periodo.
- [ ] T5.4.2 Gráficas con Chart.js en modo claro y oscuro.
- [ ] T5.4.3 Filtros por fecha y exportación a CSV.
- [ ] T5.4.4 *Checks*.

---

## F6 — Bots ⚠️ A-001 ⚠️ A-002 ⚠️ A-007

### B6.1 — Núcleo de bots
- [ ] T6.1.1 Tablas `bot.*`: vinculaciones, códigos y mensajes.
- [ ] T6.1.2 Códigos de vinculación de un solo uso con expiración.
- [ ] T6.1.3 Abstracción de canal (`IMessagingChannel`) y comandos comunes.
- [ ] T6.1.4 Seguridad de webhooks.
- [ ] T6.1.5 Pruebas y *checks*.

### B6.2 — Telegram ⚠️ A-006
- [ ] T6.2.1 El usuario crea el bot (BotFather) y guarda el token en secretos.
- [ ] T6.2.2 Long polling en local y webhook en producción.
- [ ] T6.2.3 `/start <código>`: vincular cuenta o pedido.
- [ ] T6.2.4 Menú: catálogo, mis pedidos y ayuda.
- [ ] T6.2.5 Ticket; comprobante (foto o documento) → estado + aviso SignalR; entrega.
- [ ] T6.2.6 Recuperación de contraseña por bot.
- [ ] T6.2.7 Pruebas y *checks*.

### B6.3 — WhatsApp ⚠️ A-005
- [ ] T6.3.1 Confirmar con el usuario requisitos y costos; configuración en Meta.
- [ ] T6.3.2 Webhook: verificación y validación de firma.
- [ ] T6.3.3 Vinculación con enlace `wa.me` y texto prellenado.
- [ ] T6.3.4 Mismos flujos que Telegram.
- [ ] T6.3.5 Plantillas de utilidad para avisos fuera de las 24 h (solo si el usuario lo aprueba).
- [ ] T6.3.6 Pruebas y *checks*.

### B6.4 — Integración en el sitio ⚠️ A-008
- [ ] T6.4.1 Activar los botones de vinculación en el ticket y el perfil.
- [ ] T6.4.2 Estado de la vinculación y opción para desvincular.
- [ ] T6.4.3 *Checks*.

---

## F7 — Publicación ⚠️ A-001 ⚠️ A-007 ⚠️ A-011

### B7.1 — Preparación de producción ⚠️ A-010 ☑️ A-012 ⚠️ A-017 ⚠️ A-020
- [ ] T7.1.1 `appsettings.Production.json` sin secretos; secretos configurados en el hosting.
- [ ] T7.1.2 Ruta de almacenamiento de archivos en el hosting.
- [ ] T7.1.3 Scripts al día en la BD del hosting; `SchemaVersions` verificada.
- [ ] T7.1.4 `/dev` desactivado por defecto en producción.

### B7.2 — Publicación y verificación ⚠️ A-002 ⚠️ A-003 ⚠️ A-006
- [ ] T7.2.1 Publicar.
- [ ] T7.2.2 HTTPS activo.
- [ ] T7.2.3 Pruebas de humo de cada fase.
- [ ] T7.2.4 SignalR y webhooks verificados.
- [ ] T7.2.5 Avisos actualizados y etiqueta `v1.0`.

---

## F8 — Pasarela de pago (futuro: no implementar) ⚠️ A-014

### B8.1 — Por planificar
- Se define cuando el usuario elija la plataforma de pagos. La estructura base queda lista en T3.1.4.
