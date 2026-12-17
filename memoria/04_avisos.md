# Avisos — AppVentas

> Notas sobre cambios que requieren **revisión futura** o que **solo se pueden probar o implementar más adelante**.
> Se actualiza **solo cuando es necesario**. Cada vez que se crea o actualiza un aviso:
> 1. se agrega una entrada en `02_cambios.md` (tipo `Aviso`);
> 2. se marca la tarea afectada en `03_pasos.md` con `⚠️ A-###` (abierto) o `☑️ A-###` (resuelto).
>
> Revisa los avisos abiertos **al iniciar cada bloque**.

---

## Formato

```
### A-### · Título corto
- **Estado:** Abierto | En revisión | Resuelto (AAAA-MM-DD)
- **Origen:** fase/bloque donde surgió (o "Investigación previa")
- **Afecta a:** tareas o bloques
- **Detalle:** qué pasa y por qué importa
- **Revisar en:** bloque, fase o condición
- **Acción requerida:** qué hacer y quién (Claude Code / usuario)
```

---

## Avisos abiertos

### A-001 · Límites del plan gratuito de MonsterASP.NET
- **Estado:** Abierto
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** B1.7, B4.5, B5.3, F6, F7
- **Detalle:** 1 sitio, 256 MB de RAM, 1 BD de 1 GB, sin envío de correo, sin tareas programadas, HTTPS por ticket, solo centro de datos en Europa. Por eso: los bots van dentro de la misma app, los archivos en disco, la recuperación de contraseña es sin correo y no hay procesos programados (la depuración de logs es manual y las estadísticas se calculan bajo demanda).
- **Revisar en:** B1.7 y F7; antes si el usuario cambia a Premium.
- **Acción requerida:** Claude Code respeta estas restricciones. Si el usuario cambia de plan, proponer los ajustes.
- **Nota (2026-12-16, B3.6):** sin tareas programadas, la limpieza de archivos entregados vencidos (regla 3C) corre dentro de la app: al arrancar y cada 6 h mientras está encendida (`DeliveryFileCleanupService`). Si el hosting duerme la app, la limpieza ocurre en el siguiente arranque; un archivo puede durar algo más que su plazo, nunca menos.

### A-002 · HTTPS en el hosting se pide por ticket
- **Estado:** Abierto
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** B1.7, F6, B7.2
- **Detalle:** Telegram y WhatsApp exigen HTTPS para los webhooks. En el plan gratuito, el certificado Let's Encrypt se solicita por ticket.
- **Revisar en:** B1.7 (si se hace) o antes de F6.
- **Acción requerida:** el **usuario** abre el ticket; Claude Code le recuerda cuándo hacerlo.

### A-003 · WebSockets no confirmados en el hosting
- **Estado:** Abierto
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** B1.7, B3.5, B7.2
- **Detalle:** si el servidor no admite WebSockets, SignalR cambia automáticamente a Server-Sent Events o long polling. Debe funcionar igual, pero hay que confirmarlo en producción.
- **Revisar en:** B1.7 y B7.2.
- **Acción requerida:** Claude Code muestra en `/dev` el transporte usado; el usuario lo verifica en producción.
- **Avance (2026-12-16, B3.5):** `/dev/bloque/B3.5` ya muestra el transporte negociado y tiene el botón «Enviar aviso de prueba». En local se negocia **WebSockets**; si el hosting no los admite, el cliente pasa solo a ServerSentEvents o LongPolling (probado con LongPolling en las pruebas automáticas). Falta verlo en MonsterASP: abrir esa página en producción y anotar aquí el transporte.
- **Nota (2026-12-16, cierre de F3):** el usuario envió el aviso de prueba desde `/dev/bloque/B3.5` y llegó (dos avisos recibidos). Falta anotar aquí qué transporte se negoció en producción (la línea «Transporte» de esa página) para cerrarlo.

### A-005 · Costos y requisitos de WhatsApp
- **Estado:** Abierto
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** F6 (B6.3)
- **Detalle:** desde el 1 de octubre de 2026, cada número tiene 1,000 mensajes de servicio gratis al mes (después se cobran a tarifa de utilidad) y toda plantilla de utilidad se cobra. Requiere cuenta de Meta Business, número dedicado y plantillas aprobadas. El diseño hace que el usuario siempre escriba primero; los avisos posteriores a 24 horas sí tienen costo.
- **Revisar en:** inicio de F6.
- **Acción requerida:** el **usuario** decide si acepta los costos y prepara la cuenta de Meta; Claude Code verifica las tarifas vigentes antes de implementar.

### A-006 · Telegram: webhook o long polling, nunca ambos
- **Estado:** Abierto
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** B6.2, B7.2
- **Detalle:** en local se usa long polling (no necesita URL pública); en producción, webhook HTTPS (puertos 443, 80, 88 u 8443, IPv4) con *secret token*. Mientras haya un webhook registrado, el polling no recibe actualizaciones.
- **Revisar en:** B6.2 y B7.2.
- **Acción requerida:** Claude Code configura el modo por entorno y documenta cómo cambiar entre ambos.

### A-007 · Secretos fuera del repositorio
- **Estado:** Abierto
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** T0.3.6, B1.5, F6, F7
- **Detalle:** cadenas de conexión de producción, tokens de bots y contraseñas iniciales van en `user-secrets` (local) y en la configuración del hosting (producción). Los `user-secrets` **no se suben** al publicar, así que hay que configurarlos en el host.
- **Revisar en:** cada publicación.
- **Acción requerida:** Claude Code da los comandos; el **usuario** escribe los valores.
- **Nota (2026-12-06):** Claude Code corre virtualizado (app empaquetada): lo que escribe en `%APPDATA%` va a `%LOCALAPPDATA%\Packages\Claude_*\LocalCache\Roaming\…`, **no** al almacén real de `user-secrets` del usuario. Por eso **solo el usuario** ejecuta `dotnet user-secrets set` en su terminal; Claude Code no puede ver ni verificar esos valores (sus pruebas usan su copia virtualizada).

### A-008 · Vincular pedidos de invitado a una cuenta
- **Estado:** Abierto
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** B4.4, B6.4
- **Detalle:** vincular pedidos solo porque el teléfono coincide permitiría ver pedidos ajenos. La vinculación segura es por código de pedido + token del ticket, o por teléfono **verificado** (por ejemplo, mediante WhatsApp en F6).
- **Revisar en:** B4.4.
- **Acción requerida:** Claude Code propone las opciones al usuario antes de implementar.

### A-009 · Aviso de privacidad
- **Estado:** Abierto
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** B4.1, B5.3
- **Detalle:** el sitio recopila datos personales (nombre, teléfono, correo). En México normalmente se requiere un aviso de privacidad. Claude Code **no redacta textos legales**: deja la página y el texto configurable.
- **Revisar en:** B4.1.
- **Acción requerida:** el **usuario** proporciona el texto.
- **Nota (2026-12-16, B3.3):** ya existe `/privacidad` con el texto configurable `Legal.PrivacyNotice` (vacío = «Aviso de privacidad en preparación») y la nota breve bajo el formulario de agendar (decisión 7A). Sigue abierto hasta que el usuario capture el texto; se revisa en B4.1.
- **Nota (2026-12-16, cierre de F3):** por decisión del usuario, la captura de ajustes (`Legal.PrivacyNotice`, `Payment.*` y `Support.WhatsApp`) se hace dentro de B4.1.
- **Nota (2026-12-16, B4.1):** el usuario pidió a Claude Code **sugerir** un texto. Se dejó un borrador en `documentos/aviso_privacidad_borrador.txt`: sigue los elementos del aviso integral de la LFPDPPP, tiene datos entre corchetes que el usuario llena y **no es asesoría legal**. El usuario lo revisa (de preferencia con un profesional) y lo captura en `/admin/configuracion`, que admite subtítulos con «## ». El registro guarda cuándo aceptó cada cliente (`auth.Users.PrivacyAcceptedAt`). Sigue abierto hasta que el usuario capture el texto final; el check «Ajustes capturados» de `/dev/bloque/B4.1` avisa mientras esté vacío.

### A-010 · Scripts en la base de datos del hosting
- **Estado:** Abierto
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** B1.7, B7.1
- **Detalle:** en MonsterASP la BD se crea desde el panel, así que **no** se ejecuta `00_crear_bd.sql`. Se ejecutan `01`, `02` y `03` conectados a esa BD (SSMS o `sqlcmd`). `04_datos_demo.sql` **nunca** va a producción.
- **Revisar en:** cada publicación.
- **Acción requerida:** Claude Code prepara el orden de ejecución; el usuario lo ejecuta o autoriza.
- **Nota (2026-12-16, B3.6):** nueva herramienta `herramientas/aplicar-incrementales.ps1`: compara `dbo.SchemaVersions` de la BD indicada con `scripts_db/historial/` y aplica en orden solo los que faltan (se detiene si hay un hueco o un error; nunca ejecuta consolidados ni demo). Con `-Usuario` pide la contraseña en pantalla para el hosting. Verificada aplicando 001–015 a una BD vacía: queda igual (estructura, datos de sistema y código de los SP) que una BD creada con los consolidados.

### A-011 · Datos demo solo en local y pruebas
- **Estado:** Abierto
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** T2.1.4, F7
- **Detalle:** `04_datos_demo.sql` contiene datos ficticios para probar la carga dinámica y los flujos. No debe llegar a producción.
- **Revisar en:** F7.
- **Acción requerida:** Claude Code mantiene la separación entre datos iniciales y demo.

### A-014 · Plataforma de la pasarela de pago sin definir
- **Estado:** Abierto
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** T3.1.4, F8
- **Detalle:** la pasarela se implementará cuando el usuario elija plataforma. Por ahora solo se prepara la estructura (interfaz, tabla, opción "Próximamente").
- **Revisar en:** cuando el usuario lo indique.
- **Acción requerida:** el **usuario** elige la plataforma.
- **Nota (2026-12-16, B3.4):** desde B3.4 (decisión 4A), «Pendiente de pago → Por realizar» pide un comentario también al sistema. La pasarela (F8) debe mandar uno, por ejemplo la referencia del cobro.

### A-015 · La carpeta de scripts se llama `scripts_db`, no `scripts bd`
- **Estado:** Abierto
- **Origen:** F0 / B0.1 (decisión del usuario, 2026-12-05)
- **Afecta a:** T0.3.7 y todo bloque que toque la BD
- **Detalle:** `01_contexto_general.md` (inmutable) y `PROMPT_AppVentas.md` mencionan `scripts bd/`. El usuario aprobó usar `scripts_db/` para evitar el espacio en las rutas. Donde esos archivos digan `scripts bd`, léase `scripts_db`. `CLAUDE.md`, `03_pasos.md` y `05_instrucciones.md` ya usan el nombre nuevo.
- **Revisar en:** cada vez que se consulten el contexto general o el prompt.
- **Acción requerida:** Claude Code usa siempre `scripts_db/`.

### A-017 · La BD del hosting ya existe y tiene B1.1 aplicado
- **Estado:** Abierto
- **Origen:** F1 / B1.2 (2026-12-06)
- **Afecta a:** B1.3 en adelante (todo bloque con BD), B1.7, B7.1
- **Detalle:** el usuario creó la BD de MonsterASP (`db85479`, SQL Server 17.0.5065.9), aplicó el script de B1.1 (registrado en `SchemaVersions` el 2026-12-07 00:08 UTC) y guardó su cadena en sus `user-secrets` reales (no está en el repositorio). La app local se conectaba al hosting por eso; el usuario la reemplaza por la cadena local. Consecuencias: (1) desde B1.3 los checks escriben datos `__dev__` y no deben correr contra la BD del hosting; (2) cada incremental nuevo deja la BD del hosting atrasada hasta que se aplique (comparar `SchemaVersions`); (3) la versión del hosting (17.0.5065.9) es más reciente que la local (17.0.1000.7, RTM): mismo nivel de compatibilidad 170.
- **Revisar en:** inicio de B1.3, B1.7 y B7.1.
- **Acción requerida:** el **usuario** desarrolla con la BD local (terminal sin la variable) y decide cuándo sincronizar el hosting; Claude Code indica qué incrementales faltan en cada bloque con BD.
- **Nota (2026-12-06, B1.3):** al hosting le falta `2026-12-06_002_F1-B1.3_logs.sql` (tiene solo `001`). Desde B1.3, `DevWriteGuard` omite con advertencia los checks que escriben datos `__dev__` cuando el servidor no es local.
- **Nota (2026-12-16, B2.7):** el usuario consultó `SchemaVersions` del hosting: tiene `001`–`007` (002–005 aplicados el 2026-12-16 01:13; 006 y 007 a las 04:58). Le faltan `2026-12-16_008_F2-B2.7_admin_catalogo.sql` y `2026-12-16_009_F2-B2.7_admin_elementos_ofertas.sql`, en ese orden.
- **Nota (2026-12-16, B3.1):** se suma `2026-12-16_010_F3-B3.1_ventas.sql`. Faltan 008, 009 y 010, en ese orden.
- **Nota (2026-12-16, B3.2):** se suma `2026-12-16_011_F3-B3.2_carrito.sql`. Faltan 008, 009, 010 y 011, en ese orden.
- **Nota (2026-12-16, B3.3):** se suma `2026-12-16_012_F3-B3.3_agendar.sql`. Faltan 008, 009, 010, 011 y 012, en ese orden.
- **Nota (2026-12-16, B3.3, incidente):** el usuario corrió el consolidado `02` sobre la BD del hosting (que está en 007) y salieron errores `Invalid column name 'RowVer'`: los consolidados crean una BD desde cero, no actualizan una existente. Los procedimientos que sí compilaron quedaron en su versión nueva. **Arreglo:** aplicar en orden 008–012 (verificado en una copia 001–007: queda igual que una BD nueva). Desde B3.3 los consolidados `01`–`03` traen una **protección de versión**: en una BD con versiones anteriores avisan y no ejecutan nada.
- **Nota (2026-12-16, B3.6):** al hosting le faltan **008 a 015** (en ese orden). La forma recomendada de ponerlo al día: `herramientas/aplicar-incrementales.ps1 -Servidor <servidor> -Base db85479 -Usuario <usuario> -SoloRevisar` para ver qué falta, y sin `-SoloRevisar` para aplicarlo. Las BD locales `AppVentas` y `AppVentas_Test` están en 015 y se compararon: misma estructura y mismo código.
- **Nota (2026-12-16, cierre de F3):** el usuario revisó el hosting con `aplicar-incrementales.ps1 -SoloRevisar`: tiene las **15 versiones (001–015), al día**. El aviso sigue abierto como regla: cada incremental nuevo se aplica en el hosting con esa herramienta.
- **Nota (2026-12-16, B4.1):** se suma `2026-12-16_016_F4-B4.1_registro_clientes.sql`. Al hosting le falta **016**; se aplica con `aplicar-incrementales.ps1` (local y pruebas ya están en 016).

### A-018 · Editor de temas (paletas por temporada o promoción)
- **Estado:** Abierto
- **Origen:** F1/B1.4 (petición del usuario al revisar `/dev/diseno`, 2026-12-09)
- **Afecta a:** B2.6 (promociones), B5.3 (herramientas del sitio); posible bloque nuevo
- **Detalle:** el usuario quiere crear y editar **paletas y estilos** (temporadas, promociones) desde el sitio, sin tocar el CSS. B1.4 ya lo deja preparado: todos los colores, radios y tipografía son variables `--av-*` en `tokens.css`, así que un tema es un conjunto de valores que sobrescribe esas variables. Idea de implementación (por decidir): tabla de temas con sus tokens en JSON (claro y oscuro) + SPs; un CSS generado (`/tema.css`) que se carga después de `tokens.css`; tema activo por fechas (inicio/fin) o ligado a una promoción; vista previa en vivo reutilizando los componentes de `/dev/diseno`; validación de contraste AA con `DesignCatalog`/`Contrast` antes de guardar y regla del coral (cálidos solo en interactivos). A decidir con el usuario: dónde vive el editor (`/dev/diseno` o el admin con un permiso como `Settings.Manage`), qué se puede modificar (solo colores, o también radios, tipografía y textos) y si hay programación por fechas.
- **Revisar en:** junto a B5.3, como bloque propio que Claude Code propondrá (decisión B2.6 9A, 2026-12-16). B2.6 dejó preparada la columna `catalog.Promotions.ThemeKey` para ligar un tema a una promoción.
- **Acción requerida:** Claude Code presenta opciones y una propuesta de bloque/tareas; el usuario decide y aprueba el cambio en Pasos.

### A-020 · Respaldar las llaves de cifrado (`almacen/llaves`)
- **Estado:** Abierto
- **Origen:** F3/B3.1 (decisión 6A, 2026-12-16)
- **Afecta a:** B3.6, B7.1, B7.2
- **Detalle:** las claves entregadas se guardan cifradas con Data Protection; sus llaves viven en `{Storage:RootPath}/llaves` (fuera del repositorio). Si esa carpeta se pierde o no se copia al publicar, las claves ya entregadas no se pueden descifrar (habría que capturarlas otra vez) y se cierran las sesiones. En el hosting la carpeta debe persistir entre publicaciones y respaldarse.
- **Revisar en:** B7.1 (ruta de almacenamiento) y en cada publicación.
- **Acción requerida:** Claude Code verifica en B7.1 que la publicación no borre `almacen/`; el **usuario** respalda la carpeta del hosting.
- **Nota (2026-12-16, B3.6):** nueva herramienta `herramientas/respaldar-llaves.ps1`: guarda `almacen/llaves` en un `.zip` con fecha en `Documentos\AppVentas-respaldos` (se niega a guardarlo dentro del repositorio) y explica cómo restaurarlo. En B3.6, si las llaves faltan, el cliente ve «No se pudo mostrar esta clave. Escríbenos y te ayudamos» en vez de un error. Sigue abierto: el **usuario** respalda las llaves locales con la herramienta y las del hosting por FTP; B7.1 verifica que publicar no borre `almacen/`.
- **Nota (2026-12-16, cierre de F3):** el usuario confirmó que las llaves ya están respaldadas. Sigue abierto para B7.1 (que publicar no borre `almacen/`) y para repetir el respaldo si se generan llaves nuevas.

---

## Avisos resueltos

*(Los avisos resueltos se mueven aquí con su fecha de resolución.)*

### A-019 · Vulnerabilidad NU1903 en Microsoft.Bcl.Cryptography (vía Microsoft.Data.SqlClient)
- **Estado:** Resuelto (2026-12-16, F3/B3.4)
- **Origen:** F2/B2.1 (advertencia de `dotnet build`, 2026-12-15)
- **Afecta a:** todo el proyecto (dependencia transitiva de `Microsoft.Data.SqlClient` 8.0.0); F7
- **Detalle:** NuGet marca `Microsoft.Bcl.Cryptography` 10.0.15 con una vulnerabilidad alta (GHSA-jhxf-6qff-p2jg). No la trae SkiaSharp: llega por `Microsoft.Data.SqlClient`. Se corrige actualizando SqlClient o fijando una versión corregida de `Microsoft.Bcl.Cryptography`; cualquiera de las dos cambia paquetes y requiere aprobación (regla 7).
- **Revisar en:** al cerrar B2.1 o antes de F7.
- **Acción requerida:** Claude Code propone la versión corregida y prueba; el usuario aprueba el cambio de paquete.
- **Resolución:** el usuario aprobó fijar la versión corregida («fijar el aviso NU1903»). `AppVentas.Web.csproj` referencia directamente `Microsoft.Bcl.Cryptography` 10.0.16; `dotnet list package --vulnerable` ya no reporta nada y las 512 pruebas pasan. Quitar la referencia cuando `Microsoft.Data.SqlClient` traiga 10.0.16 o superior.

### A-013 · Licencia de la fuente Inter
- **Estado:** Resuelto (2026-12-09)
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** T0.3.5, B1.4
- **Detalle:** Inter usa la licencia SIL Open Font License 1.1, que permite autoalojarla; hay que incluir el archivo de licencia junto a la fuente. SF Pro (la fuente de Apple) **no** se puede usar en web.
- **Revisar en:** B1.4.
- **Acción requerida:** Claude Code incluye la licencia en `wwwroot/fonts/`.
- **Resolución:** `wwwroot/fonts/inter/LICENSE` (SIL OFL 1.1) está junto a la fuente desde T0.3.5; el check de B1.4 «Archivos CSS y fuente» verifica que exista. Se autoaloja con `@font-face` en `tokens.css`.

### A-004 · `/dev` sin autenticación hasta B1.5
- **Estado:** Resuelto (2026-12-15)
- **Resolución:** B1.5 protege los 4 controladores de `/dev` con `[HasPermission(Dev.Access)]` (también en Development); fuera de Development responde 404 antes de pedir sesión (`UseDevGate`), salvo `Dev:EnabledInProduction`. `/dev/api` acepta además la clave `X-Dev-Key`. Lo verifican el check «/dev protegido» y las pruebas de B1.5.
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** B1.2, B1.5
- **Detalle:** el hub `/dev` se construye antes que la autenticación. Mientras tanto solo debe responder en el entorno `Development`.
- **Revisar en:** B1.5.
- **Acción requerida:** Claude Code protege `/dev` con el permiso `Dev.Access` en B1.5 y resuelve este aviso.

### A-016 · Smart App Control bloquea la app y las pruebas
- **Estado:** Resuelto (2026-12-06)
- **Resolución:** el usuario desactivó Smart App Control. Verificado: compilación, `dotnet test` (2/2) y la app responde HTTP 200 con sus librerías.
- **Origen:** F0 / B0.3 (2026-12-06)
- **Afecta a:** T0.3.8 y toda ejecución local (`dotnet run`, `dotnet test`, *checks* de `/dev`)
- **Detalle:** Windows 11 tiene Smart App Control activo. Bloquea los ejecutables y DLLs compilados localmente porque no están firmados ni tienen reputación (`0x800711C7`). La compilación funciona; la ejecución no.
- **Revisar en:** antes de cerrar B0.3.
- **Acción requerida:** el **usuario** decide cómo resolverlo (es una configuración de seguridad del sistema; Claude Code no la cambia).

### A-012 · Misma versión de SQL Server en local y en el hosting
- **Estado:** Resuelto (2026-12-06)
- **Resolución:** el usuario desinstaló SQL Server 2022 Express e instaló **SQL Server 2025 Express (RTM 17.0.1000.7)** en `.\SQLEXPRESS`; bases del sistema con nivel de compatibilidad 170. Intercalación local: `SQL_Latin1_General_CP1_CI_AS`; la del hosting se compara en B1.7/B7.1 (todo el texto es `NVARCHAR`, así que el impacto esperado es solo en orden y comparación).
- **Origen:** Investigación previa (2026-12-05)
- **Afecta a:** B0.2, B1.1, B7.1
- **Detalle:** el hosting usa SQL Server 2025. Si la instancia local es de otra versión, hay que fijar el nivel de compatibilidad y evitar funciones que no existan en ambas.
- **Revisar en:** B0.2 y B1.1.
- **Acción requerida:** Claude Code verifica la versión local y lo informa.

