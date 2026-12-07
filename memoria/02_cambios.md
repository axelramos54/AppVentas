# Registro de cambios — AppVentas

> Historial de **toda** creación, modificación, mejora, corrección o eliminación de código, archivos, base de datos o memoria.
> **Se actualiza cada vez que se modifica algo.** Una entrada por cambio lógico (una tarea, una corrección), agregada **al final** del archivo, en orden cronológico.
> Sirve para saber qué cambió, cuándo, en qué fase y bloque, y cómo revertirlo si algo falla.

---

## Formato de cada entrada

```
### AAAA-MM-DD HH:mm · F# · B#.# · T#.#.# · <Tipo>
- **Qué:** descripción breve del cambio.
- **Archivos:** `ruta/archivo` (creado | modificado | eliminado), uno por línea si son varios.
- **BD:** script de historial y objetos afectados, o "—".
- **Por qué:** tarea del plan, decisión del usuario, aviso A-### o corrección.
- **Cómo revertir:** pasos concretos, o "revertir el commit del bloque".
- **Commit:** se completa al cerrar el bloque.
```

**Tipos:** `Creación` · `Modificación` · `Mejora` · `Corrección` · `Eliminación` · `Configuración` · `BD` · `Decisión` · `Memoria` · `Aviso`

**Notas:**
- La hora es local (Ciudad de México), tomada del sistema.
- Las **decisiones del usuario** se registran con el tipo `Decisión`: qué se preguntó, qué opciones hubo y qué se eligió.
- Si un cambio afecta a un bloque ya cerrado, se indica el bloque original en "Por qué".

---

## Entradas

### 2026-12-05 23:53 · F0 · B0.1 · — · Decisión
- **Qué:** el usuario confirmó la respuesta de arranque (prompt §2):
  1. Raíz del proyecto: `C:\Users\axelv\Documents\Code\AppVentas` (prompt y plantillas copiados ahí). Opciones: esta carpeta u otra → se eligió esta.
  2. LibMan como herramienta local del repo (opciones: global / local) → local.
  3. Inter desde jsDelivr con `@fontsource-variable/inter` (opciones: jsDelivr / descarga manual desde GitHub) → jsDelivr.
  4. Cadena de conexión de la web en `user-secrets`; pruebas con `appsettings.Test.json` sin secretos → aprobado.
  5. Carpeta de scripts: `scripts_db/` en lugar de `scripts bd/` (opciones: conservar con espacio / renombrar) → renombrar.
- **Archivos:** —
- **BD:** —
- **Por qué:** decisiones previas a F0 (prompt §2 y §4).
- **Cómo revertir:** —
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-05 23:53 · F0 · B0.1 · T0.1.1–T0.1.3 · Memoria
- **Qué:** creación de la carpeta `memoria/` y de los 5 archivos de memoria a partir de `plantillas/` (con `{FECHA_INICIO}` = 2026-12-05), y de `CLAUDE.md` en la raíz desde `plantillas/CLAUDE_raiz.md`. `PROMPT_AppVentas.md` y `plantillas/` quedan en la raíz como referencia, sin modificar.
- **Archivos:** `memoria/01_contexto_general.md`, `memoria/02_cambios.md`, `memoria/03_pasos.md`, `memoria/04_avisos.md`, `memoria/05_instrucciones.md`, `CLAUDE.md` (creados)
- **BD:** —
- **Por qué:** arranque del proyecto (prompt §8.1), tareas T0.1.1–T0.1.3.
- **Cómo revertir:** eliminar la carpeta `memoria/` y `CLAUDE.md`.
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-05 23:53 · F0 · B0.1 · — · Memoria
- **Qué:** se aplica la decisión `scripts_db/`: texto de T0.3.7 en Pasos, ruta en las reglas de oro y en los comandos frecuentes de `CLAUDE.md`. Se agregan en `05_instrucciones.md` (F0) las decisiones aprobadas que ajustan el prompt §8.
- **Archivos:** `memoria/03_pasos.md`, `CLAUDE.md`, `memoria/05_instrucciones.md` (modificados)
- **BD:** —
- **Por qué:** decisión del usuario (entrada anterior).
- **Cómo revertir:** volver a `scripts bd/` en esos tres archivos y quitar el bloque de decisiones de F0.
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-05 23:53 · F0 · B0.1 · T0.3.7 · Aviso
- **Qué:** nuevo aviso A-015: el contexto general y el prompt dicen `scripts bd/`, pero la carpeta real es `scripts_db/`. T0.3.7 marcada con `⚠️ A-015`.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md` (modificados)
- **BD:** —
- **Por qué:** el contexto general es inmutable; la discrepancia se documenta en Avisos (prompt §5.2).
- **Cómo revertir:** eliminar A-015 y su marca en T0.3.7.
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-05 23:55 · F0 · B0.1 · T0.1.1–T0.1.4 · Memoria
- **Qué:** cierre de B0.1 confirmado por el usuario: tareas marcadas ✅ y "Estado actual" actualizado (siguiente: B0.2).
- **Archivos:** `memoria/03_pasos.md` (modificado)
- **BD:** —
- **Por qué:** confirmación del usuario (prompt §6.9). Sin commit propio por la excepción de F0.
- **Cómo revertir:** desmarcar T0.1.1–T0.1.4 y restaurar "Estado actual".
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-05 23:57 · F0 · B0.2 · T0.2.1 · Configuración
- **Qué:** verificación inicial de herramientas.
  | Herramienta | Encontrado | Estado |
  |---|---|---|
  | Git for Windows | 2.56.1.windows.1 | ✅ |
  | .NET SDK | 10.0.404 | ✅ |
  | SQL Server | Express 2022 (16.0.1000.6, RTM) en `.\SQLEXPRESS`, servicio **detenido** (inicio automático) | ❌ se esperaba 2025 (17.x) — A-012 |
  | sqlcmd | ODBC 16.0.1000.6 (admite `-f 65001`) | ✅ |
  | LibMan CLI | no instalado | ❌ (se instalará como herramienta local en B0.3, con permiso) |
  | SSMS | 22.12 | ✅ |
  | Visual Studio | no encontrado | opcional |
  | winget | 1.30.310 | ✅ (`Microsoft.SQLServer.2025.Express` 17.0.1000.7 disponible) |
- **Archivos:** —
- **BD:** —
- **Por qué:** T0.2.1 (prompt §8.2).
- **Cómo revertir:** —
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:33 · F0 · B0.2 · T0.2.2–T0.2.3 · Decisión
- **Qué:** versión de SQL Server local. Opciones: A) actualizar `SQLEXPRESS` a 2025, B) instancia nueva 2025, C) quedarse en 2022 con compatibilidad 160. El usuario desinstaló 2022 e instaló **SQL Server 2025 Express** en `.\SQLEXPRESS` (equivalente a A, sin conservar bases anteriores).
- **Archivos:** —
- **BD:** — (instancia nueva, solo bases del sistema)
- **Por qué:** A-012.
- **Cómo revertir:** —
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:33 · F0 · B0.2 · T0.2.4 · Configuración
- **Qué:** verificación final de herramientas.
  | Herramienta | Versión | Estado |
  |---|---|---|
  | Git for Windows | 2.56.1.windows.1 | ✅ |
  | .NET SDK | 10.0.404 | ✅ |
  | SQL Server | 2025 Express (RTM 17.0.1000.7), `.\SQLEXPRESS`, servicio automático y en ejecución; intercalación `SQL_Latin1_General_CP1_CI_AS` | ✅ |
  | sqlcmd | 17.0.1000.7 (ODBC Driver 18); `-f 65001` verificado con texto acentuado | ✅ |
  | LibMan CLI | se instala como herramienta local en B0.3 | pendiente |
  | SSMS | 22.12 | ✅ |
  | Visual Studio | no instalado (opcional, se decide en B1.7/F7) | — |
- **Nota técnica:** el ODBC Driver 18 cifra la conexión por defecto y el certificado local no es de confianza, así que todo `sqlcmd` local lleva **`-C`** (confiar en el certificado del servidor). La cadena de conexión de la app ya lleva `TrustServerCertificate=True`.
- **Archivos:** `CLAUDE.md` (modificado: `-C` en el comando frecuente de `sqlcmd`), `memoria/05_instrucciones.md` (modificado: `-C` en B1.1 / `recrear-bd.ps1`)
- **BD:** —
- **Por qué:** T0.2.3–T0.2.4.
- **Cómo revertir:** quitar `-C` de ambos archivos.
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:33 · F0 · B0.2 · — · Aviso
- **Qué:** A-012 resuelto y movido a "Avisos resueltos"; marcas `⚠️ A-012` → `☑️ A-012` en B0.2, B1.1 y B7.1. La comparación de intercalación con el hosting queda anotada para B1.7/B7.1.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md` (modificados)
- **BD:** —
- **Por qué:** SQL Server local = 2025, igual que el hosting.
- **Cómo revertir:** regresar A-012 a "Abierto" y restaurar las marcas.
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:37 · F0 · B0.2 · T0.2.1–T0.2.4 · Memoria
- **Qué:** cierre de B0.2 confirmado por el usuario: tareas marcadas ✅ y "Estado actual" actualizado (siguiente: B0.3).
- **Archivos:** `memoria/03_pasos.md` (modificado)
- **BD:** —
- **Por qué:** confirmación del usuario. Sin commit propio por la excepción de F0.
- **Cómo revertir:** desmarcar T0.2.1–T0.2.4 y restaurar "Estado actual".
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:37 · F0 · B0.3 · T0.3.1–T0.3.3 · Creación
- **Qué:** repositorio Git (rama `main`, sin commits todavía), `.gitignore` de .NET + exclusiones (`src/AppVentas.Web/almacen/*`, `appsettings.Local.json`, `*.local.json`, `.claude/settings.local.json`). Solución `AppVentas.slnx` (formato del SDK 10), `src/AppVentas.Web` (MVC, net10.0) y `tests/AppVentas.Tests` (xUnit, con referencia a la web). Estructura de carpetas del prompt §8.3 con `.gitkeep`.
- **Archivos:** `.gitignore`, `AppVentas.slnx`, `src/AppVentas.Web/**` (plantilla), `tests/AppVentas.Tests/AppVentas.Tests.csproj` (creados); `.gitkeep` en Areas/Admin, Areas/Dev, Controllers/Api, Data/Repositories, Services, Models/Entities, Models/ViewModels, Models/Dtos, Infrastructure/Auth, Infrastructure/Logging, Infrastructure/DevChecks, Hubs, almacen, scripts_db/historial (creados)
- **BD:** —
- **Por qué:** T0.3.1–T0.3.3.
- **Cómo revertir:** borrar `.git/`, `.gitignore`, `AppVentas.slnx`, `src/` y `tests/`.
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:37 · F0 · B0.3 · T0.3.4–T0.3.5 · Configuración
- **Qué:** paquetes preaprobados en la web: `Dapper` 2.1.100 y `Microsoft.Data.SqlClient` 8.0.0. LibMan CLI 3.0.114 como herramienta local (`dotnet-tools.json`). `libman.json` (proveedor jsDelivr): `bootstrap-icons@1.13.2`, `@microsoft/signalr@10.0.0` (misma versión mayor que .NET 10), `chart.js@4.6.2`, `@fontsource-variable/inter@5.3.0` (latin y latin-ext, normal e itálica, + `LICENSE` OFL en `wwwroot/fonts/inter/`, A-013). Las librerías se versionan en Git como las de la plantilla.
- **Archivos:** `dotnet-tools.json`, `src/AppVentas.Web/libman.json`, `src/AppVentas.Web/wwwroot/lib/{bootstrap-icons,microsoft-signalr,chartjs}/**`, `src/AppVentas.Web/wwwroot/fonts/inter/**` (creados); `src/AppVentas.Web/AppVentas.Web.csproj` (modificado)
- **BD:** —
- **Por qué:** T0.3.4–T0.3.5; decisiones del 2026-12-05.
- **Cómo revertir:** `dotnet remove package`, borrar `libman.json`, las carpetas de librerías y `dotnet-tools.json`.
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:37 · F0 · B0.3 · T0.3.6 · Configuración
- **Qué:** `user-secrets` inicializado; `ConnectionStrings:AppVentas` local guardada ahí (Windows auth, BD `AppVentas`). `appsettings.json`: `ConnectionStrings:AppVentas` vacía, `Regional` (`es-MX`, `America/Mexico_City`, `MXN`) y `Storage:RootPath = almacen`. `Program.cs`: cultura por defecto y `UseRequestLocalization` con es-MX; `public partial class Program` para pruebas de integración. Pruebas: `appsettings.Test.json` (apunta a `AppVentas_Test`, sin secretos, copiado a la salida); `RegionalSettingsTests` (zona horaria y formato de moneda) reemplaza a `UnitTest1.cs` de la plantilla.
- **Archivos:** `src/AppVentas.Web/appsettings.json`, `src/AppVentas.Web/Program.cs`, `src/AppVentas.Web/AppVentas.Web.csproj` (`UserSecretsId`), `tests/AppVentas.Tests/AppVentas.Tests.csproj` (modificados); `tests/AppVentas.Tests/appsettings.Test.json`, `tests/AppVentas.Tests/RegionalSettingsTests.cs` (creados); `tests/AppVentas.Tests/UnitTest1.cs` (eliminado, archivo de plantilla)
- **BD:** —
- **Por qué:** T0.3.6, A-007.
- **Cómo revertir:** `dotnet user-secrets clear`, restaurar los archivos de la plantilla.
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:37 · F0 · B0.3 · T0.3.7 · Creación
- **Qué:** `scripts_db/00`–`04` con encabezado (sin objetos) y `historial/`; esqueleto de `herramientas/recrear-bd.ps1` (parámetros `-Servidor`, `-Base`, `-SinDemo`, `-Forzar`; lista los scripts y no ejecuta nada; UTF-8 con BOM para PowerShell 5.1). Probado: corre y termina con código 0.
- **Archivos:** `scripts_db/00_crear_bd.sql`, `scripts_db/01_base_de_datos.sql`, `scripts_db/02_procedimientos.sql`, `scripts_db/03_datos_iniciales.sql`, `scripts_db/04_datos_demo.sql`, `herramientas/recrear-bd.ps1` (creados)
- **BD:** —
- **Por qué:** T0.3.7, A-015.
- **Cómo revertir:** borrar `scripts_db/` y `herramientas/`.
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:37 · F0 · B0.3 · T0.3.8 · Aviso
- **Qué:** `dotnet build` correcto (0 advertencias, 0 errores), pero **Smart App Control** de Windows (estado 1 = activo) bloquea la carga de `AppVentas.Tests.dll` y la ejecución de `AppVentas.Web.exe` ("An Application Control policy has blocked this file", 0x800711C7). No se puede ejecutar la app ni `dotnet test`. Nuevo aviso A-016; T0.3.8 marcada con `⚠️ A-016`.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md` (modificados)
- **BD:** —
- **Por qué:** bloqueo del entorno; la decisión es del usuario (configuración de seguridad del sistema).
- **Cómo revertir:** —
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:46 · F0 · B0.3 · T0.3.1 · Decisión
- **Qué:** repositorio remoto. Opciones: GitHub / solo local → GitHub: `https://github.com/axelramos54/AppVentas` (configurado como `origin`; estaba vacío). El usuario configuró su identidad de Git (`user.name`, `user.email`).
- **Archivos:** — (configuración de `.git/`)
- **BD:** —
- **Por qué:** T0.3.1; regla de Git §1.12 (push después de cada commit confirmado).
- **Cómo revertir:** `git remote remove origin`.
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:46 · F0 · B0.3 · T0.3.8 · Aviso
- **Qué:** A-016 resuelto (el usuario desactivó Smart App Control) y movido a "Avisos resueltos"; T0.3.8 marcada `☑️ A-016`. Ronda de pruebas: `dotnet build` 0 advertencias / 0 errores; `dotnet test` 2/2 correctas; `dotnet run` → `http://localhost:5193` responde 200 ("Home Page - AppVentas.Web") y sirve Inter (licencia), Bootstrap Icons, SignalR y Chart.js con 200.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md` (modificados)
- **BD:** —
- **Por qué:** T0.3.8.
- **Cómo revertir:** —
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC)

### 2026-12-06 00:47 · F0 · B0.3 · T0.3.1–T0.3.9 · Memoria
- **Qué:** cierre de B0.3 y de la Fase 0 confirmado por el usuario: tareas marcadas ✅, "Estado actual" actualizado (siguiente: B1.1). Commit `[F0/B0.3] Plantilla base MVC` (incluye B0.1 y B0.2), etiqueta `fase-0` y push a `origin`.
- **Archivos:** `memoria/03_pasos.md` (modificado)
- **BD:** —
- **Por qué:** confirmación del usuario (prompt §6.9 y §7).
- **Cómo revertir:** desmarcar T0.3.1–T0.3.9; `git tag -d fase-0`.
- **Commit:** `b29d9ca` ([F0/B0.3] Plantilla base MVC) · etiqueta `fase-0`

### 2026-12-06 00:55 · F1 · B1.1 · — · Decisión
- **Qué:** decisiones de B1.1 aprobadas por el usuario (todas las recomendadas):
  1. Repositorios con **clase base común** (solo SPs, `CancellationToken`, traducción de errores 50001–50005 a `Result`) — opciones: base común / Dapper directo.
  2. Los **consolidados registran en `SchemaVersions` los incrementales que incluyen** (al final de `03_datos_iniciales.sql`, que corre en todo entorno) — opciones: registrar / no registrar.
  3. `AppVentas_Test` se **recrea manualmente con `recrear-bd.ps1` antes de cada ronda**; si no existe, las pruebas fallan con un mensaje claro — opciones: manual / automático en las pruebas.
  4. **Sin intercalación forzada** al crear la BD (igual que el hosting); las búsquedas de F2 usarán comparación sin acentos explícita — opciones: heredar / `Modern_Spanish_CI_AI`.
- **Archivos:** —
- **BD:** —
- **Por qué:** presentación de B1.1 (protocolo §6.2–6.3).
- **Cómo revertir:** —
- **Commit:** `414d756` ([F1/B1.1] Base de datos y acceso a datos)

### 2026-12-06 00:55 · F1 · B1.1 · — · Configuración
- **Qué:** `.gitattributes` para normalizar saltos de línea (CRLF en `.sql`, `.ps1`, `.cs`; LF en `.md`; fuentes e íconos binarios).
- **Archivos:** `.gitattributes` (creado)
- **BD:** —
- **Por qué:** detalle interno anunciado en la presentación de B1.1 (advertencias LF/CRLF del commit de F0).
- **Cómo revertir:** borrar `.gitattributes`.
- **Commit:** `414d756` ([F1/B1.1] Base de datos y acceso a datos)

### 2026-12-06 00:58 · F1 · B1.1 · T1.1.1–T1.1.2 · BD
- **Qué:** `00_crear_bd.sql` crea la BD de `$(NombreBD)` si no existe (sin intercalación forzada). Incremental `2026-12-06_001_F1-B1.1_base_inicial.sql`: esquemas `auth`, `catalog`, `sales`, `bot`, `logs`; tabla `dbo.SchemaVersions` (`Id` PK, `AppliedAt`, `Block`, `Description`; índice por `AppliedAt`); SPs `dbo.usp_System_Ping` y `dbo.usp_SchemaVersions_GetLatest` (`@Top` 1–100, `THROW 50002` fuera de rango). Aplicado a `AppVentas` (creada) dos veces: re-ejecutable. Consolidados `01` (esquemas + tabla), `02` (SPs) y `03` (registro de incrementales incluidos con `MERGE`, decisión B1.1) actualizados.
- **Archivos:** `scripts_db/00_crear_bd.sql`, `scripts_db/01_base_de_datos.sql`, `scripts_db/02_procedimientos.sql`, `scripts_db/03_datos_iniciales.sql` (modificados); `scripts_db/historial/2026-12-06_001_F1-B1.1_base_inicial.sql` (creado)
- **BD:** `AppVentas` y `AppVentas_Test` creadas en `.\SQLEXPRESS`; objetos: 5 esquemas, `dbo.SchemaVersions`, `dbo.usp_System_Ping`, `dbo.usp_SchemaVersions_GetLatest`.
- **Por qué:** T1.1.1–T1.1.2.
- **Cómo revertir:** `DROP PROCEDURE dbo.usp_SchemaVersions_GetLatest, dbo.usp_System_Ping; DROP TABLE dbo.SchemaVersions;` y los esquemas; o eliminar las BD.
- **Commit:** `414d756` ([F1/B1.1] Base de datos y acceso a datos)

### 2026-12-06 00:58 · F1 · B1.1 · T1.1.3 · Creación
- **Qué:** `herramientas/recrear-bd.ps1` funcional: valida el nombre (solo `[A-Za-z0-9_]`), solo elimina `AppVentas_Test` salvo `-Forzar`, ejecuta `00` en `master` y `01`–`04` en la BD con `sqlcmd -C -b -f 65001`, `-SinDemo` omite `04`, reporta el script que falla (código 1). Correcciones durante el bloque: BOM duplicado y la salida de `sqlcmd` mezclada con el código de retorno (ahora va a `Out-Host`). Verificado: dos ejecuciones seguidas correctas; rechaza `AppVentas` sin `-Forzar` y nombres inválidos; `AppVentas` y `AppVentas_Test` tienen los mismos 5 objetos y la misma fila en `SchemaVersions`.
- **Archivos:** `herramientas/recrear-bd.ps1` (modificado)
- **BD:** —
- **Por qué:** T1.1.3.
- **Cómo revertir:** restaurar el esqueleto de B0.3.
- **Commit:** `414d756` ([F1/B1.1] Base de datos y acceso a datos)

### 2026-12-06 00:58 · F1 · B1.1 · T1.1.4–T1.1.5 · Creación
- **Qué:** acceso a datos con Dapper. `Result`/`Result<T>` + `BusinessErrorCode` (50001–50005) con mensajes en español y `Detail` técnico. `ISqlConnectionFactory`/`SqlConnectionFactory` (lee `ConnectionStrings:AppVentas`; mensaje claro si falta). `RepositoryBase` (solo SPs, `CancellationToken`, timeout 30 s, traduce `SqlException` 50001–50005 a `Result`). `ISystemRepository`/`SystemRepository` (ping y versiones). DTOs `DatabasePingDto` y `SchemaVersionDto`. `IDatabaseHealthService`/`DatabaseHealthService` (nunca lanza salvo cancelación; registra la falla). Registro en DI con `AddDataAccess()` en `Program.cs`.
- **Archivos:** `src/AppVentas.Web/Infrastructure/Result.cs`, `src/AppVentas.Web/Data/ISqlConnectionFactory.cs`, `src/AppVentas.Web/Data/DataServiceCollectionExtensions.cs`, `src/AppVentas.Web/Data/Repositories/RepositoryBase.cs`, `src/AppVentas.Web/Data/Repositories/SystemRepository.cs`, `src/AppVentas.Web/Models/Dtos/SystemDtos.cs`, `src/AppVentas.Web/Services/DatabaseHealthService.cs` (creados); `src/AppVentas.Web/Program.cs` (modificado); `.gitkeep` de `Data/Repositories`, `Services`, `Models/Dtos` (eliminados, las carpetas ya tienen archivos)
- **BD:** —
- **Por qué:** T1.1.4–T1.1.5; decisión 1A.
- **Cómo revertir:** borrar los archivos creados y quitar `AddDataAccess()`.
- **Commit:** `414d756` ([F1/B1.1] Base de datos y acceso a datos)

### 2026-12-06 00:58 · F1 · B1.1 · T1.1.6–T1.1.7 · Creación
- **Qué:** contrato `IDevCheck` + `DevCheckResult`/`DevCheckStatus` (§1.10) y 3 *checks* de B1.1: conexión a la BD, versión de SQL Server (Ok con 17.x y compatibilidad ≥ 170; si no, Warning) y últimos scripts aplicados. Se mostrarán en `/dev` desde B1.2. Pruebas: `TestDatabaseFixture` (lee `appsettings.Test.json` + variables `APPVENTAS_*`; si falta la BD, falla con la instrucción de `recrear-bd.ps1`), 7 de integración (conexión, ping, SchemaVersions, error 50002 traducido para `@Top` 0 y 101, salud, los 3 checks en Ok) y 7 unitarias (fábrica sin cadena, rango de códigos, mensaje por defecto).
- **Archivos:** `src/AppVentas.Web/Infrastructure/DevChecks/IDevCheck.cs`, `src/AppVentas.Web/Infrastructure/DevChecks/B1_1_DatabaseChecks.cs`, `tests/AppVentas.Tests/Integration/TestDatabaseFixture.cs`, `tests/AppVentas.Tests/Integration/B1_1_DatabaseTests.cs`, `tests/AppVentas.Tests/Unit/B1_1_DataAccessUnitTests.cs` (creados); `Infrastructure/DevChecks/.gitkeep` (eliminado)
- **BD:** —
- **Por qué:** T1.1.6–T1.1.7; decisión 3A.
- **Cómo revertir:** borrar los archivos creados.
- **Commit:** `414d756` ([F1/B1.1] Base de datos y acceso a datos)

### 2026-12-06 00:58 · F1 · B1.1 · — · Configuración
- **Qué:** ronda de pruebas de B1.1: `recrear-bd.ps1 -Base AppVentas_Test` correcto; `dotnet build` 0 advertencias / 0 errores; `dotnet test` 16/16 correctas (incluye las 2 de B0.3); la app arranca y responde 200 con el nuevo registro en DI.
- **Archivos:** —
- **BD:** —
- **Por qué:** ronda de pruebas (prompt §10.3; sin `/dev` todavía).
- **Cómo revertir:** —
- **Commit:** `414d756` ([F1/B1.1] Base de datos y acceso a datos)

### 2026-12-06 01:06 · F1 · B1.1 · T1.1.1–T1.1.7 · Memoria
- **Qué:** cierre de B1.1 confirmado por el usuario: tareas marcadas ✅ y "Estado actual" actualizado (siguiente: B1.2). Commit `[F1/B1.1] Base de datos y acceso a datos` y push.
- **Archivos:** `memoria/03_pasos.md` (modificado)
- **BD:** —
- **Por qué:** confirmación del usuario (prompt §6.9).
- **Cómo revertir:** desmarcar T1.1.1–T1.1.7 y restaurar "Estado actual".
- **Commit:** `414d756` ([F1/B1.1] Base de datos y acceso a datos)

### 2026-12-06 01:22 · F1 · B1.2 · — · Decisión
- **Qué:** decisiones de B1.2 aprobadas por el usuario (todas las recomendadas):
  1. Catálogo de fases y bloques del hub como **lista fija en C#** (`DevCatalog`) + prueba de consistencia — opciones: C# / JSON / leer `03_pasos.md`.
  2. Último resultado de cada check **en memoria** (se pierde al reiniciar) — opciones: memoria / ejecutar al abrir / tabla en BD.
  3. **Agregar `Microsoft.AspNetCore.Mvc.Testing`** al proyecto de pruebas — opciones: agregar / verificar a mano.
- **Archivos:** —
- **BD:** —
- **Por qué:** presentación de B1.2.
- **Cómo revertir:** —
- **Commit:** —

### 2026-12-06 01:22 · F1 · B1.2 · — · Configuración
- **Qué:** paquete `Microsoft.AspNetCore.Mvc.Testing` **10.0.15** en `tests/AppVentas.Tests` (se fija la versión 10.0.x: la más reciente es 11.0.0, que requiere .NET 11; coincide con el runtime ASP.NET Core 10.0.15 instalado).
- **Archivos:** `tests/AppVentas.Tests/AppVentas.Tests.csproj` (modificado)
- **BD:** —
- **Por qué:** decisión 3A.
- **Cómo revertir:** `dotnet remove tests/AppVentas.Tests package Microsoft.AspNetCore.Mvc.Testing`.
- **Commit:** —

### 2026-12-06 01:22 · F1 · B1.2 · T1.2.1–T1.2.5 · Creación
- **Qué:** hub `/dev`.
  - **Acceso:** `DevAccessFilter` (filtro de recurso) → 404 fuera de `Development` (A-004). `DevOptions` + clave `Dev:EnabledInProduction=false` en `appsettings.json` (sin uso hasta B1.5).
  - **Núcleo:** `DevCatalog` (F0–F8 con sus bloques y enlaces), `DevCheckRunner` (de uno en uno, límite de 10 s configurable, excepciones → Fail con log), `DevCheckResultStore` (singleton en memoria), descubrimiento por reflexión de `IDevCheck` en `AddDevHub()`; cliente HTTP con nombre `DevSelf` y `IHttpContextAccessor`.
  - **Páginas** (área `Dev`, diseño provisional con Bootstrap): `GET /dev` (fases, bloques, n.º de checks, estado agregado y hora del último resultado), `GET /dev/bloque/{id}` (checks con Probar/Probar todo, resultado, duración, detalle; sección "Últimos errores" → "Disponible en B1.3"; enlaces), `POST /dev/probar` (antiforgery por encabezado `RequestVerificationToken`), `GET /dev/api/checks?bloque={id}` (JSON; sin bloque, todos; bloque inexistente → 404).
  - **Front-end:** `wwwroot/js/dev.js` (módulo vanilla, `fetch` + token, hora en `America/Mexico_City`), `wwwroot/css/dev.css`.
  - **Regional:** `RegionalSettings` (opciones de la sección `Regional`, `ToLocal` para mostrar horas UTC en la zona del negocio).
- **Archivos:** `src/AppVentas.Web/Areas/Dev/Controllers/DevController.cs`, `src/AppVentas.Web/Areas/Dev/Controllers/DevApiController.cs`, `src/AppVentas.Web/Areas/Dev/Views/_ViewImports.cshtml`, `src/AppVentas.Web/Areas/Dev/Views/_ViewStart.cshtml`, `src/AppVentas.Web/Areas/Dev/Views/Shared/_DevLayout.cshtml`, `src/AppVentas.Web/Areas/Dev/Views/Shared/_DevStatusBadge.cshtml`, `src/AppVentas.Web/Areas/Dev/Views/Dev/Index.cshtml`, `src/AppVentas.Web/Areas/Dev/Views/Dev/Block.cshtml`, `src/AppVentas.Web/Infrastructure/DevChecks/DevCatalog.cs`, `src/AppVentas.Web/Infrastructure/DevChecks/DevCheckRunner.cs`, `src/AppVentas.Web/Infrastructure/DevChecks/DevAccessFilter.cs`, `src/AppVentas.Web/Infrastructure/DevChecks/DevServiceCollectionExtensions.cs`, `src/AppVentas.Web/Infrastructure/RegionalSettings.cs`, `src/AppVentas.Web/Models/ViewModels/DevViewModels.cs`, `src/AppVentas.Web/wwwroot/js/dev.js`, `src/AppVentas.Web/wwwroot/css/dev.css` (creados); `src/AppVentas.Web/Program.cs`, `src/AppVentas.Web/appsettings.json` (modificados)
- **BD:** —
- **Por qué:** T1.2.1–T1.2.5; decisiones 1A y 2A; A-004.
- **Cómo revertir:** borrar el área `Dev` y los archivos creados; quitar `AddDevHub()` y `Configure<RegionalSettings>` de `Program.cs`.
- **Commit:** —

### 2026-12-06 01:22 · F1 · B1.2 · T1.2.6 · Creación
- **Qué:** checks de B1.2: `DevCheckDiscoveryCheck` (hay checks, todos de bloques del catálogo, mismas clases que registros en DI) y `DevApiEndpointCheck` (petición HTTP real a `/dev/api/checks?bloque=B1.1` y validación del JSON). Pruebas: `AppFactory` (`WebApplicationFactory` con `AppVentas_Test` y entorno configurable; el cliente `DevSelf` usa el servidor en memoria), 17 de punta a punta (páginas 200, índice con todos los bloques, 404 de bloque inexistente, JSON de B1.1/B1.2/todos en Ok, 404 en Production y Staging, POST sin token → 400, POST con token ejecuta y guarda) y 5 unitarias (catálogo, consistencia de bloques, excepción → Fail, tiempo agotado → Fail, filtros).
- **Archivos:** `src/AppVentas.Web/Infrastructure/DevChecks/B1_2_DevHubChecks.cs`, `tests/AppVentas.Tests/Integration/AppFactory.cs`, `tests/AppVentas.Tests/Integration/B1_2_DevHubTests.cs`, `tests/AppVentas.Tests/Unit/B1_2_DevHubUnitTests.cs` (creados)
- **BD:** —
- **Por qué:** T1.2.6.
- **Cómo revertir:** borrar los archivos creados.
- **Commit:** —

### 2026-12-06 01:22 · F1 · B1.2 · — · Corrección
- **Qué:** Razor codificaba los caracteres no ASCII como entidades (`Conexi&#xF3;n`); detectado por una prueba. Se configura `WebEncoderOptions` con `UnicodeRanges.All`: acentos y "ñ" se escriben tal cual; `<`, `>`, `&` y comillas se siguen codificando.
- **Archivos:** `src/AppVentas.Web/Program.cs` (modificado)
- **BD:** —
- **Por qué:** HTML legible y más ligero en un sitio en español.
- **Cómo revertir:** quitar el `Configure<WebEncoderOptions>`.
- **Commit:** —

### 2026-12-06 01:22 · F1 · B1.2 · — · Configuración
- **Qué:** ronda de pruebas de B1.2. El `dotnet watch` del usuario bloqueaba `bin/`, así que se compiló y probó con `--artifacts-path` en una carpeta temporal (sin detenerlo). Resultados: `dotnet build` 0 advertencias / 0 errores; `dotnet test` **38/38**; arranque limpio en Development (puerto 5299): `/dev`, `/dev/bloque/B1.1`, `/dev/api/checks?bloque=B1.1` y `?bloque=B1.2` → 200, 5 checks en Ok. La instancia de `dotnet watch` en curso devolvía 500 ("Falta la cadena de conexión") tras 5 recargas en caliente con cambios de `Program.cs` y configuración; los `user-secrets` están correctos y un arranque limpio funciona → se le pide al usuario reiniciar `watch`.
- **Archivos:** —
- **BD:** —
- **Por qué:** ronda de pruebas (prompt §10.3).
- **Cómo revertir:** —
- **Commit:** —

### 2026-12-06 01:38 · F1 · B1.2 · T1.1.4–T1.1.5 · Corrección
- **Qué:** corrección de **B1.1** aprobada por el usuario. `SqlConnectionFactory` validaba la cadena en el constructor: si faltaba, cualquier página que usara la BD (incluido `/dev`) respondía 500. Ahora la valida **al abrir la conexión** (y la relee en cada apertura), así `/dev` carga y el check "Conexión a la BD" muestra Fail con el mensaje. Además, `ISqlConnectionFactory.DescribeTarget()` devuelve solo servidor y BD (nunca usuario ni contraseña; avisa si falta `Database=`), y `DatabaseHealthService` lo agrega a los mensajes de falla para diagnosticar a qué BD intenta conectarse la app.
- **Detonante:** el `dotnet watch` del usuario (terminal de VS Code) respondía 500 por falta de cadena aunque `user-secrets` la tiene; tras la corrección carga, pero conecta a una BD sin los SPs (`Could not find stored procedure 'dbo.usp_System_Ping'`), mientras que `AppVentas` sí los tiene → la cadena efectiva de esa terminal viene de otra fuente (pendiente de diagnóstico con el usuario).
- **Archivos:** `src/AppVentas.Web/Data/ISqlConnectionFactory.cs`, `src/AppVentas.Web/Services/DatabaseHealthService.cs`, `tests/AppVentas.Tests/Unit/B1_1_DataAccessUnitTests.cs`, `tests/AppVentas.Tests/Integration/TestDatabaseFixture.cs`, `tests/AppVentas.Tests/Integration/AppFactory.cs` (`Overrides` de configuración), `tests/AppVentas.Tests/Integration/B1_2_DevHubTests.cs` (modificados)
- **BD:** —
- **Por qué:** regla de oro 8 (falla de un bloque cerrado: avisar y corregir con aprobación). Bloque original: B1.1.
- **Pruebas:** `dotnet build` 0 advertencias; `dotnet test` **43/43** (nuevas: abrir sin cadena lanza al abrir, salud sin cadena no lanza, `/dev` sin cadena carga con el check en Fail, `DescribeTarget` sin credenciales / sin `Database` / sin cadena).
- **Cómo revertir:** volver a validar en el constructor y quitar `DescribeTarget`.
- **Commit:** —

### 2026-12-06 18:16 · F1 · B1.2 · — · Aviso
- **Qué:** nuevo aviso A-017. Durante la revisión de B1.2, `/dev` reportó "Conectado a db85479 (SQL Server 17.0.5065.9)": el usuario confirmó que creó la BD de MonsterASP, le aplicó el script de B1.1 y lanzó la app local con `ConnectionStrings__AppVentas` apuntando a ella en una terminal. Verificado: la cadena del hosting no está en ningún archivo del repositorio ni en `user-secrets` (que siguen apuntando a `.\SQLEXPRESS` / `AppVentas`). Marcas `⚠️ A-017` en B1.3, B1.7 y B7.1.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md` (modificados)
- **BD:** hosting `db85479`: incremental `2026-12-06_001_F1-B1.1_base_inicial` aplicado por el usuario.
- **Por qué:** los checks que escriben datos (desde B1.3) no deben correr contra el hosting y su BD queda atrasada con cada incremental nuevo.
- **Cómo revertir:** —
- **Commit:** —

### 2026-12-06 18:25 · F1 · B1.2 · T0.3.6 · Corrección
- **Qué:** causa real de la cadena del hosting: Claude Code corre **virtualizado** (app empaquetada de Windows) y su `dotnet user-secrets set` de B0.3 se escribió en `%LOCALAPPDATA%\Packages\Claude_*\LocalCache\Roaming\Microsoft\UserSecrets\…`, no en el almacén real del usuario (`%APPDATA%\Microsoft\UserSecrets\…`). El almacén real estaba vacío (de ahí el primer "Falta la cadena") y luego el usuario guardó ahí la cadena del hosting. A-017 corregido (no era una variable de entorno) y nota agregada en A-007: **solo el usuario** ejecuta `dotnet user-secrets set`. El usuario pegó en el chat la cadena del hosting con contraseña: se le recomendó cambiarla en el panel de MonsterASP; no se copia en la memoria.
- **Archivos:** `memoria/04_avisos.md` (modificado)
- **BD:** —
- **Por qué:** T0.3.6 (B0.3, bloque cerrado) y diagnóstico de B1.2.
- **Cómo revertir:** —
- **Commit:** —

### 2026-12-06 18:44 · F1 · B1.2 · T1.2.1–T1.2.6 · Memoria
- **Qué:** cierre de B1.2 confirmado por el usuario (su `/dev` muestra "Conectado a AppVentas" con la BD local): tareas marcadas ✅ y "Estado actual" actualizado (siguiente: B1.3). Commit `[F1/B1.2] Hub de desarrollador /dev` (incluye la corrección de B1.1 y los avisos A-017 y la nota de A-007) y push.
- **Archivos:** `memoria/03_pasos.md` (modificado)
- **BD:** —
- **Por qué:** confirmación del usuario (prompt §6.9).
- **Cómo revertir:** desmarcar T1.2.1–T1.2.6 y restaurar "Estado actual".
- **Commit:** —
