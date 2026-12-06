# Contexto general — AppVentas

> **Archivo inmutable.** Creado el {FECHA_INICIO}. No se modifica. Si el alcance cambia, la decisión se registra en `04_avisos.md` y `02_cambios.md`, y lo afectado se ajusta en `05_instrucciones.md` con aprobación del usuario.

---

## 1. Qué es AppVentas

Sitio web general que ofrece **servicios digitales organizados por categorías** (por ejemplo: Películas, Música, Programas, Aplicaciones). Lo que el cliente recibe al completarse un pedido son **archivos, claves o enlaces**.

### Objetivo para el usuario final
Un catálogo **visualmente agradable** para explorar e investigar los servicios. Puede interactuar a través del sitio o, como alternativa, de un bot de **Telegram** o **WhatsApp**.

### Objetivo para el desarrollador / administrador
Una plataforma, dentro del mismo sitio, para:
- gestionar los tipos de servicio (categorías) y el contenido individual de cada uno;
- configurar qué botones de acción tiene cada categoría y el tamaño de su grid;
- administrar pedidos, usuarios, roles y permisos;
- usar herramientas administrativas del sitio;
- consultar un **panel de estadísticas**.

---

## 2. Stack y entorno

| Área | Decisión |
|---|---|
| Framework | ASP.NET Core MVC, **.NET 10 (LTS)** |
| Base de datos | **SQL Server 2025** (Express en local; la del hosting en producción) |
| Acceso a datos | **Dapper** + procedimientos almacenados (toda interacción frontend ↔ backend) |
| Interfaz | **Bootstrap 5.3** personalizado con variables CSS; Bootstrap Icons; fuente **Inter** autoalojada |
| Tiempo real | **SignalR** (avisos al panel de administración) |
| Gráficas | **Chart.js 4** |
| Pruebas | **xUnit** + páginas de desarrollador `/dev` + listas de verificación manual |
| Control de versiones | **Git**, un commit por bloque y una etiqueta por fase |
| Desarrollo | Claude Code desde la app de Claude en **Windows** |
| Publicación | **MonsterASP.NET, plan gratuito**; también se prueba en local |
| Idioma | Interfaz, memoria y comunicación en español; tablas, SPs y código técnico en inglés |
| Moneda y región | **MXN**, cultura `es-MX`, zona horaria `America/Mexico_City` |

### Restricciones del plan gratuito de MonsterASP.NET
- 1 sitio, 5 GB de almacenamiento, 256 MB de RAM.
- 1 base de datos de 1 GB (SQL Server 2025).
- Subdominio `*.runasp.net` / `*.tryasp.net` (sin dominio propio).
- HTTPS (Let's Encrypt) a petición por ticket de soporte.
- **Sin envío de correo** y **sin tareas programadas**.
- WebSockets no especificado.

**Consecuencias de diseño:** los bots viven dentro de la misma aplicación; los archivos se guardan en disco y no en la BD; la recuperación de contraseña no usa correo; las estadísticas se calculan bajo demanda.

---

## 3. Usuarios y roles

| Rol | Qué hace |
|---|---|
| **Visitante / invitado** | Explora el catálogo y puede hacer pedidos por transferencia **sin cuenta**. Pierde las funciones de cuenta. El bot solo le envía mensajes si vincula su pedido. |
| **Cliente** | Todo lo anterior + perfil, datos personales, historial de compras, vinculación de bots y (en el futuro) métodos de pago. |
| **Administrador** | Gestiona catálogo, pedidos, usuarios, configuración y estadísticas, según sus permisos. |
| **Desarrollador** | Todo lo del administrador + acceso al hub `/dev`. |

Los **permisos** son granulares y editables desde el panel (por ejemplo `Catalog.Edit`, `Orders.Confirm`, `Users.Manage`, `Dev.Access`). Los roles son conjuntos de permisos.

---

## 4. Mapa del sitio

| Página | Contenido |
|---|---|
| **Inicio** | Descripción breve del sitio, ejemplos de servicios, botón a Servicios, `nav` y `aside`. |
| **Servicios** | Las categorías disponibles. |
| **Servicios › Categoría** | Buscador que se desplaza con el sitio. Debajo, botones de acción con diseños distintos: cada botón se puede usar en cualquier categoría, se adapta al contexto y se activa o desactiva por categoría desde el admin. Debajo, el grid de elementos: tamaño configurable por el admin, adaptado a la resolución, con opción de vista con más elementos; orden ascendente por nombre; carga dinámica por partes. |
| **Detalle (panel al 80 %)** | Información del elemento (desde la BD propia; una fuente externa se evaluará después) y botones útiles. Al cerrarlo o regresar, el usuario aparece donde estaba. |
| **Carrito** | Servicios seleccionados → *Agendar pedido* o *Pasarela de pago* (futuro). |
| **Ticket / pedido** | Código, detalle, total, datos para transferir, estado y, al completarse, los entregables. |
| **Usuario** | Registro e inicio de sesión. Con sesión: perfil, datos personales, métodos de pago (con la pasarela), vincular Telegram/WhatsApp, historial de compras. |
| **Administración** | Panel principal, catálogo, pedidos, usuarios/roles/permisos, herramientas del sitio, estadísticas. |
| **Desarrollador (`/dev`)** | Una página por bloque con el estado de cada función y pruebas rápidas. |

---

## 5. Flujos clave

### 5.1 Agendar pedido (transferencia)
1. El usuario revisa su carrito y elige **Agendar pedido**.
2. Captura sus datos y se genera el **ticket**. Se muestra en el sitio y, si vinculó un bot, también llega por Telegram o WhatsApp.
3. El usuario envía su **comprobante de transferencia** (por el bot; mientras no hay bots, el admin lo registra manualmente).
4. Llega una **notificación en tiempo real** al panel → el administrador **confirma** el pago.
5. La orden aparece con estado **Por realizar** → el administrador la completa y **envía** los entregables al usuario.
6. El administrador la marca como **Terminada**.

**Estados:** `Pendiente de pago → Comprobante recibido → Por realizar → Enviada → Terminada`, con `Rechazada` (comprobante inválido, regresa a Pendiente de pago o se cancela) y `Cancelada`.

### 5.2 Pasarela de pago (futuro)
Se implementará cuando se decida la plataforma. El usuario pagará en la plataforma, recibirá su ticket de compra y la orden aparecerá en el panel para completarse; tras la entrega, el admin la da por terminada. Por ahora **solo se deja preparada** la estructura.

### 5.3 Vinculación de bots
- Los bots **solo envían mensajes a quien vinculó** su Telegram o WhatsApp.
- **Cliente:** vincula desde su perfil.
- **Invitado:** vincula **su pedido** desde la página del ticket.
- **Telegram:** enlace `https://t.me/<bot>?start=<código>` (código de un solo uso, máximo 64 caracteres `A-Z a-z 0-9 _ -`).
- **WhatsApp:** enlace `wa.me` con el texto `VINCULAR <código>` prellenado; el usuario siempre escribe primero.

### 5.4 Entrega
Cada línea del pedido se entrega como **archivo** (descarga protegida), **clave** o **enlace**. El cliente la ve en su ticket o historial y, si vinculó un bot, también la recibe por ahí.

---

## 6. Pilares del proyecto (principios del usuario)

### 6.1 UI
- **Responsiva e interactiva.** Los elementos se mantienen proporcionales en cualquier tamaño, orientación y dispositivo.
- **Esquema de color sencillo.** Fondo principal en variaciones de blanco. Todo acento es una variación de esos blancos o un color frío.
- **Colores cálidos exclusivamente para elementos interactivos**, y usados con moderación. **Colores llamativos solo en elementos interactivos.** El acento cálido elegido es el **coral**.
- **Modo oscuro** disponible, con las mismas reglas.
- **Tipografía** fácil de leer para cualquiera, con tamaño adecuado a cada dispositivo y resolución.
- **Referencia estética:** sitios de 2018 a 2022.

### 6.2 UX
- **Simple donde se pueda**; no complicar lo que no lo necesita.
- **Muy interactiva y animada** para que el usuario se guíe solo.
- **Animaciones y colores llamativos solo en objetos interactivos e importantes**; en lo demás, mesura.
- **Funcionalidad ante todo**, sin una experiencia obstructiva o molesta. Si algo estorba, usar recursos que simplifiquen la interfaz y den una experiencia premium.
- **Filosofía de diseño parecida a la de Apple.**

### 6.3 Backend
- **SQL Server** como motor.
- Carpeta `scripts bd` con los scripts de creación, procedimientos y otros, **cada uno en su versión más reciente**, más un historial incremental con fecha.
- **Procedimientos almacenados** para las interacciones frontend ↔ backend.
- Scripts **comentados de forma ligera**.
- Tablas y SPs de **logs**: uno para errores, otro para detalles importantes del sitio (y uno de analítica para las estadísticas).
- La información la consumirán también **dos bots** (Telegram y WhatsApp).

---

## 7. Contexto de cada fase

### F0 — Preparación del proyecto
Memoria del proyecto (carpeta y 5 archivos + `CLAUDE.md`), verificación de herramientas y plantilla base MVC. Al terminar existe una solución que compila, con estructura de carpetas, Git y configuración local.

### F1 — Fundamentos
Todo lo que las demás fases necesitan:
- base de datos y acceso con Dapper;
- hub `/dev`;
- logs y manejo de errores;
- sistema de diseño (tokens, modo claro/oscuro, componentes, layout);
- autenticación con roles y permisos;
- el armazón del área de administración.

Opcionalmente, una publicación de prueba en MonsterASP para detectar pronto los problemas del hosting.

### F2 — Catálogo
El sitio público: Inicio, Servicios, página de categoría (buscador, botones de acción, grid dinámico) y panel de detalle, más promociones, "Arma tu paquete" y la administración completa del catálogo. Al terminar, un visitante puede explorar todo el catálogo y el admin puede gestionarlo.

### F3 — Carrito y pedidos
Carrito, agendar pedido, ticket, gestión de pedidos en el admin con su máquina de estados, notificaciones en tiempo real y entrega al cliente. La pasarela queda preparada, no implementada. Al terminar, el flujo de la sección 5.1 funciona de punta a punta (con comprobante registrado manualmente).

### F4 — Cuenta de usuario
Registro e inicio de sesión de clientes, perfil, historial de compras, vinculación de pedidos de invitado, recuperación de contraseña (reset por admin; por bot en F6) y secciones preparadas (métodos de pago y bots).

### F5 — Administración y estadísticas
Panel principal, gestión de usuarios/roles/permisos, herramientas del sitio (configuración, logs, cachés) y panel de estadísticas.

### F6 — Bots
Núcleo común de bots, Telegram, WhatsApp e integración en el sitio: vinculación, consulta del catálogo, tickets, comprobantes, entregas y recuperación de contraseña. Usan la misma base de datos y los mismos servicios que el sitio.

### F7 — Publicación
Preparación de producción y publicación final en MonsterASP con verificación completa.

### F8 — Pasarela de pago (futuro)
No se implementa en este alcance. Se planificará cuando el usuario elija la plataforma de pagos.

---

## 8. Glosario

| Término | Significado |
|---|---|
| **Categoría** | Tipo de servicio (Películas, Música, Programas, Aplicaciones…). |
| **Elemento** | Cada servicio individual dentro de una categoría. |
| **Atributo** | Dato propio de una categoría (Director en Películas, Artista en Música…). |
| **Acción / botón de categoría** | Botón reutilizable que se adapta a cada categoría y se activa o desactiva desde el admin. |
| **Ticket** | Comprobante del pedido generado por el sitio (código + detalle + instrucciones de pago). |
| **Comprobante** | Imagen o documento de la transferencia enviada por el cliente. |
| **Entregable** | Lo que recibe el cliente: archivo, clave o enlace. |
| **Vinculación** | Asociar un chat de Telegram/WhatsApp a una cuenta o a un pedido. |
| **Check** | Prueba rápida registrada en el hub `/dev` para una función de un bloque. |
