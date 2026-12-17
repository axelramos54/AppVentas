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
- **Commit:** `c69912c` ([F1/B1.2] Hub de desarrollador /dev)

### 2026-12-06 01:22 · F1 · B1.2 · — · Configuración
- **Qué:** paquete `Microsoft.AspNetCore.Mvc.Testing` **10.0.15** en `tests/AppVentas.Tests` (se fija la versión 10.0.x: la más reciente es 11.0.0, que requiere .NET 11; coincide con el runtime ASP.NET Core 10.0.15 instalado).
- **Archivos:** `tests/AppVentas.Tests/AppVentas.Tests.csproj` (modificado)
- **BD:** —
- **Por qué:** decisión 3A.
- **Cómo revertir:** `dotnet remove tests/AppVentas.Tests package Microsoft.AspNetCore.Mvc.Testing`.
- **Commit:** `c69912c` ([F1/B1.2] Hub de desarrollador /dev)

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
- **Commit:** `c69912c` ([F1/B1.2] Hub de desarrollador /dev)

### 2026-12-06 01:22 · F1 · B1.2 · T1.2.6 · Creación
- **Qué:** checks de B1.2: `DevCheckDiscoveryCheck` (hay checks, todos de bloques del catálogo, mismas clases que registros en DI) y `DevApiEndpointCheck` (petición HTTP real a `/dev/api/checks?bloque=B1.1` y validación del JSON). Pruebas: `AppFactory` (`WebApplicationFactory` con `AppVentas_Test` y entorno configurable; el cliente `DevSelf` usa el servidor en memoria), 17 de punta a punta (páginas 200, índice con todos los bloques, 404 de bloque inexistente, JSON de B1.1/B1.2/todos en Ok, 404 en Production y Staging, POST sin token → 400, POST con token ejecuta y guarda) y 5 unitarias (catálogo, consistencia de bloques, excepción → Fail, tiempo agotado → Fail, filtros).
- **Archivos:** `src/AppVentas.Web/Infrastructure/DevChecks/B1_2_DevHubChecks.cs`, `tests/AppVentas.Tests/Integration/AppFactory.cs`, `tests/AppVentas.Tests/Integration/B1_2_DevHubTests.cs`, `tests/AppVentas.Tests/Unit/B1_2_DevHubUnitTests.cs` (creados)
- **BD:** —
- **Por qué:** T1.2.6.
- **Cómo revertir:** borrar los archivos creados.
- **Commit:** `c69912c` ([F1/B1.2] Hub de desarrollador /dev)

### 2026-12-06 01:22 · F1 · B1.2 · — · Corrección
- **Qué:** Razor codificaba los caracteres no ASCII como entidades (`Conexi&#xF3;n`); detectado por una prueba. Se configura `WebEncoderOptions` con `UnicodeRanges.All`: acentos y "ñ" se escriben tal cual; `<`, `>`, `&` y comillas se siguen codificando.
- **Archivos:** `src/AppVentas.Web/Program.cs` (modificado)
- **BD:** —
- **Por qué:** HTML legible y más ligero en un sitio en español.
- **Cómo revertir:** quitar el `Configure<WebEncoderOptions>`.
- **Commit:** `c69912c` ([F1/B1.2] Hub de desarrollador /dev)

### 2026-12-06 01:22 · F1 · B1.2 · — · Configuración
- **Qué:** ronda de pruebas de B1.2. El `dotnet watch` del usuario bloqueaba `bin/`, así que se compiló y probó con `--artifacts-path` en una carpeta temporal (sin detenerlo). Resultados: `dotnet build` 0 advertencias / 0 errores; `dotnet test` **38/38**; arranque limpio en Development (puerto 5299): `/dev`, `/dev/bloque/B1.1`, `/dev/api/checks?bloque=B1.1` y `?bloque=B1.2` → 200, 5 checks en Ok. La instancia de `dotnet watch` en curso devolvía 500 ("Falta la cadena de conexión") tras 5 recargas en caliente con cambios de `Program.cs` y configuración; los `user-secrets` están correctos y un arranque limpio funciona → se le pide al usuario reiniciar `watch`.
- **Archivos:** —
- **BD:** —
- **Por qué:** ronda de pruebas (prompt §10.3).
- **Cómo revertir:** —
- **Commit:** `c69912c` ([F1/B1.2] Hub de desarrollador /dev)

### 2026-12-06 01:38 · F1 · B1.2 · T1.1.4–T1.1.5 · Corrección
- **Qué:** corrección de **B1.1** aprobada por el usuario. `SqlConnectionFactory` validaba la cadena en el constructor: si faltaba, cualquier página que usara la BD (incluido `/dev`) respondía 500. Ahora la valida **al abrir la conexión** (y la relee en cada apertura), así `/dev` carga y el check "Conexión a la BD" muestra Fail con el mensaje. Además, `ISqlConnectionFactory.DescribeTarget()` devuelve solo servidor y BD (nunca usuario ni contraseña; avisa si falta `Database=`), y `DatabaseHealthService` lo agrega a los mensajes de falla para diagnosticar a qué BD intenta conectarse la app.
- **Detonante:** el `dotnet watch` del usuario (terminal de VS Code) respondía 500 por falta de cadena aunque `user-secrets` la tiene; tras la corrección carga, pero conecta a una BD sin los SPs (`Could not find stored procedure 'dbo.usp_System_Ping'`), mientras que `AppVentas` sí los tiene → la cadena efectiva de esa terminal viene de otra fuente (pendiente de diagnóstico con el usuario).
- **Archivos:** `src/AppVentas.Web/Data/ISqlConnectionFactory.cs`, `src/AppVentas.Web/Services/DatabaseHealthService.cs`, `tests/AppVentas.Tests/Unit/B1_1_DataAccessUnitTests.cs`, `tests/AppVentas.Tests/Integration/TestDatabaseFixture.cs`, `tests/AppVentas.Tests/Integration/AppFactory.cs` (`Overrides` de configuración), `tests/AppVentas.Tests/Integration/B1_2_DevHubTests.cs` (modificados)
- **BD:** —
- **Por qué:** regla de oro 8 (falla de un bloque cerrado: avisar y corregir con aprobación). Bloque original: B1.1.
- **Pruebas:** `dotnet build` 0 advertencias; `dotnet test` **43/43** (nuevas: abrir sin cadena lanza al abrir, salud sin cadena no lanza, `/dev` sin cadena carga con el check en Fail, `DescribeTarget` sin credenciales / sin `Database` / sin cadena).
- **Cómo revertir:** volver a validar en el constructor y quitar `DescribeTarget`.
- **Commit:** `c69912c` ([F1/B1.2] Hub de desarrollador /dev)

### 2026-12-06 18:16 · F1 · B1.2 · — · Aviso
- **Qué:** nuevo aviso A-017. Durante la revisión de B1.2, `/dev` reportó "Conectado a db85479 (SQL Server 17.0.5065.9)": el usuario confirmó que creó la BD de MonsterASP, le aplicó el script de B1.1 y lanzó la app local con `ConnectionStrings__AppVentas` apuntando a ella en una terminal. Verificado: la cadena del hosting no está en ningún archivo del repositorio ni en `user-secrets` (que siguen apuntando a `.\SQLEXPRESS` / `AppVentas`). Marcas `⚠️ A-017` en B1.3, B1.7 y B7.1.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md` (modificados)
- **BD:** hosting `db85479`: incremental `2026-12-06_001_F1-B1.1_base_inicial` aplicado por el usuario.
- **Por qué:** los checks que escriben datos (desde B1.3) no deben correr contra el hosting y su BD queda atrasada con cada incremental nuevo.
- **Cómo revertir:** —
- **Commit:** `c69912c` ([F1/B1.2] Hub de desarrollador /dev)

### 2026-12-06 18:25 · F1 · B1.2 · T0.3.6 · Corrección
- **Qué:** causa real de la cadena del hosting: Claude Code corre **virtualizado** (app empaquetada de Windows) y su `dotnet user-secrets set` de B0.3 se escribió en `%LOCALAPPDATA%\Packages\Claude_*\LocalCache\Roaming\Microsoft\UserSecrets\…`, no en el almacén real del usuario (`%APPDATA%\Microsoft\UserSecrets\…`). El almacén real estaba vacío (de ahí el primer "Falta la cadena") y luego el usuario guardó ahí la cadena del hosting. A-017 corregido (no era una variable de entorno) y nota agregada en A-007: **solo el usuario** ejecuta `dotnet user-secrets set`. El usuario pegó en el chat la cadena del hosting con contraseña: se le recomendó cambiarla en el panel de MonsterASP; no se copia en la memoria.
- **Archivos:** `memoria/04_avisos.md` (modificado)
- **BD:** —
- **Por qué:** T0.3.6 (B0.3, bloque cerrado) y diagnóstico de B1.2.
- **Cómo revertir:** —
- **Commit:** `c69912c` ([F1/B1.2] Hub de desarrollador /dev)

### 2026-12-06 18:44 · F1 · B1.2 · T1.2.1–T1.2.6 · Memoria
- **Qué:** cierre de B1.2 confirmado por el usuario (su `/dev` muestra "Conectado a AppVentas" con la BD local): tareas marcadas ✅ y "Estado actual" actualizado (siguiente: B1.3). Commit `[F1/B1.2] Hub de desarrollador /dev` (incluye la corrección de B1.1 y los avisos A-017 y la nota de A-007) y push.
- **Archivos:** `memoria/03_pasos.md` (modificado)
- **BD:** —
- **Por qué:** confirmación del usuario (prompt §6.9).
- **Cómo revertir:** desmarcar T1.2.1–T1.2.6 y restaurar "Estado actual".
- **Commit:** `c69912c` ([F1/B1.2] Hub de desarrollador /dev)

### 2026-12-06 19:00 · F1 · B1.3 · — · Decisión
- **Qué:** decisiones de B1.3 tomadas por el usuario (todas las recomendadas):
  1. **Ruta alternativa si falla la BD → 1A:** escritor propio, sin paquetes: JSON por línea en `{Storage:RootPath}/logs/errores-AAAA-MM-DD.log`, con tope por archivo y retención (otras opciones: Serilog con paquete; solo consola).
  2. **Página de error en Development → 2A:** página 500 amigable en todos los entornos; el detalle se ve en `/dev/errores` (otra opción: página técnica de .NET en Development).
  3. **`SessionId` de analítica → 3A:** cookie propia `av_sid`, aleatoria, `HttpOnly`, de sesión (otra opción: hash diario de IP + navegador).
  4. **Columnas `Data` → 4A:** `NVARCHAR(MAX)` + `CHECK (ISJSON(Data) = 1)` (otra opción: tipo `JSON` nativo de SQL Server 2025).
  5. **Protección A-017 → 5A:** los checks que escriben datos `__dev__` se omiten con advertencia si el servidor no es local (otra opción: sin protección).
- **Archivos:** —
- **BD:** —
- **Por qué:** presentación de B1.3 (regla de oro 3).
- **Cómo revertir:** —
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-06 19:05 · F1 · B1.3 · T1.3.1 · BD
- **Qué:** tablas `logs.ErrorLogs`, `logs.EventLogs` y `logs.AnalyticsEvents` (Id `BIGINT IDENTITY`, `OccurredAt` UTC por defecto, `UserId` sin FK, `Data` con `ISJSON`, `Level` y `Channel` con `CHECK`; índices por fecha, `RequestId` y bloque/tipo, algunos filtrados) y SPs `logs.usp_ErrorLogs_Insert`, `_GetLatest` (filtros bloque/nivel/texto/RequestId, sin pila), `_GetById` (50001), `logs.usp_EventLogs_Insert`, `_GetLatest`, `logs.usp_AnalyticsEvents_Insert`, `_GetLatest` y `logs.usp_Logs_DeleteDevRows` (borra solo filas `__dev__`). Validaciones con `THROW 50002`. Decisiones internas: textos con tope por columna (se recortan en el servicio), sin IP en analítica.
  - **Corrección durante la aplicación:** `sqlcmd` deja `QUOTED_IDENTIFIER OFF` y los índices filtrados lo requieren (Msg 1934). Se agregó `SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;` al inicio del incremental y de `01`/`02` (también hace que los SPs se creen con `ON`). La primera ejecución fallida dejó `logs.ErrorLogs` vacía y sin índices en `AppVentas`: se eliminó (vacía) y se reaplicó.
- **Archivos:** `scripts_db/historial/2026-12-06_002_F1-B1.3_logs.sql` (creado); `scripts_db/01_base_de_datos.sql`, `scripts_db/02_procedimientos.sql`, `scripts_db/03_datos_iniciales.sql` (modificados: tablas, SPs y registro del incremental en el `MERGE` de `SchemaVersions`)
- **BD:** `AppVentas` (local): incremental aplicado dos veces (re-ejecutable). `AppVentas_Test`: recreada con `recrear-bd.ps1`. Ambas: 3 tablas, 8 SPs, 11 índices, 0 SPs con `QUOTED_IDENTIFIER OFF`. **Hosting (`db85479`): pendiente** (A-017).
- **Por qué:** T1.3.1; decisión 4A.
- **Cómo revertir:** `DROP PROCEDURE` de los 8 SPs y `DROP TABLE` de las 3 tablas; borrar la fila `2026-12-06_002_F1-B1.3_logs` de `dbo.SchemaVersions`; revertir los consolidados.
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-06 19:13 · F1 · B1.3 · T1.3.2 · Creación
- **Qué:** servicios de log que **nunca lanzan**:
  - `IErrorLogger` / `ErrorLogger`: BD → si falla, `FallbackLogWriter` → si falla, solo el log del framework. Siempre escribe también en `ILogger`. Completa `Path` (sin query string), `RequestId` (`TraceIdentifier`) y `UserId` (claim numérico, desde B1.5) con la petición en curso; recorta textos; bloque opcional vía `Exception.Data["AppVentas.Block"]`.
  - `FallbackLogWriter` (singleton): JSON por línea, archivo por día UTC, tope `Logs:MaxFallbackFileSizeMb` (5), borra archivos con más de `Logs:FallbackRetentionDays` (14) al cambiar de día (sin tareas programadas, A-001), lectura tolerante a líneas dañadas.
  - `IEventLogger` y `IAnalyticsTracker` (canal Web/Telegram/WhatsApp; en la web, sesión por cookie `av_sid` creada por `AnalyticsSession`). Tipos de evento en `AnalyticsEventTypes`.
  - `LogSanitizer`: recorte, ruta sin query y JSON con propiedades sensibles (`password`, `token`, `clave`, `tarjeta`, `cookie`…) como `"[oculto]"` (§1.8).
  - `LogRepository` (`ILogRepository`) con los SPs del esquema `logs`; DTOs en `LogDtos.cs`. Sección `Logs` en `appsettings.json`.
- **Archivos:** `src/AppVentas.Web/Infrastructure/Logging/LogModels.cs`, `LogsOptions.cs`, `LogSanitizer.cs`, `FallbackLogWriter.cs`, `ErrorLogger.cs`, `EventLogger.cs`, `AnalyticsTracker.cs`, `AppLoggingExtensions.cs`, `src/AppVentas.Web/Data/Repositories/LogRepository.cs`, `src/AppVentas.Web/Models/Dtos/LogDtos.cs` (creados); `src/AppVentas.Web/appsettings.json` (modificado)
- **BD:** —
- **Por qué:** T1.3.2; decisiones 1A y 3A.
- **Cómo revertir:** borrar los archivos creados y la sección `Logs`; quitar `AddAppLogging` de `Program.cs`.
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-06 19:13 · F1 · B1.3 · T1.3.3–T1.3.4 · Creación
- **Qué:** manejo global de errores en **todos los entornos** (decisión 2A):
  - `AppExceptionHandler` (`IExceptionHandler`, singleton; toma `IErrorLogger` de la petición): registra la excepción con la ruta y el endpoint **originales** (de `IExceptionHandlerPathFeature`) y deja que `UseExceptionHandler("/error/500")` muestre la página; en `/api` y `/dev/api` (o `Accept` solo JSON) responde `ProblemDetails` con `requestId`. No registra cancelaciones del cliente.
  - `UseAppErrorHandling()`: encabezado `X-Request-Id` en toda respuesta, `UseExceptionHandler` y `UseStatusCodePagesWithReExecute("/error/{0}")`.
  - `ErrorController` (`/error/{código}`, cualquier método; acceso directo responde con ese código) y `Error.cshtml` reescrita: código grande en tono frío, título y mensaje claros en español, botón "Ir al inicio"; la 500 muestra el código de referencia (`RequestId`), la 404 no. Estilo provisional en `site.css` (hasta B1.4).
  - Se quitó la acción `Error` de `HomeController` (plantilla) y `ErrorViewModel` pasó a `record` con `For(código, requestId)`.
- **Archivos:** `src/AppVentas.Web/Infrastructure/Logging/AppExceptionHandler.cs`, `src/AppVentas.Web/Controllers/ErrorController.cs` (creados); `src/AppVentas.Web/Views/Shared/Error.cshtml`, `src/AppVentas.Web/Models/ErrorViewModel.cs`, `src/AppVentas.Web/Controllers/HomeController.cs`, `src/AppVentas.Web/Program.cs`, `src/AppVentas.Web/wwwroot/css/site.css` (modificados)
- **BD:** —
- **Por qué:** T1.3.3, T1.3.4; decisión 2A.
- **Cómo revertir:** revertir esos archivos; en `Program.cs` volver a `UseExceptionHandler("/Home/Error")` solo fuera de Development.
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-06 19:13 · F1 · B1.3 · T1.3.5 · Creación
- **Qué:** visor de errores en `/dev`:
  - `GET /dev/errores` (últimos 100, filtros nivel/bloque/texto/RequestId, sección del archivo alternativo con sus últimos 20), `GET /dev/errores/{id}` (detalle con stack trace y enlace a su bloque), `POST /dev/errores/provocar` (antiforgery; lanza una excepción marcada con B1.3 para probar la 500).
  - `/dev/bloque/{id}` muestra los últimos 20 errores del bloque (si la BD falla, la página carga con un aviso). Enlace "Errores" en el layout de `/dev` y enlaces de B1.3 en `DevCatalog`.
  - `DevCheckRunner` registra en `logs.ErrorLogs` (con el bloque del check) la excepción de un check (parámetro opcional `IErrorLogger`).
- **Archivos:** `src/AppVentas.Web/Areas/Dev/Controllers/DevErrorsController.cs`, `src/AppVentas.Web/Areas/Dev/Views/DevErrors/Index.cshtml`, `src/AppVentas.Web/Areas/Dev/Views/DevErrors/Detail.cshtml`, `src/AppVentas.Web/Areas/Dev/Views/Shared/_DevErrorTable.cshtml`, `src/AppVentas.Web/Areas/Dev/Views/Shared/_DevLevelBadge.cshtml` (creados); `src/AppVentas.Web/Areas/Dev/Controllers/DevController.cs`, `src/AppVentas.Web/Areas/Dev/Views/Dev/Block.cshtml`, `src/AppVentas.Web/Areas/Dev/Views/Shared/_DevLayout.cshtml`, `src/AppVentas.Web/Areas/Dev/Views/_ViewImports.cshtml`, `src/AppVentas.Web/Infrastructure/DevChecks/DevCatalog.cs`, `src/AppVentas.Web/Infrastructure/DevChecks/DevCheckRunner.cs`, `src/AppVentas.Web/Models/ViewModels/DevViewModels.cs`, `src/AppVentas.Web/wwwroot/css/dev.css` (modificados)
- **BD:** —
- **Por qué:** T1.3.5; §1.10 (últimos 20 errores por bloque, pendiente desde B1.2).
- **Cómo revertir:** borrar los archivos creados y revertir los modificados.
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-06 19:13 · F1 · B1.3 · T1.3.6 · Creación
- **Qué:** checks y pruebas de B1.3.
  - **Checks (4):** `ErrorLogWriteReadCheck`, `EventLogCheck` (verifica que oculta `password`), `AnalyticsEventCheck` (sesión explícita: no crea la cookie a quien prueba), `FallbackLogFolderCheck` (carpeta escribible; advertencia si hay errores en archivo). Los tres primeros escriben `__dev__` y lo borran al terminar; `DevWriteGuard` (decisión 5A) los omite con advertencia si el servidor no es local (`.`, `(local)`, `localhost`, `127.0.0.1`, `::1`, `(localdb)`, el nombre del equipo; con instancia, puerto o prefijo `tcp:`).
  - **Pruebas (62 casos nuevos):** 47 unitarios (archivo alternativo: escritura, tope, retención, líneas dañadas, carpeta inválida; `ErrorLogger` con BD caída, error de negocio y ambos caídos; recorte y ruta sin query; eventos y analítica que no lanzan; cookie `av_sid`; JSON sensible; `IsLocalServer`; `ProblemDetails`; cancelación; títulos de error; runner registra excepción) y 15 de integración (SPs, filtros, validaciones 50001/50002, borrado `__dev__`; error provocado → 500 + `X-Request-Id` = `RequestId` en página, BD, visor, detalle y página de bloque; BD inexistente → 500 + archivo alternativo + visor; 404 amigable en Development y Production; `/dev` en Production → 404 amigable; checks de B1.3 en Ok; servidor remoto → checks omitidos).
  - `AppFactory` usa un `Storage:RootPath` temporal por instancia (el archivo alternativo de las pruebas no llega a `almacen/`) y lo borra al terminar; `TestDatabaseFixture.CreateLogRepository()`.
- **Archivos:** `src/AppVentas.Web/Infrastructure/DevChecks/B1_3_LoggingChecks.cs`, `src/AppVentas.Web/Infrastructure/DevChecks/DevWriteGuard.cs`, `tests/AppVentas.Tests/Unit/B1_3_LoggingUnitTests.cs`, `tests/AppVentas.Tests/Integration/B1_3_LoggingTests.cs` (creados); `src/AppVentas.Web/Infrastructure/DevChecks/DevServiceCollectionExtensions.cs`, `tests/AppVentas.Tests/Integration/AppFactory.cs`, `tests/AppVentas.Tests/Integration/TestDatabaseFixture.cs` (modificados)
- **BD:** —
- **Por qué:** T1.3.6; decisión 5A; A-017.
- **Cómo revertir:** borrar los archivos creados y revertir los modificados.
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-06 19:13 · F1 · B1.3 · — · Configuración
- **Qué:** ronda de pruebas de B1.3. El `dotnet watch` del usuario (PID 3468) bloquea `bin/`: se compiló y probó con `--artifacts-path` en una carpeta temporal. Resultados: `dotnet build` 0 advertencias / 0 errores; `dotnet test` **105/105**; arranque en Development (puerto 5299) contra `AppVentas` local: checks de B1.3 4/4 Ok y de todos los bloques 9/9 Ok; `/no-existe` → 404 amigable con `X-Request-Id`; `POST /dev/errores/provocar` → 500 amigable con su código de referencia; el visor filtrado por ese `RequestId` muestra el error y `/dev/bloque/B1.3` lo lista. Las pruebas encontraron un error real: la ruta registrada era `/error/500` en vez de la original (corregido con `IExceptionHandlerPathFeature`).
  - **Incidente:** al renombrar la clase `LoggingServiceCollectionExtensions` → `AppLoggingExtensions` (chocaba con la de Microsoft), un `sed` sobre `grep -rl` alteró 4 binarios generados (`obj/…/AppVentas.Web.dll`, `.pdb`, `refint/AppVentas.Web.dll` y `tests/…/refs/Microsoft.Extensions.Logging.dll`, todos ignorados por Git). Se borraron para que la siguiente compilación los regenere; ningún archivo fuente se afectó.
- **Archivos:** —
- **BD:** `AppVentas` (local) conserva el error provocado de la prueba manual (Id 3, bloque B1.3) a propósito, para verlo en el visor.
- **Por qué:** ronda de pruebas (prompt §10.3).
- **Cómo revertir:** —
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-06 19:13 · F1 · B1.3 · — · Aviso
- **Qué:** A-017 actualizado: la BD del hosting queda atrasada en `2026-12-06_002_F1-B1.3_logs` (tiene solo `001`). Los checks que escriben ya se protegen solos (decisión 5A).
- **Archivos:** `memoria/04_avisos.md` (modificado)
- **BD:** —
- **Por qué:** A-017 (Claude Code indica qué incrementales faltan en cada bloque con BD).
- **Cómo revertir:** quitar la nota de A-017.
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-06 19:20 · F1 · B1.3 · — · Corrección
- **Qué:** la nota de A-007 en `04_avisos.md` (escrita al cerrar B1.2) estaba dañada: la "é" de "almacén" quedó como bytes inválidos (`E3 A9`), la ruta perdió sus `\` y algunas mayúsculas ("por eso", "claude code"). El archivo dejó de ser UTF-8 válido. Se reescribió la línea con el texto registrado en la entrada del 2026-12-06 18:25.
- **Archivos:** `memoria/04_avisos.md` (modificado)
- **BD:** —
- **Por qué:** corrección de la memoria de B1.2 (bloque cerrado), detectada al actualizar A-017.
- **Cómo revertir:** —
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-06 19:51 · F1 · B1.3 · T1.3.5 · Corrección
- **Qué:** el botón "Provocar un error de prueba" respondía **400** en el navegador (reportado por el usuario). Causa: con un atributo `action` escrito a mano, el *tag helper* de formularios **no** agrega el token antiforgery, así que el POST llegaba sin token. Se agregó `asp-antiforgery="true"` al formulario. La prueba de integración no lo detectó porque tomaba el token del formulario oculto del layout; ahora toma el token **del propio formulario** (marcado con `data-provoke-form`), como el navegador. Verificado: sin la corrección, la prueba falla; con ella, pasa. `dotnet test` 105/105.
- **Archivos:** `src/AppVentas.Web/Areas/Dev/Views/DevErrors/Index.cshtml`, `tests/AppVentas.Tests/Integration/B1_3_LoggingTests.cs` (modificados)
- **BD:** —
- **Por qué:** revisión del usuario de B1.3.
- **Cómo revertir:** quitar `asp-antiforgery="true"`.
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-06 20:40 · F1 · B1.3 · T1.2.6 · Corrección
- **Qué:** corrección de **B1.2** aprobada por el usuario (opción A). El check "Endpoint JSON de checks" fallaba con el perfil `https` (`HttpRequestException` → `UntrustedRoot`): la app se llamaba a sí misma en `https://localhost:7135` y el certificado de desarrollo no es de confianza en este equipo (`dotnet dev-certs https --check --trust`: "none of them is trusted"). Salió a la luz porque desde B1.3 las excepciones de los checks quedan en el visor.
  - `DevApiEndpointCheck` usa la primera dirección **HTTP** en que escucha la app (`IServerAddressesFeature`; comodines → `localhost`); si solo hay HTTPS, usa la de la petición y, si falla el certificado, devuelve Fail con un mensaje claro (perfil con http o `dotnet dev-certs https --trust`).
  - `Program.cs`: en **Development**, `/dev/api` queda fuera de `UseHttpsRedirection` (si no, la llamada HTTP se redirigía a HTTPS). Fuera de Development todo se sigue redirigiendo.
  - Opciones descartadas: B (confiar el certificado, decisión del usuario sobre su sistema; sigue disponible) y C (aceptar el certificado de desarrollo en el código).
- **Pruebas:** 9 casos de `FindHttpAddress`; `dotnet test` **114/114**; app con `https://localhost:7299;http://localhost:5299` llamada por HTTPS: B1.2 2/2 Ok (el check usó `http://localhost:5299`), todos 9/9 Ok; `http://localhost:5299/` sigue → 307 a HTTPS; `/dev/api` por HTTP → 200; "Provocar un error de prueba" con el token del propio formulario → 500 con código de referencia.
- **Archivos:** `src/AppVentas.Web/Infrastructure/DevChecks/B1_2_DevHubChecks.cs`, `src/AppVentas.Web/Program.cs`, `tests/AppVentas.Tests/Unit/B1_2_DevHubUnitTests.cs` (modificados)
- **BD:** —
- **Por qué:** regla de oro 8 (falla de un bloque cerrado). Bloque original: B1.2.
- **Cómo revertir:** volver a usar `request.Scheme/Host` en el check y `app.UseHttpsRedirection()` sin `UseWhen`.
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-06 20:46 · F1 · B1.3 · T1.3.1–T1.3.6 · Memoria
- **Qué:** cierre de B1.3 confirmado por el usuario (tras sus pruebas con el perfil `https`): tareas marcadas ✅ y "Estado actual" actualizado (siguiente: B1.4). Commit `[F1/B1.3] Logs y manejo de errores` (incluye la corrección de B1.2 del check del endpoint, la reparación de la nota de A-007 y los hashes de B1.2 pendientes en esta memoria) y push. A-017 sigue abierto: al hosting le falta el incremental `002`.
- **Archivos:** `memoria/03_pasos.md` (modificado)
- **BD:** —
- **Por qué:** confirmación del usuario (prompt §6.9).
- **Cómo revertir:** desmarcar T1.3.1–T1.3.6 y restaurar "Estado actual".
- **Commit:** `f68bee2` ([F1/B1.3] Logs y manejo de errores)

### 2026-12-09 19:29 · F1 · B1.4 · — · Decisión
- **Qué:** presentación de B1.4 (parte que se consulta al usuario, 05_instrucciones B1.4). A petición del usuario se prepararon **tres propuestas completas** en un lienzo de diseño (privado, en Claude: https://claude.ai/artifact/XbqxMzWAXeuWx2JVrhJwq2), cada una con nombre/logotipo, estados de pedido, errores en campos y contenido inicial del `aside`, en claro y oscuro:
  - **A · Serena:** símbolo de cuadrícula frío + «AppVentas»; píldoras de fondo tenue; borde coral + ícono dentro del campo; aside «Cómo comprar en 3 pasos» + ayuda (Telegram/WhatsApp).
  - **B · Contorno:** monograma «AV» + «AppVentas / Servicios digitales»; insignias de contorno con ícono de color y línea de progreso en el ticket; resumen de errores arriba con enlaces + subrayado coral; aside con promoción vigente, «Cómo comprar» en 3 íconos y horario.
  - **C · Editorial:** «appventas.» solo tipográfico (favicon «a.»); bloques sólidos; borde coral con halo + palomita fría en campos correctos; aside de novedades + invitación a vincular bots + enlace a «Cómo comprar».
  - **Colores de estado (los tres usan la misma familia):** Pendiente de pago pizarra `#475569`/`#CBD5E1`, Comprobante recibido azul `#1D4ED8`/`#93C5FD`, Por realizar índigo `#4338CA`/`#A5B4FC`, Enviada cian `#0E7490`/`#67E8F9`, Terminada teal `#0F766E`/`#5EEAD4`, Rechazada violeta `#7E22CE`/`#D8B4FE`, Cancelada gris `#52525B`/`#D4D4D8` (claro/oscuro). Contrastes WCAG calculados: mínimo 5.15:1 (A claro), todos ≥ 4.5:1 en las tres variantes y ambos temas.
- **Archivos:** —
- **BD:** —
- **Por qué:** regla de oro 3 (diseño); 05_instrucciones §1.5 y B1.4. **Pendiente:** elección del usuario (puede combinar piezas de distintas propuestas).
- **Cómo revertir:** —
- **Commit:** —

### 2026-12-09 19:46 · F1 · B1.4 · — · Decisión
- **Qué:** el usuario eligió el diseño de B1.4 combinando propuestas (tablero «Selección final» en el lienzo https://claude.ai/artifact/XbqxMzWAXeuWx2JVrhJwq2):
  1. **Nombre y logotipo → C (Editorial):** «appventas.» en Inter 800, minúsculas, con el punto en tono frío (`--av-cold`); favicon/ícono «a.» sobre cuadro oscuro (claro) o claro (oscuro).
  2. **Estados de pedido → A (Serena):** píldora con fondo tenue, texto e ícono del mismo tono (colores y contrastes de la entrada anterior; mínimo 5.15:1).
  3. **Errores en campos → A (Serena):** borde coral (`--av-coral`) + ícono de alerta dentro del campo; mensaje debajo en texto normal con ícono coral pequeño; `aria-invalid` + `aria-describedby`.
  4. **Aside → A con piezas de B (preferencia A):** «Cómo comprar en 3 pasos» + «¿Necesitas ayuda?» (Telegram/WhatsApp, «Próximamente» hasta F6) con **horario de atención** (de B) + tarjeta **«Promoción vigente»** (de B) al final, visible solo si hay promoción (F2).
- **Archivos:** —
- **BD:** —
- **Por qué:** regla de oro 3; consulta de B1.4 (05_instrucciones).
- **Cómo revertir:** —
- **Commit:** — (se incluye en el commit de B1.4)

### 2026-12-09 19:59 · F1 · B1.4 · T1.4.1–T1.4.8 · Implementación
- **Qué:** sistema de diseño y layout con la selección del usuario (logo C, estados A, errores A, aside A + piezas de B).
  - **CSS** (orden §1.3): `tokens.css` (tokens §1.4 en claro/oscuro, colores de estado `--av-status-*`, `@font-face` de Inter variable) → `bootstrap-overrides.css` (variables `--bs-*` sin Sass, botones píldora, foco coral, campos con error en coral + ícono, sin rojo de Bootstrap; también `input-validation-error`/`field-validation-error` de jQuery) → `components.css` (prefijo `av-`: nav, aside, pie, botón secundario y de ícono, indicador de carrito, chip, control segmentado, tarjeta de elemento y destacada, insignia de estado, toast, skeleton, hoja 80 %/desde abajo, modal, estado vacío, aviso neutro; `prefers-reduced-motion`) → `site.css` (CSS por página: error e Inicio provisional).
  - **Tema:** script en línea en `_AvHead` antes de los CSS (`data-av-theme-script`, `localStorage` `av-theme`); selector Automático/Claro/Oscuro en `_ThemeMenu`; `site.js` (módulo) aplica el tema, sigue al sistema en «auto» y entre pestañas, alterna chips y expone `window.av.toast`.
  - **Layout público:** nav fija translúcida con «appventas.», menú plegable en móvil, selector de tema e indicador del carrito (`/carrito`, oculto en 0); aside por View Component (`AsideViewComponent` → `_Aside`): «Cómo comprar en 3 pasos» + ayuda (Telegram/WhatsApp «Próximamente», sin coral porque aún no son interactivos) + horario (`Site:SupportHours`, vacío = oculto) + promoción vigente (null hasta B2.6); pie sencillo; enlace «Saltar al contenido». `ViewData["HideAside"]` lo oculta (páginas de error).
  - **Favicon** `favicon.svg` «a.» con variante oscura. **Inicio provisional** en español (B2.2 hace el definitivo).
  - **/dev reestilizado:** `_DevLayout` usa el sistema de diseño y el selector de tema; insignias de checks y de nivel de error pasan a tonos fríos `.av-status` (también en `dev.js`); avisos `alert-warning/danger` → `.av-alert` neutro.
  - **/dev/diseno** (`DevDesignController`): todos los componentes en paneles forzados a claro y oscuro (`data-bs-theme` anidado), aside de ejemplo con promoción y horario, hoja y modal, tabla de 27 contrastes calculados en C#. `GET /dev/api/diseno/layout` sirve el Inicio con su layout para el check (bajo /dev/api para no depender del certificado; ver corrección B1.2 opción A).
  - **C#:** `Infrastructure/Design/DesignCatalog.cs` (7 estados con código, etiqueta, ícono y colores; pares de contraste; `Contrast.Ratio` WCAG), `SiteOptions`/`AsideViewModel`.
  - **Checks B1.4:** «Archivos CSS y fuente» (11 archivos incl. `fonts/inter/LICENSE`, y que `tokens.css` tenga los 28 colores de estado del catálogo), «Contraste de colores» (27 pares ≥ 4.5:1; el menor 4.66:1, texto secundario sobre superficie en claro), «Layout y script de tema» (script antes de los CSS, orden tokens → overrides → components, nav/aside/pie/selector/carrito presentes y CSS enlazados existentes).
  - **Pruebas:** `Unit/B1_4_DesignUnitTests.cs` (contraste, catálogo, validación del layout) e `Integration/B1_4_DesignTests.cs` (orden de CSS, layout, horario configurable, errores sin aside, archivos servidos, /dev/diseno, 404 fuera de Development, checks en Ok). Total **153/153**.
  - **Verificación en navegador** (puerto 5299): Inicio en oscuro y claro, selector persistente al recargar, /dev/diseno en ambos temas, hoja 80 % con fondo desenfocado y cierre con Esc, toast, menú móvil y aside debajo del contenido a 375 px, 404 con el estilo nuevo; los 3 checks en Ok.
  - **Decisiones internas:** sin promoción no hay tarjeta; enlaces «Servicios» y carrito apuntan a rutas futuras (dan la 404 amigable hasta B2.3/B3.2); `_Layout.cshtml.css` queda vacío (se propone borrarlo); el control segmentado se ajusta a su contenido (`fit-content`).
- **Archivos:** `wwwroot/css/{tokens,bootstrap-overrides,components,site,dev}.css`, `wwwroot/js/{site,dev}.js`, `wwwroot/favicon.svg`, `Views/Shared/{_Layout,_AvHead,_ThemeMenu,_Brand,_Aside,_AvStatus,Error}.cshtml`, `Views/Shared/_Layout.cshtml.css`, `Views/Shared/Components/Aside/Default.cshtml`, `Views/Home/Index.cshtml`, `ViewComponents/AsideViewComponent.cs`, `Infrastructure/Design/*`, `Infrastructure/DevChecks/{B1_4_DesignChecks,DevCatalog}.cs`, `Areas/Dev/Controllers/DevDesignController.cs`, `Areas/Dev/Views/{DevDesign/*,Shared/_DevLayout,Shared/_DevStatusBadge,Shared/_DevLevelBadge,Dev/Block,DevErrors/Index,_ViewImports}`, `Program.cs`, `appsettings.json` (sección `Site`), pruebas B1.4.
- **BD:** — (el contenido del aside pasa a configuración en BD en B2.2).
- **Por qué:** 05_instrucciones B1.4, §1.3–1.7; decisión del usuario del mismo día.
- **Cómo revertir:** revertir el commit de B1.4.
- **Commit:** — (al cerrar B1.4)

### 2026-12-09 20:39 · F1 · B1.4 · — · Aviso
- **Qué:** nuevo aviso **A-018 · Editor de temas** (paletas y estilos por temporada/promoción editables desde el sitio, sin tocar el CSS). Marcados B2.6 y B5.3 con ⚠️ A-018. El usuario además confirmó la revisión de B1.4; queda pendiente comprobar el cierre de la hoja con Esc (punto 4 de la lista responsiva).
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md`
- **BD:** —
- **Por qué:** petición del usuario; es un cambio de alcance (requiere su aprobación para crear tareas).
- **Cómo revertir:** —
- **Commit:** — (con B1.4)

### 2026-12-09 20:43 · F1 · B1.4 · — · Aviso
- **Qué:** **A-013 resuelto** (licencia de Inter): `wwwroot/fonts/inter/LICENSE` acompaña a la fuente y el check «Archivos CSS y fuente» lo verifica. Marcas ☑️ A-013 en T0.3.5 y B1.4.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md`
- **BD:** —
- **Por qué:** se revisaba en B1.4.
- **Cómo revertir:** —
- **Commit:** — (con B1.4)

### 2026-12-09 20:43 · F1 · B1.4 · T1.4.1–T1.4.9 · Cierre
- **Qué:** el usuario confirmó la revisión y aprobó cerrar B1.4 y borrar los restos de la plantilla:
  - borrados `Views/Home/Privacy.cshtml` (y la acción `HomeController.Privacy`) y `Views/Shared/_Layout.cshtml.css` (sin reglas desde B1.4); se quitó del layout el enlace a `AppVentas.Web.styles.css`, que ya no se genera.
  - Pruebas: **153/153**; checks B1.4: 3/3 en Ok.
  - Pendiente menor: el usuario no pudo comprobar el cierre de la hoja con Esc (Claude lo verificó en el navegador; Esc responde solo con el foco dentro de la hoja). Se revisará con la hoja real en B2.5.
- **Archivos:** los anteriores + `memoria/03_pasos.md` (T1.4.1–T1.4.9 ✅, Estado actual → B1.5).
- **BD:** —
- **Por qué:** protocolo de cierre de bloque.
- **Cómo revertir:** revertir el commit de B1.4.
- **Commit:** `dc221db` `[F1/B1.4] Sistema de diseño y layout`

### 2026-12-09 20:54 · F1 · B1.5 · — · Decisión
- **Qué:** decisiones del usuario para B1.5 (todas A):
  1. `/dev` exige sesión y `Dev.Access` siempre (también en Development); fuera de Development además `Dev:EnabledInProduction`.
  2. `/dev/api` acepta la clave `X-Dev-Key` (= `Dev:ApiKey` en user-secrets); sin clave configurada, solo con sesión.
  3. Inicio de sesión con **teléfono** + contraseña (10 dígitos → `+52…`, E.164).
  4. Sesión de administración de **8 h deslizantes**, sin «Recordarme».
  5. Contraseñas: **mínimo 10 caracteres**, sin reglas de símbolos, rechazando las más comunes (NIST).
  6. Usuario inicial creado **al arrancar** si no hay usuarios y existen `Seed:AdminPhone`/`Seed:AdminPassword`; roles Administrador y Desarrollador; cambio de contraseña obligatorio.
  7. Revalidación de la sesión **cada 5 minutos** (contraseña/desactivación/bloqueo → cierra; permisos → se actualizan).
- **Decisiones internas:** mismo mensaje para teléfono inexistente y contraseña errónea (sin enumeración, con verificación de un hash ficticio); límite por IP en el inicio de sesión con el limitador de .NET; checks que se llaman a sí mismos reenvían la cookie/clave de la petición en curso.
- **Archivos:** —
- **BD:** —
- **Por qué:** regla de oro 3 (seguridad y flujos).
- **Cómo revertir:** —
- **Commit:** — (con B1.5)

### 2026-12-15 13:17 · F1 · B1.5 · T1.5.1–T1.5.8 · Implementación
- **Qué:** autenticación, roles y permisos según las decisiones 1A–7A.
  - **BD:** esquema `auth` (Users, Roles, Permissions, RolePermissions, UserRoles) y 12 SPs; 12 permisos base; roles Desarrollador (todos), Administrador (todos menos `Dev.Access`, solo si aún no tiene permisos: re-ejecutar no devuelve lo que se le quite en B5.2) y Cliente.
  - **Cuentas:** `AccountService` (PBKDF2 de `PasswordHasher<T>`, verificación con hash ficticio si el teléfono no existe, bloqueo 5 intentos/15 min en un SP atómico, rehash automático), `PhoneNumber` (E.164, +52), `PasswordPolicy` (mínimo 10, lista de comunes en español/inglés, ni el propio teléfono).
  - **Sesión:** cookie `av_auth` (HttpOnly, SameSite Lax, Secure fuera de Development, 8 h deslizantes, de sesión). `SessionValidator` revalida cada 5 min: SecurityStamp distinto o usuario inactivo → cierra; si no, recarga permisos. Interno: el bloqueo por intentos **no** cierra sesiones abiertas (evita que un tercero las tumbe a propósito) y una caída de la BD no expulsa a nadie.
  - **Permisos:** `[HasPermission]` con política dinámica `perm:Código`; constantes en `Permissions`. En `/dev/api` y `/api`: 401/403 sin redirección; en páginas, 403 amigable.
  - **Rutas:** `/admin/entrar`, `/admin/salir` (POST), `/admin/contrasena`; con cambio obligatorio, `/dev` y `/admin` llevan a cambiar la contraseña. Botón «Salir» en ambas barras; toast tras redirección (`TempData["av-toast"]`).
  - **/dev:** `UseDevGate` (404 fuera de Development antes de pedir sesión) + `[HasPermission(Dev.Access)]` en los 4 controladores. Clave `X-Dev-Key` solo para `/dev/api`, comparación en tiempo constante.
  - **Checks que se llaman a sí mismos** (B1.2, B1.4): `DevSelfAuthForwardingHandler` reenvía cookie/clave de quien los ejecuta (cambio solo en el registro DI; la lógica de los checks cerrados no cambió).
  - **Usuario inicial:** `InitialAdminSeeder` (servicio en segundo plano; nunca detiene la app).
  - **Límite:** 10 intentos de inicio de sesión por minuto por IP (429 con página amigable).
  - **Eventos:** `Auth.LoginSucceeded/LoginFailed/LockedOut/Logout/PasswordChanged/SessionRevoked/InitialAdminCreated` (teléfono enmascarado, nunca contraseñas; los de usuarios `__dev__` con prefijo `__dev__`).
  - **Checks B1.5:** contraseñas y teléfonos, catálogo de permisos, inicio de sesión y bloqueo (usuario `__dev__` temporal), `/dev` protegido.
  - **Pruebas:** las de B1.2–B1.4 que entran a `/dev` usan `AppFactory.CreateDevClientAsync()` (usuario `__dev__` propio, entra por el formulario real); las que simulan la BD caída usan una cookie firmada por la app (`CreateSignedInClient`), porque sin BD no se puede iniciar sesión. **212/212**. Corrección durante el bloque: las opciones `Auth:*` se leen al usarse (antes se leían al registrar y no veían la configuración de pruebas).
  - **Navegador** (app contra AppVentas_Test con un usuario inicial de prueba, BD recreada después): redirección a entrar, error genérico, cambio obligatorio, contraseña común rechazada, toast, salir, móvil; checks: **16/16 Ok**.
- **Archivos:** `scripts_db/historial/2026-12-09_003_F1-B1.5_auth.sql`, consolidados 01–03, `Infrastructure/Auth/*` (11 archivos nuevos), `Data/Repositories/AuthRepository.cs`, `Models/Dtos/AuthDtos.cs`, `Models/ViewModels/AccountViewModels.cs`, `Controllers/AccountController.cs`, `Views/Account/*`, `Views/Shared/_AccountNav.cshtml`, layouts, `site.css`, `site.js`, `ErrorViewModel.cs` (429), `Program.cs`, `DevAccessFilter.cs`, controladores de `/dev`, `DevServiceCollectionExtensions.cs`, `DevSelfAuthForwardingHandler.cs`, `B1_5_AuthChecks.cs`, `DevCatalog.cs`, pruebas (`AppFactory`, B1.2–B1.4, nuevas B1.5), `appsettings.Test.json`. Borrado `Infrastructure/Auth/.gitkeep` (la carpeta ya tiene archivos).
- **BD:** incremental `2026-12-09_003_F1-B1.5_auth` aplicado en AppVentas y AppVentas_Test; verificado con `recrear-bd.ps1`.
- **Por qué:** B1.5 del plan; resuelve A-004 al cerrar.
- **Cómo revertir:** revertir el commit de B1.5; en BD, borrar el esquema `auth` y la fila 003 de `dbo.SchemaVersions`.
- **Commit:** `[F1/B1.6] Área de administración (base)`

### 2026-12-15 14:29 · F1 · B1.5 · T1.5.1–T1.5.8 · Cierre
- **Qué:** el usuario aprobó cerrar B1.5 (aprobación que incluye el borrado de `Infrastructure/Auth/.gitkeep`). Aviso **A-004** resuelto y movido a «Avisos resueltos».
- **Archivos:** `memoria/03_pasos.md` (T1.5.1–T1.5.8 ✅, ☑️ A-004 en B1.2 y T1.5.6, Estado actual → B1.6), `memoria/04_avisos.md`.
- **BD:** — (la BD del hosting sigue sin los incrementales 002 y 003; se aplican al publicar).
- **Por qué:** protocolo de cierre de bloque.
- **Cómo revertir:** revertir el commit de B1.5.
- **Commit:** `[F1/B1.5] Autenticación, roles y permisos`

### 2026-12-15 14:39 · F1 · B1.6 · — · Corrección
- **Qué:** en `04_avisos.md`, A-013 (resuelto) estaba en «Avisos abiertos» y A-018 (abierto) en «Avisos resueltos» desde B1.4. Se movieron a su sección. Sin cambios de contenido.
- **Archivos:** `memoria/04_avisos.md`
- **BD:** —
- **Por qué:** coherencia de la memoria (detectado al leer los avisos de B1.6).
- **Cómo revertir:** —
- **Commit:** `[F1/B1.6] Área de administración (base)`

### 2026-12-15 14:39 · F1 · B1.6 · — · Decisión
- **Qué:** decisiones del usuario para B1.6 (todas A):
  1. Área en `/admin` (junto a `/admin/entrar`).
  2. Barra lateral colapsable a íconos en escritorio (se recuerda en el navegador); panel deslizable con fondo desenfocado en móvil.
  3. Módulos futuros visibles solo con su permiso, atenuados con «Próximamente»; el panel muestra una tarjeta vacía por módulo («Disponible en F#»).
  4. Tras iniciar sesión: `/admin` con `Admin.Access`; si solo tiene `Dev.Access`, `/dev`; si no, el inicio.
  5. Enlaces cruzados: «Desarrollador» en la barra lateral (con `Dev.Access`) y «Administración» en `/dev` (con `Admin.Access`).
  6. Diseño con el sistema de B1.4 (superficies neutras, íconos fríos, indicador coral en el elemento activo).
  7. Menú definido en código (sin cambios en BD).
- **Archivos:** —
- **BD:** —
- **Por qué:** regla de oro 3 (arquitectura, diseño y flujos).
- **Cómo revertir:** —
- **Commit:** `[F1/B1.6] Área de administración (base)`

### 2026-12-15 14:46 · F1 · B1.6 · T1.6.1–T1.6.3 · Implementación
- **Qué:** área `/admin` según las decisiones 1A–7A.
  - **Menú en código** (`Infrastructure/Admin/AdminMenu.cs`): Panel, Catálogo (F2), Pedidos (F3), Usuarios, Roles, Configuración, Logs, Estadísticas (F5) y Desarrollador (grupo Herramientas, enlaza a `/dev`). `AdminMenu.For(usuario)` filtra por permisos; sin `Admin.Access`, vacío. Al construir un módulo basta con ponerle su Url.
  - **Controladores:** `AdminControllerBase` (`[Area("Admin")]` + `[HasPermission(Admin.Access)]`) y `AdminHomeController` (`/admin`, panel provisional con una tarjeta por módulo pendiente).
  - **Layout** `_AdminLayout`: barra lateral de 288 px que se contrae a íconos (72 px) en escritorio y se recuerda en `localStorage "av-sidebar"`. El script en línea de `_AvHead` (B1.4) ahora también aplica ese estado antes de pintar, para que no parpadee. En móvil y tableta (< 992 px) es un panel deslizable con fondo desenfocado: Esc, el fondo o un enlace lo cierran, el foco queda atrapado mientras está abierto y vuelve al botón al cerrar. Encabezado con título, «Ir al sitio», tema, teléfono enmascarado y Salir.
  - **Estilos y script:** `wwwroot/css/admin.css` y `wwwroot/js/admin.js`. Coral solo en el indicador del activo y en hover/focus.
  - **Tras iniciar sesión** (4A): `/admin` con `Admin.Access`; `/dev` con solo `Dev.Access`; si no, el inicio. Se ajustaron 3 asserts de las pruebas de B1.5 que esperaban `/dev`, y `AppFactory.CreateDevClientAsync` ahora acepta cualquier destino distinto de `/admin/entrar`.
  - **Enlace cruzado:** «Administración» en la barra de `/dev` (con `Admin.Access`).
  - **Checks B1.6:**
    - «Menú según permisos»: permisos existentes, claves únicas, fase en los pendientes y filtrado.
    - «/admin protegido»: revisa los endpoints registrados del área y evalúa la política para un usuario sin sesión, un Cliente y un Administrador. No usa HTTP, así que no depende de HTTPS.
  - **Ajustes tras revisarlo en el navegador:** la barra pasó de 248 a 288 px, el texto del menú bajó a 15 px y «Roles y permisos» quedó como «Roles» en el menú, para que «Próximamente» no se corte.
  - **Pruebas:** unitarias B1.6 (5) e integración B1.6 (6). Total **223/223**.
  - **Navegador:** claro, oscuro, contraer y recargar, móvil (abrir y Esc), enlace desde `/dev` y toast tras el cambio de contraseña.
- **Archivos:** `Infrastructure/Admin/AdminMenu.cs`, `Areas/Admin/**`, `wwwroot/css/admin.css`, `wwwroot/js/admin.js`, `Views/Shared/_AvHead.cshtml`, `Areas/Dev/Views/Shared/_DevLayout.cshtml`, `Controllers/AccountController.cs`, `Infrastructure/DevChecks/B1_6_AdminChecks.cs`, `DevCatalog.cs`, pruebas (`AppFactory`, `B1_5_AuthTests`, nuevas B1.6).
- **BD:** —
- **Por qué:** B1.6 del plan.
- **Cómo revertir:** revertir el commit de B1.6.
- **Commit:** `[F1/B1.6] Área de administración (base)`

### 2026-12-15 15:55 · F1 · B1.5 (en B1.6) · T1.5.x · Corrección
- **Qué:** con la app escuchando en HTTP y HTTPS, el check B1.5 «/dev protegido» fallaba (`/dev/api → 307`, `/dev → 307`). Aprobado por el usuario (regla 8).
  - **Fallo real:** un 401 de `/dev/api` se re-ejecutaba como `/error/401` (B1.3); esa ruta sí se redirige a HTTPS y el cliente recibía `307 → https://…/error/401`. Ahora `/dev/api` y `/api` desactivan las páginas de estado: 401/403/404/429 salen tal cual, sin HTML ni redirección (`UseAppErrorHandling`).
  - **Fallo del check:** pedía `/dev` por HTTP, que se redirige a HTTPS con razón. La parte de páginas ahora revisa los endpoints del área Dev (todas con `perm:Dev.Access`, ninguna anónima, la política niega sin sesión), igual que «/admin protegido». La llamada HTTP a `/dev/api` sin sesión (espera 401) se mantiene.
  - **Pruebas:** `DevApi_SinSesion_ConHttps_Responde401SinRedirigir` y `ChecksB15_TodosEnOk` también con HTTPS activo. Total **225/225**.
  - **Verificado** con la app en `http://localhost:5299` + `https://localhost:5300`: `/dev/api` sin sesión → 401 sin `Location`; `/dev` → 307 a HTTPS → 302 a `/admin/entrar`; 18/18 checks en Correcto.
- **Archivos:** `Infrastructure/Logging/AppLoggingExtensions.cs`, `Infrastructure/Auth/SessionValidator.cs` (comentario), `Infrastructure/DevChecks/B1_5_AuthChecks.cs`, `tests/.../B1_5_AuthTests.cs`.
- **BD:** —
- **Por qué:** interacción B1.3 × B1.5 encontrada al verificar B1.6 con HTTPS.
- **Cómo revertir:** quitar el middleware tras `UseStatusCodePagesWithReExecute` y restaurar la versión HTTP del check.
- **Commit:** `[F1/B1.6] Área de administración (base)`

### 2026-12-15 16:05 · F1 · B1.6 · T1.6.1–T1.6.3 · Cierre
- **Qué:** el usuario confirmó B1.6 («Sí, cierra B1.6»). Pasos T1.6.1–T1.6.3 ✅; Estado actual → último cerrado B1.6, siguiente B1.7 (opcional) o B2.1. Incluye la corrección de B1.5 con HTTPS. Pruebas 225/225; checks 18/18.
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** protocolo de cierre de bloque.
- **Cómo revertir:** revertir el commit de B1.6.
- **Commit:** `[F1/B1.6] Área de administración (base)`

### 2026-12-15 16:15 · F1 · B1.7 · — · Decisión
- **Qué:** el usuario decidió omitir la publicación de prueba B1.7 y pasar a F2 · B2.1. B1.7 queda marcado ⏭️ en Pasos; sus avisos (A-001, A-002, A-003, A-010, A-017) siguen abiertos para F7. La BD del hosting sigue sin los incrementales 002 y 003.
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** decisión del usuario («Pasar a B2.1»).
- **Cómo revertir:** retomar B1.7 antes de F7.
- **Commit:** `[F2/B2.1] Modelo del catálogo`

### 2026-12-15 16:30 · F2 · B2.1 · T2.1.1 · Decisión
- **Qué:** decisiones del modelo del catálogo (respuestas del usuario):
  1. **A** — atributos con varios valores: una fila por valor en `ItemAttributeValues`.
  2. **A** — «Colecciones»: indicador `IsCollection` en el elemento.
  3. **A** — «Popular»: contador de pedidos en el elemento (F3 lo incrementa); antes, destacados y nombre.
  4. **A con condición** — búsqueda por nombre y atributos sin distinguir acentos ni mayúsculas; **si MonsterASP tiene Full-Text, se usa Full-Text**. Verificado: el SQL Server Express local **no** tiene Full-Text instalado (`FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') = 0`); falta confirmar el hosting.
  5. **B** — reducir y crear miniaturas al subir (requiere aprobar un paquete de imágenes).
  6. **A** — sin imágenes demo: marcador con degradado frío e iniciales.
  7. **A por defecto con B configurable** — precio obligatorio por defecto; por elemento se puede elegir «Consultar precio».
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** regla de oro 3 (modelo de datos, librerías, flujos).
- **Cómo revertir:** —
- **Commit:** `[F2/B2.1] Modelo del catálogo`

### 2026-12-15 16:45 · F2 · B2.1 · T2.1.1 · Decisión
- **Qué:** puntos abiertos de B2.1 resueltos por el usuario:
  - **Full-Text:** MonsterASP **no** lo tiene (confirmado por el usuario). La búsqueda es solo por nombre y atributos con intercalación sin acentos ni mayúsculas (`Latin1_General_100_CI_AI`). Sin doble camino.
  - **Imágenes (5B):** se aprueba el paquete **SkiaSharp** (MIT). Al subir: validar por contenido (JPG/PNG/WebP, ≤ 2 MB), corregir orientación, convertir a WebP en 480 px (tarjeta) y 1200 px (detalle) sin agrandar; el original no se guarda.
  - **«Consultar precio» (7):** el elemento sin precio muestra «Consultar precio» y **no** se agrega al carrito; su botón será «Preguntar» («Disponible pronto» hasta F6).
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** regla de oro 3 y 7 (paquete nuevo aprobado).
- **Cómo revertir:** —
- **Commit:** `[F2/B2.1] Modelo del catálogo`

### 2026-12-15 17:40 · F2 · B2.1 · T2.1.2–T2.1.6 · Implementación
- **Qué:** modelo del catálogo según las decisiones 1–7.
  - **BD** (`2026-12-15_004_F2-B2.1_catalogo.sql`): tablas `catalog.Categories`, `CategoryAttributes`, `Items`, `ItemAttributeValues`, `ActionTypes`, `CategoryActions` con índices, FKs, CHECKs (slugs, entrega, grid, precio/«Consultar precio») y auditoría. 17 SPs:
    - lectura: tipos de acción, categorías con conteo, atributos, valores de un atributo con conteo, botones, `usp_Items_GetPaged` (OFFSET/FETCH; orden Name/Newest/Popular con desempate por Id; búsqueda sin acentos ni mayúsculas en nombre, descripción corta y atributos con comodines escapados; filtros JSON con OR dentro de una clave y AND entre claves; solo colecciones/destacados; `TotalCount`), recomendados, detalle por slug/Id y valores de atributos;
    - escritura: guardar categoría/atributo/botón/elemento (este con sus valores en una transacción), imagen de categoría/elemento (devuelve la anterior), activar/desactivar y `usp_Catalog_DeleteDev` (solo slugs `dev-`, para checks y pruebas).
    - Datos iniciales: los 9 tipos de acción (`MERGE`).
  - **Demo** (`04_datos_demo.sql`, solo local/pruebas, A-011): 4 categorías × 48 elementos ficticios, atributos y botones (Promociones y Arma tu paquete apagados hasta B2.6); re-ejecutable.
  - **Código:** `CatalogRepository`; `CatalogService` (validación, slugs automáticos, configuración de botones por tipo con `ActionConfig`, caché en memoria con versión que se invalida al guardar, eventos `Catalog.*` en `logs.EventLogs`); `CatalogImageService` con **SkiaSharp 4.159.0** (validación por contenido, ≤ 2 MB y ≤ 12 MP, decodificación reducida, orientación EXIF, WebP 480/1200 sin agrandar, original no guardado; archivos en `almacen/catalogo/`); `MediaController` (`/media/catalogo/…`, caché `immutable` de 30 días); sección `Catalog` en `appsettings.json`.
  - **Checks B2.1 (6):** conteo por categoría, paginado, búsqueda, filtros por tipo de acción (29 botones demo), imágenes WebP (en memoria), guardar en el catálogo (categoría `dev-` temporal, protegido por `DevWriteGuard`).
  - **Pruebas:** unitarias B2.1 (slugs, configuración por tipo, imágenes) e integración B2.1 (cada SP, servicio, imagen servida y checks). Total **278/278**. Con la app real (HTTP + HTTPS): 24/24 checks en Correcto.
  - **Corrección durante el bloque:** la decodificación reducida de JPEG podía quedar por debajo de 1200 px (1125); ahora elige la escala más chica que no baje del ancho pedido.
  - **No verificado:** orientación EXIF con una foto real de teléfono (se probará al subir imágenes en B2.7).
- **Archivos:** `scripts_db/historial/2026-12-15_004_F2-B2.1_catalogo.sql`, `scripts_db/01`–`04`, `Models/Dtos/CatalogDtos.cs`, `Data/Repositories/CatalogRepository.cs`, `Infrastructure/Catalog/*`, `Controllers/MediaController.cs`, `Infrastructure/DevChecks/B2_1_CatalogChecks.cs`, `DevCatalog.cs`, `Program.cs`, `appsettings.json`, `AppVentas.Web.csproj` (SkiaSharp), pruebas B2.1.
- **BD:** incremental 004 aplicado a `AppVentas` y `AppVentas_Test`; demo aplicado a ambas; consolidados verificados con `recrear-bd.ps1` (objetos de `catalog` idénticos al incremental). Hosting: pendiente (sin 002–004).
- **Por qué:** B2.1 del plan.
- **Cómo revertir:** revertir el commit; en la BD, borrar el esquema `catalog` (tablas y SPs) y la fila 004 de `dbo.SchemaVersions`.
- **Commit:** `[F2/B2.1] Modelo del catálogo`

### 2026-12-15 17:45 · F2 · B2.1 · — · Aviso
- **Qué:** nuevo **A-019**: NU1903 en `Microsoft.Bcl.Cryptography` 10.0.15, dependencia de `Microsoft.Data.SqlClient` 8.0.0 (no de SkiaSharp). Requiere aprobar un cambio de paquete.
- **Archivos:** `memoria/04_avisos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** advertencia de seguridad de `dotnet build`.
- **Cómo revertir:** —
- **Commit:** `[F2/B2.1] Modelo del catálogo`

### 2026-12-15 17:55 · F2 · B2.1 · T2.1.1–T2.1.6 · Cierre
- **Qué:** el usuario confirmó B2.1 («Sí, cierra B2.1»). Pasos T2.1.1–T2.1.6 ✅; Estado actual → último cerrado B2.1, siguiente B2.2. Pruebas 278/278; checks 24/24. A-019 sigue abierto (cambio de paquete pendiente de aprobación).
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** protocolo de cierre de bloque.
- **Cómo revertir:** revertir el commit de B2.1.
- **Commit:** `[F2/B2.1] Modelo del catálogo`

### 2026-12-15 18:10 · F2 · B2.2 · T2.2.1–T2.2.6 · Decisión
- **Qué:** decisiones de B2.2 (el usuario eligió A en todas):
  1. **A** — textos configurables en `dbo.SiteSettings` (clave/valor tipado, caché, semilla); el editor llega en B5.3.
  2. **A** — estantes con los destacados de cada categoría, por más pedidos y nombre, máximo 10; sin destacados no hay estante.
  3. **A** — tarjeta: imagen o marcador (degradado frío + iniciales), nombre, precio o «Consultar precio» y etiqueta de colección; toda la tarjeta es enlace.
  4. **A** — direcciones definitivas (`/servicios`, `/servicios/{categoria}`, `/servicios/{categoria}/{elemento}`) con página «En construcción» hasta B2.3–B2.5.
  5. **A** — analítica: `PageView` del inicio en el servidor + clics en tarjetas y «Ver todo» por un punto de entrada que solo acepta esos tipos, sin IP.
  6. **A** — encabezado de estante: nombre de la categoría y «Ver todo».
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** regla de oro 3.
- **Cómo revertir:** —
- **Commit:** — (con B2.2)

### 2026-12-15 19:10 · F2 · B2.2 · T2.2.1–T2.2.6 · Implementación
- **Qué:** Inicio definitivo según las decisiones 1A–6A.
  - **BD** (`2026-12-15_005_F2-B2.2_configuracion.sql`): `dbo.SiteSettings` (clave/valor tipado Text/Int/Bool/Json con CHECK de JSON), `usp_SiteSettings_GetAll`, `usp_SiteSettings_SetValue` (valida el tipo: 50001/50002) y semilla de 8 ajustes (Inicio y aside) que nunca pisa valores editados.
  - **Configuración:** `SiteSettingsService` con caché de 5 min (se invalida al guardar; registra `Settings.Changed`); si la BD falla, el sitio usa los textos por defecto. Se retiró `SiteOptions`/`Site:SupportHours` de `appsettings.json`: el horario vive en `Aside.SupportHours`.
  - **Aside:** título, pasos (JSON) y horario desde la configuración; respaldo con los textos de B1.4 si el JSON no es válido.
  - **Inicio:** `HomePageService` (principal + un estante por categoría con destacados, por pedidos y nombre, máximo `Home.ShelfMaxItems`), `GetFeaturedAsync` con caché en el catálogo y una consulta menos en el listado sin filtros. Tarjeta reutilizable `_ItemCard` (imagen 480/1200 o marcador frío con iniciales, precio en MXN o «Consultar precio», etiqueta «Colección»). Estantes con desplazamiento táctil y ajuste por tarjeta; flechas solo con puntero fino (se desactivan en los extremos); en móvil se ven dos tarjetas y el borde de la tercera.
  - **Animaciones:** el principal aparece al cargar (sin ocultarse antes de pintar); los estantes que aún no se ven aparecen una vez al entrar en pantalla; con «reducir movimiento», solo opacidad.
  - **`/servicios/**`:** `ServicesController` con las 3 direcciones definitivas y la página «En construcción» (`noindex`, sin aside); slug inválido → 404.
  - **Analítica:** `PageView` del Inicio en el servidor; `POST /api/analitica` (solo `ShelfItemClick` y `ShelfViewAll` con slugs válidos, cuerpo ≤ 1 KB, 60/min por IP, sin IP guardada) y envío con `sendBeacon` desde `site.js`.
  - **Checks B2.2 (4):** configuración del sitio, estantes del Inicio, direcciones de Servicios (por metadatos, sin HTTP) y validación de la analítica de clics (en memoria, sin escribir).
  - **Ajuste a B1.4 provocado por este bloque:** la sonda `/dev/api/diseno/layout` renderizaba el Inicio sin modelo (500); ahora usa `HomePageService`. La prueba del horario del aside ahora lo configura en la BD.
  - **Pruebas:** unitarias B2.2 (16) e integración B2.2 (13). Total **311/311**. Con la app real: 28/28 checks.
  - **Navegador:** escritorio 1280 en oscuro (estantes, flechas), móvil 375 en claro (dos tarjetas + borde, sin flechas), clic en tarjeta → «En construcción» y evento `ShelfItemClick` guardado.
- **Archivos:** `scripts_db/historial/2026-12-15_005_…`, `scripts_db/01`–`03`, `Data/Repositories/SiteSettingsRepository.cs`, `Models/Dtos/SiteSettingDto.cs`, `Infrastructure/Settings/*`, `Infrastructure/Design/SiteOptions.cs`, `ViewComponents/AsideViewComponent.cs`, `Views/Shared/_Aside.cshtml`, `Views/Shared/_ItemCard.cshtml`, `Views/Home/Index.cshtml`, `Views/Services/UnderConstruction.cshtml`, `Controllers/HomeController.cs`, `Controllers/ServicesController.cs`, `Controllers/Api/AnalyticsController.cs`, `Services/HomePageService.cs`, `Infrastructure/Catalog/ItemCard.cs`, `CatalogService.cs`, `Infrastructure/Logging/LogModels.cs`, `Infrastructure/DevChecks/B2_2_HomeChecks.cs`, `DevCatalog.cs`, `Areas/Dev/Controllers/DevDesignController.cs`, `wwwroot/css/site.css`, `wwwroot/js/site.js`, `Program.cs`, `appsettings.json`, pruebas.
- **BD:** incremental 005 aplicado a `AppVentas` y `AppVentas_Test`; consolidados verificados con `recrear-bd.ps1`. Hosting: pendiente (sin 002–005).
- **Por qué:** B2.2 del plan.
- **Cómo revertir:** revertir el commit; en la BD, borrar `dbo.SiteSettings`, sus 2 SPs y la fila 005 de `dbo.SchemaVersions`.
- **Commit:** `[F2/B2.2] Inicio`

### 2026-12-15 19:30 · F2 · B2.2 · Cierre
- **Qué:** el usuario confirmó el cierre de B2.2. Pasos T2.2.1–T2.2.6 marcados ✅; siguiente bloque: B2.3.
- **Pendiente:** la revisión manual en 360/390/768/1024/1920, horizontal, teclado y «reducir movimiento» quedó a cargo del usuario; si algo falla se corrige con aprobación. Base del hosting sin los incrementales 002–005; A-019 abierto.
- **Commit:** `[F2/B2.2] Inicio`

### 2026-12-15 19:45 · F2 · B2.3 · T2.3.1–T2.3.3 · Decisión
- **Qué:** decisiones de B2.3:
  1. **A** — título e introducción de Servicios en `dbo.SiteSettings` (`Services.Title`, `Services.Description`).
  2. **A** — categoría sin imagen: mismo marcador que los elementos (degradado frío + iniciales); sin cambios al modelo.
  3. **A** — tarjeta: imagen 16:9, nombre, descripción (2 líneas) y número de servicios; toda la tarjeta es enlace, hover de elevación y zoom suave.
  4. **B** — categoría activa sin elementos activos: se muestra apagada con «Próximamente» y sin enlace.
  5. **A** — con aside; 1/2/3 columnas; orden por `SortOrder` y nombre; animación de entrada de B2.2.
  6. **A** — `/servicios/{categoria}`: si existe y está activa, «En construcción» con su nombre; si no, 404.
  7. **A** — analítica: `PageView {page:"services"}` en el servidor + `CategoryClick {category}` en `/api/analitica`.
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** regla de oro 3.
- **Cómo revertir:** —
- **Commit:** — (con B2.3)

### 2026-12-15 20:30 · F2 · B2.3 · T2.3.1–T2.3.3 · Implementación
- **Qué:** página Servicios según las decisiones 1A, 2A, 3A, 4B, 5A, 6A, 7A.
  - **BD** (`2026-12-15_006_F2-B2.3_servicios.sql`): semilla de `Services.Title` y `Services.Description` en `dbo.SiteSettings` (no pisa valores editados).
  - **`/servicios`:** `ServicesPageService` (textos de configuración + categorías activas por `SortOrder` y nombre); tarjeta `_CategoryCard` (imagen 16:9 o marcador frío con iniciales, nombre, descripción en 2 líneas, «N servicios»; hover de elevación y zoom suave). Sin elementos activos: tarjeta apagada con «Próximamente» y sin enlace. Si el catálogo no responde, aviso amable en lugar de error.
  - **Cuadrícula:** columnas según el ancho disponible (mínimo 280 px): 1 en móvil, 2 en tableta y escritorio con aside, 3 en pantallas amplias. Detalle interno: se cambió de cortes fijos 576/1200 a `auto-fill` porque a 1280 px, con el aside, 3 columnas recortaban la descripción.
  - **`/servicios/{categoria}`:** consulta la categoría activa: existe → «En construcción» con su nombre (B2.4); no existe → 404; catálogo sin respuesta → 503. `/servicios/{categoria}/{elemento}` también exige categoría válida.
  - **Analítica:** `PageView {page:"services"}` en el servidor; `CategoryClick {category}` agregado a la lista de `/api/analitica`.
  - **Checks B2.3 (2):** página Servicios (orden, conjunto y disponibilidad contra la BD sin caché) y direcciones de categoría (cada activa se resuelve, una inexistente no; acepta `CategoryClick`).
  - **Ajuste a B2.2 provocado por este bloque:** la prueba «En construcción» ya no incluye `/servicios` (ahora es la página real).
  - **Pruebas:** unitarias B2.3 (7) e integración B2.3 (9). Total **326/326**. App real: 30/30 checks.
  - **Navegador:** 1280 claro (2 columnas con aside), 1920 oscuro (3 columnas), 375 claro (1 columna); clic en Música → «En construcción» de Música y `CategoryClick` guardado.
- **Archivos:** `scripts_db/historial/2026-12-15_006_…`, `scripts_db/03_datos_iniciales.sql`, `Infrastructure/Settings/SiteSettingsService.cs`, `SettingsServiceCollectionExtensions.cs`, `Infrastructure/Catalog/CategoryCard.cs`, `Models/ViewModels/HomeViewModels.cs`, `Services/ServicesPageService.cs`, `Controllers/ServicesController.cs`, `Controllers/Api/AnalyticsController.cs`, `Infrastructure/Logging/LogModels.cs`, `Views/Services/Index.cshtml`, `Views/Shared/_CategoryCard.cshtml`, `wwwroot/css/site.css`, `Infrastructure/DevChecks/B2_3_ServicesChecks.cs`, `DevCatalog.cs`, pruebas.
- **BD:** incremental 006 aplicado a `AppVentas` y `AppVentas_Test`; consolidado 03 verificado con `recrear-bd.ps1` (10 ajustes, 6 versiones). Hosting: pendiente (sin 002–006).
- **Por qué:** B2.3 del plan.
- **Cómo revertir:** revertir el commit; en la BD, borrar las 2 claves `Services.*` y la fila 006 de `dbo.SchemaVersions`.
- **Commit:** `[F2/B2.3] Servicios`

### 2026-12-15 20:45 · F2 · B2.3 · Cierre
- **Qué:** el usuario confirmó el cierre de B2.3. Pasos T2.3.1–T2.3.3 marcados ✅; siguiente bloque: B2.4.
- **Pendiente:** revisión manual en 360/768/1024, teclado y «reducir movimiento» a cargo del usuario; la tarjeta «Próximamente» solo se comprobó en pruebas. Base del hosting sin los incrementales 002–006; A-019 abierto.
- **Commit:** `[F2/B2.3] Servicios`

### 2026-12-15 21:00 · F2 · B2.4 · T2.4.1–T2.4.9 · Decisión
- **Qué:** decisiones de B2.4 (el usuario eligió A en todas):
  1. **A** — página 1 renderizada en el servidor; las siguientes como fragmentos HTML desde `/api/catalogo/{categoria}/elementos` (misma tarjeta `_ItemCard`).
  2. **A** — búsqueda, filtros y orden en la dirección (`?q=…&genre=…&orden=…`, sin recargar); `sessionStorage` guarda páginas cargadas y scroll para el regreso.
  3. **A** — Creador y Género: menú (escritorio) / hoja (móvil) con conteo por valor, buscador interno con más de 10 valores, selección múltiple.
  4. **A** — «Estrenos» y «Más pedidos» son órdenes excluyentes; sin ninguno, por nombre.
  5. **A** — «Recomiéndame algo»: franja sobre el grid con N destacados al azar, «Otra sugerencia» y «×».
  6. **A** — Promociones y Paquete ocultos hasta B2.6 aunque estén activos (un check avisa).
  7. **A** — página de categoría sin aside.
  8. **A** — búsqueda registrada en el servidor (página 1, ≥ 2 caracteres, normalizada, ≤ 100) + `SearchNoResults`; `ActionClick {category, action}` por `/api/analitica`.
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** regla de oro 3.
- **Cómo revertir:** —
- **Commit:** — (con B2.4)

### 2026-12-15 22:30 · F2 · B2.4 · T2.4.1–T2.4.9 · Implementación
- **Qué:** página de categoría según las decisiones 1A–8A. Sin cambios de BD (usa los SPs de B2.1).
  - **Estado en la dirección** (`CatalogState`): `q`, un parámetro por atributo de los botones activos (Creator/Genre/Format), `colecciones=1`, `orden=nuevos|populares`. Lo que no pertenece a un botón activo se ignora; máximo 20 valores por clave y 100 caracteres de búsqueda.
  - **Servidor:** `CategoryPageService` (página 1, barra de botones con valores y conteo, recarga de varias páginas); `ServicesController.Category` (sin aside, `PageView {page:"category"}`); `CatalogApiController`: `GET /api/catalogo/{categoria}/elementos?…&pagina=n[&paginas=m]` devuelve el fragmento HTML (`_ItemGridItems` con `_ItemCard`) y las cabeceras `X-Av-Total/Page/Has-More`; `GET …/recomendados`.
  - **Barra:** Creador/Género → menú con conteo por valor, buscador interno con más de 10 valores, selección múltiple; en móvil es una hoja desde abajo (se mueve a `<body>` porque la barra fija usa `backdrop-filter`). Colecciones/Estrenos/Más pedidos → chips que se vuelven coral con ×; Estrenos y Más pedidos se excluyen. Formato → control segmentado «Todos | …». Recomiéndame → franja con N destacados al azar, «Otra sugerencia» y ×. Promociones y Paquete no se muestran (B2.6).
  - **Buscador fijo** bajo la barra de navegación con espera de 300 ms, mínimo 2 caracteres, botón para limpiar y conteo con `aria-live`; funciona también sin JavaScript (formulario GET).
  - **Grid:** `--av-card-min` según `GridSize`; vista compacta al 75 % (`localStorage`); al menos 2 columnas en móvil; carga por partes de 24 con `IntersectionObserver`, 8 skeletons, «Cargar más» y «No hay más elementos». Estados: categoría vacía y «sin resultados» con «Quitar búsqueda y filtros».
  - **Volver:** `sessionStorage` guarda páginas cargadas y scroll; al regresar con Atrás se recargan las páginas de una vez (`paginas=m`) y se recupera la posición.
  - **Analítica:** `Search {category, q, results}` y `SearchNoResults` en el servidor (página 1 sin `paginas`, texto normalizado ≥ 2); `ActionClick {category, action}` en `/api/analitica` (se generalizó la validación por forma de evento).
  - **Detalles internos:** `.av-link` no existía (lo usaba B2.2): se definió como enlace-botón coral. En escritorio los botones se acomodan en varias filas; en móvil se desplazan con degradado indicador. `scrollTo` usa `behavior: 'instant'` porque Bootstrap pone `scroll-behavior: smooth` y la restauración quedaba en 0. Los radios del segmentado ensanchaban la página en móvil (se contuvieron con `position: relative`).
  - **Checks B2.4 (3):** grid por páginas (1/2/3 sin repetidos, orden por nombre, recarga de 2 páginas), búsqueda (MAYÚSCULAS sin acentos + dirección) y botones de acción (cada botón activo de cada categoría; avisa si Promociones/Paquete están activos).
  - **Ajustes en pruebas de B2.2/B2.3 provocados por este bloque:** `/servicios/{categoria}` ya no es «En construcción».
  - **Pruebas:** unitarias B2.4 (13) e integración B2.4 (13). Total **351/351**. App real: 33/33 checks.
  - **Navegador:** 1280 claro (barra, menú Género, Drama → 8, órdenes excluyentes, sin resultados, quitar todo, scroll infinito 48, ir al detalle y volver = mismas 48 y mismo scroll); 375 oscuro (hoja de Artista, sin desbordes, Recomiéndame, vista compacta); teclado: Enter abre el menú, foco dentro, Espacio marca, Esc cierra y regresa el foco.
- **Archivos:** `Infrastructure/Catalog/CatalogBrowse.cs`, `Services/CategoryPageService.cs`, `Controllers/ServicesController.cs`, `Controllers/Api/CatalogApiController.cs`, `Controllers/Api/AnalyticsController.cs`, `Models/ViewModels/HomeViewModels.cs`, `Views/Services/Category.cshtml`, `Views/Shared/_ItemGridItems.cshtml`, `wwwroot/js/catalog.js`, `wwwroot/js/site.js`, `wwwroot/css/site.css`, `Infrastructure/Settings/SettingsServiceCollectionExtensions.cs`, `Infrastructure/DevChecks/B2_4_CategoryPageChecks.cs`, `DevCatalog.cs`, pruebas.
- **BD:** —
- **Por qué:** B2.4 del plan.
- **Cómo revertir:** revertir el commit.
- **Commit:** `[F2/B2.4] Página de categoría`

### 2026-12-15 22:45 · F2 · B2.4 · Cierre
- **Qué:** el usuario confirmó el cierre de B2.4. Pasos T2.4.1–T2.4.9 marcados ✅; siguiente bloque: B2.5.
- **Pendiente:** lista manual (búsqueda + filtro + scroll profundo + carrito + volver), 360/768/1024/1920 y «reducir movimiento» a cargo del usuario. Base del hosting sin los incrementales 002–006; A-019 abierto.
- **Commit:** `[F2/B2.4] Página de categoría`

### 2026-12-15 23:00 · F2 · B2.5 · T2.5.1–T2.5.7 · Decisión
- **Qué:** decisiones de B2.5 (el usuario eligió A en todas):
  1. **A** — móvil: hoja desde abajo al 92 % con asa; se cierra con ×, Atrás, Esc o deslizando hacia abajo. 80 % en tableta y escritorio.
  2. **A** — contenido como fragmento HTML desde `/api/catalogo/{categoria}/…` (misma vista parcial que la entrada directa).
  3. **A** — entrada directa: categoría (página 1) con la hoja abierta; título y descripción del elemento; al cerrar, la dirección pasa a la categoría sin entrada extra en el historial.
  4. **A** — «Agregar al carrito» activo con aviso «Disponible pronto»; sin precio: «Preguntar» con el mismo aviso.
  5. **A** — «Más de {creador}»: primer botón Creador activo, un botón por valor (máximo 2); cierra la hoja y filtra.
  6. **A** — atributos «Etiqueta: valores»; los valores con botón de filtro en la categoría son enlaces que filtran.
  7. **A** — `ItemView {category, item, source}` registrado en el servidor (hoja/directa).
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** regla de oro 3.
- **Cómo revertir:** —
- **Commit:** — (con B2.5)

### 2026-12-15 23:55 · F2 · B2.5 · T2.5.1–T2.5.7 · Panel de detalle
- **Qué:**
  - **Hoja de detalle:** 80 % en tableta y escritorio; en móvil sube desde abajo al 92 % con asa. Al abrir una tarjeta del grid o de las sugerencias se usa `pushState` a `/servicios/{categoria}/{elemento}` y se trae el fragmento `/api/catalogo/{categoria}/detalle/{elemento}`.
  - **Cierre:** ×, Esc, fondo o deslizar hacia abajo regresan con `history.back()`; Atrás la cierra y Adelante la vuelve a abrir. Se conserva la lista, con su desplazamiento y su filtro. El foco regresa a la tarjeta. Ctrl/⌘ + clic abre una pestaña normal.
  - **Entrada directa:** la categoría (página 1) llega con la hoja abierta. El título y `<meta name="description">` son del elemento. Al cerrar se hace `replaceState` a la categoría. Un elemento inexistente o de otra categoría da el 404 amable.
  - **Contenido:**
    - imagen a la izquierda (40 %, fija al desplazar), o arriba en móvil;
    - categoría, nombre, «Colección completa», precio o «Consultar precio»;
    - entrega con ícono («Recibes un archivo / una clave / un enlace»);
    - descripción por párrafos;
    - atributos «Etiqueta: valores».
  - **Botones:**
    - «Agregar al carrito» o «Preguntar», con el aviso «Disponible pronto»;
    - «Compartir» (Web Share API; sin ella, copia el enlace y avisa);
    - «Más de {creador}» (primer botón Creador, máximo 2);
    - valores de atributos con botón de filtro activo como enlaces. Cierran la hoja y filtran (también funcionan sin JavaScript).
  - **Analítica:** `ItemView {category, item, source: hoja|directa}` desde el servidor.
  - **Checks B2.5:** direcciones del detalle, datos del detalle por categoría (iguales a la tarjeta, claves válidas) y elemento inexistente o de otra categoría → 404. Enlaces en `/dev/bloque/B2.5`.
  - **Detalles internos:** se usa `detalle/{elemento}` en la API para no chocar con `elementos` y `recomendados`. `meta description` es opcional en `_Layout` (`ViewData["Description"]`). Se quitó la prueba B2.2 de «En construcción» del detalle, porque ya no aplica.
- **Archivos:**
  - `Controllers/ServicesController.cs`, `Controllers/Api/CatalogApiController.cs`
  - `Services/CategoryPageService.cs`
  - `Models/ViewModels/HomeViewModels.cs`
  - `Views/Shared/_ItemDetail.cshtml` (nuevo), `Views/Services/Category.cshtml`, `Views/Shared/_Layout.cshtml`
  - `wwwroot/css/site.css`, `wwwroot/js/catalog.js`
  - `Infrastructure/DevChecks/B2_5_ItemDetailChecks.cs` (nuevo), `DevCatalog.cs`
  - pruebas `B2_5_*` (nuevas), `B2_2_HomeTests.cs`
- **BD:** — (usa `usp_Items_GetBySlug` de B2.1).
- **Pruebas:**
  - `dotnet test` 365/365; checks en la app real 36/36 Ok («4 detalles correctos»).
  - Navegador:
    - 1280 claro: abrir, Esc con el foco de regreso, Atrás/Adelante, filtro desde atributo → `?genre=Documental` (8);
    - 375 claro: entrada directa con título y descripción, deslizar → `/servicios/musica` sin entrada extra;
    - 768 oscuro: hoja al 80 % sin desbordar.
  - `AppVentas_Test` se recreó al final.
- **Por qué:** B2.5, decisiones 1A–7A.
- **Cómo revertir:** revertir el commit del bloque.
- **Commit:** `[F2/B2.5] Panel de detalle`

### 2026-12-16 00:05 · F2 · B2.5 · Cierre
- **Qué:** el usuario confirmó el cierre de B2.5. T2.5.1–T2.5.7 marcadas en Pasos; «Estado actual» apunta al siguiente bloque.
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Commit:** `[F2/B2.5] Panel de detalle`

### 2026-12-16 00:20 · F2 · B2.6 · T2.6.1 · Decisión
- **Qué:** reglas de promociones y paquetes. El usuario eligió A en todas:
  1. **A** — promoción: nombre, descuento en porcentaje o precio final fijo, vigencia opcional (hora de México) y alcance (elementos elegidos o categoría completa).
  2. **A** — el precio con porcentaje se redondea a pesos enteros.
  3. **A** — si un elemento cae en dos promociones, gana el precio más bajo.
  4. **A** — precio nuevo, anterior tachado e insignia «−15 %» en tarjetas, estantes y detalle; tarjeta destacada «Promociones» que filtra; promoción vigente en el `aside` del Inicio.
  5. **A** — paquete: «Elige N de esta categoría por $X», de una sola categoría, con todos sus elementos con precio o una lista; ahorro = suma normal − $X.
  6. **A** — modo armado sobre la página de categoría (`?paquete=slug`): botón por tarjeta, barra inferior con progreso, ahorro y «Agregar paquete al carrito» («Disponible pronto» hasta B3.2); la selección se guarda al ir y volver.
  7. **A** — dentro del paquete manda su precio; el ahorro se calcula sobre los precios normales.
  8. **A** — modelo, SPs y precio vigente para F3 en este bloque; datos demo; las pantallas de administración llegan en B2.7.
  9. **A** — A-018 (editor de temas) queda fuera de B2.6; se deja preparada la columna `ThemeKey` en promociones.
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** T2.6.1 y regla de oro 3.
- **Cómo revertir:** —
- **Commit:** `[F2/B2.6] Promociones y paquetes`

### 2026-12-16 01:40 · F2 · B2.6 · T2.6.2–T2.6.4 · Promociones y «Arma tu paquete»
- **Qué:**
  - **BD (script 007):**
    - Tablas `catalog.Promotions`, `PromotionItems`, `Bundles` y `BundleItems`.
    - Funciones `tvf_PromotionPrice`, `tvf_ItemPromotion` (mejor promoción vigente), `tvf_ActivePromotions` y `tvf_ActiveBundles`.
    - SPs nuevos:
      - `usp_Promotions_GetActiveByCategory`, `usp_Promotions_GetHighlighted` (aside), `usp_Bundles_GetActiveByCategory`;
      - `usp_Bundles_Quote` (N exactos, sin repetidos, elegibles);
      - `usp_Items_GetPrices` (para F3);
      - `usp_Promotions_Save` y `usp_Bundles_Save` (para B2.7).
    - `usp_Items_GetPaged` agrega `@OnlyPromotions` y `@BundleSlug`. Los SPs de elementos devuelven `PromoPrice`, `PromotionId` y `PromoEndsAt`. `usp_Catalog_DeleteDev` borra también ofertas.
  - **Demo:**
    - Películas: 20 % en dos sagas por 30 días.
    - Música: 15 % en toda la categoría.
    - Programas: Kora a $99 fijo más −10 % por 14 días.
    - Aplicaciones: 30 % en una de cada cuatro por 7 días, más una vencida.
    - Paquetes: Música «5 álbumes por $249»; Programas «3 programas por $349» y «Dúo Kora por $199».
    - Botones encendidos donde hay ofertas.
  - **Sitio:**
    - precio tachado e insignia en tarjetas, estantes y detalle («Promoción hasta el …»);
    - tarjetas «Promociones» (alterna `?promociones=1`) y una por paquete;
    - modo armado con encabezado, botón por tarjeta, barra inferior fija («2 de 5 elegidos», medidor, elegidos quitables, ahorro o aviso «no ahorras»);
    - cotización en el servidor `GET /api/catalogo/{categoria}/paquetes/{paquete}/cotizar?elementos=…`;
    - promoción vigente en el `aside` con enlace al filtro.
  - **Analítica:** `BundleStart` y `BundleComplete` (servidor); `BundleItemAdd` y `BundleItemRemove` (navegador, forma nueva con `bundle`); clic en las tarjetas como `ActionClick`.
  - **Checks B2.6:** precio con promoción (reglas con categoría dev-), paquetes y cotización (7 casos), ofertas en el sitio (solo lectura).
  - **Detalles internos:**
    - Promociones y Paquete ya no se ocultan (`DeferredTypes` vacío); van como tarjeta destacada (`FeaturedTypes`), no en la barra.
    - `ResolveStateAsync` descarta `promociones` sin ofertas y paquetes inexistentes.
    - Ofertas y estantes con caché de 1 minuto como máximo por las vigencias.
    - Una promoción siempre pertenece a una categoría; los elementos elegidos deben ser de ella y con precio.
    - Si la selección no ahorra, no se puede agregar.
    - `window.av.track()` queda expuesto en `site.js`.
  - **Bloques cerrados ajustados por B2.6 (ya lo anunciaban «hasta B2.6»):**
    - check de botones de B2.4: prueba Promociones y Paquete;
    - prueba B2.1: 9 botones activos en Películas;
    - comentario de la prueba de categoría vacía de B2.4.
- **Archivos:**
  - `scripts_db/historial/2026-12-16_007_F2-B2.6_promociones.sql` (nuevo), `scripts_db/01`–`04`
  - `CatalogDtos.cs`, `CatalogModels.cs`, `CatalogBrowse.cs`, `ItemCard.cs`, `CatalogService.cs`, `CatalogRepository.cs`, `CategoryPageService.cs`, `HomeViewModels.cs`
  - `ServicesController.cs`, `CatalogApiController.cs`, `AnalyticsController.cs`, `LogModels.cs`, `AsideViewComponent.cs`
  - `Category.cshtml`, `_ItemCard.cshtml`, `_ItemGridItems.cshtml`, `_ItemDetail.cshtml`
  - `site.css`, `site.js`, `catalog.js`
  - `B2_6_OffersChecks.cs` (nuevo), `B2_4_CategoryPageChecks.cs`, `DevCatalog.cs`
  - pruebas `B2_6_*` (nuevas), `B2_1_CatalogTests.cs`, `B2_4_CategoryPageTests.cs`
- **BD:** incremental 007 aplicado a `AppVentas` y `AppVentas_Test` (re-ejecutable, probado dos veces); demo aplicada a `AppVentas`; `recrear-bd.ps1` OK (7 SchemaVersions, 6 promociones, 3 paquetes). El hosting sigue sin 002–007.
- **Pruebas:**
  - `dotnet test` 402/402.
  - Checks en la app real 39/39 Ok.
  - Navegador:
    - 1280 claro: tarjetas de oferta; armado de «3 programas» (2→3 elegidos, ahorro $278, aviso «Disponible pronto»); búsqueda dentro del modo; selección conservada al recargar; salir; filtro Promociones; detalle con precio tachado; Inicio con insignias y `aside`.
    - 375 oscuro: barra inferior sin desbordar.
  - `AppVentas_Test` se recreó al final.
- **Por qué:** B2.6, decisiones 1A–9A.
- **Cómo revertir:** revertir el commit; en BD, borrar las 4 tablas, funciones y SPs nuevos y volver a crear los SPs de elementos desde 006.
- **Commit:** `[F2/B2.6] Promociones y paquetes`

### 2026-12-16 01:55 · F2 · B2.6 · Ajuste en bloque cerrado (B1.4)
- **Qué:** `B1_4_DesignTests.Inicio_TieneNavAsideYPieConElNombreElegido` suponía que no había promoción vigente. Ahora exige la tarjeta del `aside` solo si `GetHighlightedPromotionAsync` devuelve una, y su ausencia en caso contrario. El diseño de B1.4 no cambia.
- **Archivos:** `tests/AppVentas.Tests/Integration/B1_4_DesignTests.cs`.
- **BD:** —
- **Por qué:** regla de oro 8; el usuario aprobó el ajuste. Consecuencia de B2.6 4A (la demo trae promociones).
- **Cómo revertir:** revertir el commit de B2.6.
- **Pruebas:** `dotnet test` 402/402.
- **Commit:** `[F2/B2.6] Promociones y paquetes`

### 2026-12-16 02:05 · F2 · B2.6 · Cierre
- **Qué:** el usuario confirmó el cierre de B2.6. T2.6.1–T2.6.4 marcadas en Pasos; «Estado actual» apunta a B2.7. A-018 sigue abierto: se propondrá como bloque propio junto a B5.3; B2.6 dejó `ThemeKey` en promociones.
- **Archivos:** `memoria/03_pasos.md`, `memoria/04_avisos.md`, `memoria/02_cambios.md`.
- **BD:** — (el hosting sigue sin 002–007)
- **Commit:** `[F2/B2.6] Promociones y paquetes`

### 2026-12-16 02:20 · F2 · B2.7 · Decisión
- **Qué:** reglas de la administración del catálogo. El usuario eligió A en todas:
  1. **A** — un solo bloque en dos entregas con revisión intermedia (1: categorías, atributos y botones; 2: elementos, promociones y paquetes); un cierre y un commit.
  2. **A** — nunca se borra: solo se desactiva, con confirmación.
  3. **A** — `Catalog.View` lee todo; `Catalog.Edit` edita todo, incluidas ofertas.
  4. **A** — control de concurrencia con versión de fila (`ROWVERSION`); si otro guardó antes, error 50004 y no se pisa nada.
  5. **A** — formulario de elemento en una página por secciones, autocompletado de atributos e imagen con vista previa y recorte automático.
  6. **A** — lista de elementos con búsqueda, filtros, paginación e interruptor de activo por fila (sin acciones en lote).
  7. **A** — selector con todos los Bootstrap Icons y buscador, leídos del CSS local.
  8. **A** — configuración de botones guiada por tipo, sin JSON, con vista previa.
  9. **A** — tamaño del grid con vista previa en vivo (escritorio y móvil) con tarjetas reales.
  10. **A** — promociones y paquetes con estado, vista previa de precios, selector de elementos y ahorro máximo calculado.
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Por qué:** B2.7 y regla de oro 3.
- **Cómo revertir:** —
- **Commit:** `[F2/B2.7] Administración del catálogo`

### 2026-12-16 04:10 · F2 · B2.7 · Entrega 1: categorías, atributos y botones
- **Qué:** administración del catálogo en `/admin/catalogo` (primera entrega de 1A):
  - **Categorías:** lista con búsqueda (sin acentos), filtro por estado, flechas para ordenar (solo sin filtro) y desactivar con confirmación; formulario con aviso al cambiar el slug, imagen con vista previa y tamaño del grid S/M/L con vista previa en vivo (escritorio 1200 px y móvil 375 px, tarjetas reales en iframe).
  - **Atributos:** lista con su uso por botones; alta con clave automática desde la etiqueta; la clave no cambia después; no se desactiva ni deja de filtrar un atributo que usa un botón activo.
  - **Botones:** tabla con interruptor (sin recargar ni confirmar: es reversible y avisa con toast), orden y avisos de configuración; alta por tipo (los tipos sin atributo solo una vez); formulario guiado sin JSON con vista previa según el diseño del tipo (con valores reales en Formato) y selector de 2,078 íconos con buscador.
  - **Concurrencia (4A):** cada formulario manda la versión de fila; si otro guardó antes, mensaje claro, no se pisa nada y se conserva lo escrito.
  - Pestañas «Elementos» y «Ofertas» marcadas «Pronto» (entrega 2). El menú del admin ya enlaza Catálogo.
- **Decisiones de detalle:** interruptor de botón sin confirmación; clave de atributo y tipo de botón inmutables; reordenar categorías solo sin búsqueda ni filtro; la imagen se recorta visualmente en la tarjeta; casillas y switches de Bootstrap en coral dentro del admin (son interactivos).
- **Archivos:** `Areas/Admin/Controllers/CatalogAdminController.cs`, `Areas/Admin/Views/CatalogAdmin/*` (9 vistas), `Models/ViewModels/AdminCatalogViewModels.cs`, `Infrastructure/Admin/IconCatalog.cs`, `Infrastructure/Admin/AdminMenu.cs`, `Infrastructure/Catalog/{CatalogService,CatalogModels,CatalogServiceCollectionExtensions}.cs`, `Data/Repositories/CatalogRepository.cs`, `Models/Dtos/CatalogDtos.cs`, `wwwroot/js/admin-catalog.js`, `wwwroot/js/site.js` (toast con ícono), `wwwroot/css/admin.css`, `Infrastructure/DevChecks/{B2_7_CatalogAdminChecks,DevCatalog}.cs`, pruebas `Unit/B2_7_CatalogAdminUnitTests.cs` e `Integration/B2_7_CatalogAdminTests.cs`.
- **BD:** `scripts_db/historial/2026-12-16_008_F2-B2.7_admin_catalogo.sql` — `RowVer ROWVERSION` en Categories, CategoryAttributes, CategoryActions, Items, Promotions y Bundles; lectores y `Save` de categorías, atributos y botones con versión de fila (50004) y `@SortOrder` opcional (al final al crear); nuevos `usp_Categories_Move`, `usp_CategoryAttributes_Move`, `usp_CategoryActions_Move`, `usp_Categories_SetActive`, `usp_CategoryAttributes_SetActive`, `usp_CategoryActions_SetEnabled`. Consolidados 01–03 actualizados. Aplicado en AppVentas y AppVentas_Test; `recrear-bd.ps1` OK (8 versiones). **Hosting:** pendiente (A-017).
- **Checks:** 3 nuevos (permisos de las 23 acciones, reglas con categoría dev-, íconos). 42/42 Ok.
- **Pruebas:** 29 nuevas de B2.7 en verde. `dotnet test` 431/431 tras el ajuste de B1.6 (entrada siguiente).
- **Por qué:** B2.7, decisiones 1A–10A.
- **Cómo revertir:** revertir el commit de B2.7 y ejecutar el reverso del script 008 (quitar SPs nuevos; las columnas RowVer no afectan).
- **Commit:** `[F2/B2.7] Administración del catálogo`

### 2026-12-16 04:40 · F1 · B1.6 · Ajuste de pruebas por B2.7 (bloque cerrado)
- **Qué:** dos pruebas de B1.6 esperaban 7 tarjetas «Próximamente» en el panel; al habilitarse Catálogo (B2.7) son 6. Ahora calculan el número esperado desde `AdminMenu.Items` (grupo General, no disponibles), así no se rompen cuando F3 y F5 habiliten más módulos.
- **Archivos:** `tests/AppVentas.Tests/Unit/B1_6_AdminUnitTests.cs`, `tests/AppVentas.Tests/Integration/B1_6_AdminTests.cs`.
- **BD:** —
- **Por qué:** regla de oro 8; el usuario aprobó el ajuste.
- **Cómo revertir:** revertir el commit de B2.7.
- **Pruebas:** `dotnet test` 431/431.
- **Commit:** `[F2/B2.7] Administración del catálogo`

### 2026-12-16 04:45 · F2 · B2.7 · Estado del hosting
- **Qué:** el usuario compartió `SchemaVersions` del hosting: `001`–`007` aplicados. Falta `008` (B2.7). Nota agregada en A-017.
- **Archivos:** `memoria/04_avisos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Commit:** `[F2/B2.7] Administración del catálogo`

### 2026-12-16 07:15 · F2 · B2.7 · Entrega 2: elementos, promociones y paquetes
- **Qué:** pestañas «Elementos» y «Ofertas» de cada categoría en el admin:
  - **Elementos (5A, 6A):** lista paginada (25) con búsqueda sin acentos (nombre, slug o atributo), estado (todos/activos/inactivos), filtros (sin imagen, consultar precio, destacados, colecciones, en promoción) e interruptor por fila sin recargar. Formulario en una página por secciones: datos con slug automático, imagen con vista previa, precio o «Consultar precio», tipo de entrega, destacado/colección/activo y atributos de la categoría con autocompletado de los valores ya usados (también por valor en los de varios valores). Concurrencia con versión de fila.
  - **Promociones (10A):** tabla con estado (vigente, programada, vencida, inactiva) e interruptor; formulario con porcentaje o precio final, toda la categoría o elementos elegidos (selector con buscador, contador y «ver solo elegidos»), vigencia y vista previa en vivo de los precios rebajados con aviso si alguno no baja.
  - **Paquetes (10A):** tabla en el orden del sitio con flechas, ahorro máximo y avisos (sin elementos suficientes o sin ahorro); formulario con slug, «Elige N por $X», alcance, vigencia y ahorro mínimo y máximo calculado en vivo.
- **Decisiones de detalle:**
  - los interruptores de elementos, promociones y paquetes no piden confirmación (son reversibles); los de ofertas recargan la página para recalcular el estado;
  - los atributos de varios valores se escriben separados por comas;
  - las fechas se capturan en hora de la Ciudad de México y se guardan en UTC;
  - tras guardar un elemento, la lista se abre filtrada por su nombre y lo resalta;
  - el formulario muestra los atributos activos y los inactivos que ya tienen valor;
  - el controlador de la entrega 1 se dividió en una base común (`CatalogAdminControllerBase`) y tres controladores (categorías, elementos y ofertas).
- **Archivos:** `Areas/Admin/Controllers/{CatalogAdminControllerBase,CatalogItemsAdminController,CatalogOffersAdminController,CatalogAdminController}.cs`, vistas `Items`, `ItemForm`, `Offers`, `PromotionForm`, `BundleForm`, `_ItemPicker`, `_OfferDates` y `_CategoryHeader`, `Models/ViewModels/AdminCatalogViewModels.cs`, `Infrastructure/Catalog/{CatalogService,CatalogModels}.cs`, `Infrastructure/RegionalSettings.cs` (`ToUtc`), `Data/Repositories/CatalogRepository.cs`, `Models/Dtos/CatalogDtos.cs`, `wwwroot/js/admin-catalog.js`, `wwwroot/css/admin.css`, `Infrastructure/DevChecks/B2_7_CatalogAdminChecks.cs`, pruebas `Unit/B2_7_CatalogAdminUnitTests.cs` e `Integration/B2_7_CatalogAdmin{Tests,ItemsOffersTests}.cs`.
- **BD:** `scripts_db/historial/2026-12-16_009_F2-B2.7_admin_elementos_ofertas.sql` — `usp_Items_GetAdminPaged`, `usp_Items_GetPickList`, `usp_ItemAttributeValues_GetSuggestions`, `usp_Promotions_GetAdminByCategory`, `usp_Promotions_GetById`, `usp_Promotions_SetActive`, `usp_Bundles_GetAdminByCategory`, `usp_Bundles_GetById`, `usp_Bundles_SetActive`, `usp_Bundles_Move`; `usp_Items_GetById` devuelve `RowVer`; `usp_Items_Save`, `usp_Promotions_Save` y `usp_Bundles_Save` con `@RowVersion` (50004). Consolidados 02 y 03 actualizados. Aplicado en AppVentas y AppVentas_Test; `recrear-bd.ps1` OK (9 versiones). **Hosting:** faltan 008 y 009 (A-017).
- **Checks:** el de permisos cubre los tres controladores; nuevo «Elementos y ofertas al editar» (categoría dev-: filtros, concurrencia en elemento, promoción y paquete, promoción programada, orden de paquetes). B2.7: 4 checks.
- **Pruebas:** 21 nuevas (unitarias e integración). `dotnet test` 452/452. Verificado en navegador: escritorio, móvil 375 px y modo oscuro.
- **Por qué:** B2.7, decisiones 5A, 6A y 10A.
- **Cómo revertir:** revertir el commit de B2.7 y ejecutar el reverso del script 009 (quitar los SPs nuevos y el parámetro `@RowVersion`).
- **Commit:** `[F2/B2.7] Administración del catálogo`

### 2026-12-16 07:30 · F2 · B2.7 · Cierre
- **Qué:** el usuario confirmó el cierre de B2.7. T2.7.1–T2.7.7 marcadas en Pasos; con esto F2 queda completa y «Estado actual» apunta a B3.1. El hosting sigue sin 008 y 009 (A-017).
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Commit:** `[F2/B2.7] Administración del catálogo`

### 2026-12-16 07:40 · F1/F2 · Etiquetas de fase
- **Qué:** con aprobación del usuario se crearon y subieron las etiquetas anotadas `fase-1` (en `87fae1b`, `[F1/B1.6]`; faltaba desde el cierre de F1) y `fase-2` (en `9f6cec7`, `[F2/B2.7]`).
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Cómo revertir:** `git tag -d fase-N` y `git push origin :refs/tags/fase-N`.
- **Commit:** `[F2] Registro de etiquetas de fase`

### 2026-12-16 07:55 · F3 · B3.1 · Decisión
- **Qué:** reglas del modelo de ventas. El usuario eligió A en todas:
  1. **A** — «Rechazada» es un estado visible con motivo; un comprobante nuevo la regresa a «Comprobante recibido».
  2. **A** — código `AV-AAMM-XXXX` (4 caracteres sin 0/O/1/I); el token del enlace es lo que protege el ticket.
  3. **A** — el enlace del ticket no caduca; el admin puede regenerarlo (invalida el anterior).
  4. **A** — paquete = línea padre con su precio + componentes a $0 con el precio normal; cada componente con su entrega.
  5. **A** — los elementos «Consultar precio» no entran al carrito.
  6. **A** — Data Protection con llaves en `almacen/llaves` (también conserva sesiones tras reiniciar); respaldar la carpeta.
  7. **A** — los pedidos sin pagar no se cancelan solos; la lista marca los de más de 48 h (B3.4).
  8. **A** — datos de transferencia como marcadores en datos iniciales; los reales se capturan en el servidor.
  9. **A** — nuevo permiso `Orders.Cancel` para cancelar.
- **Máquina de estados:** Pendiente de pago → Comprobante recibido | Por realizar | Cancelada; Comprobante recibido → Por realizar | Rechazada | Cancelada; Rechazada → Comprobante recibido | Cancelada; Por realizar → Enviada | Cancelada; Enviada → Terminada | Por realizar. Terminada y Cancelada son finales.
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Commit:** `[F3/B3.1] Modelo de ventas`

### 2026-12-16 08:30 · F3 · B3.1 · Modelo de ventas
- **Qué:** base de carritos y pedidos para B3.2–B3.6 (sin pantallas públicas):
  - **Tablas `sales`:** `OrderStatuses`, `OrderStatusTransitions` (permiso, «sistema» y motivo por transición), `Carts`, `CartItems`, `CartItemComponents`, `Orders`, `OrderItems` (paquete = línea padre + componentes a $0), `OrderStatusHistory`, `PaymentReceipts`, `Deliveries` (una clave nunca sin cifrar: restricción en la BD) y `Payments` (preparada, A-014).
  - **SPs:** crear pedido con precios calculados en la BD (mejor promoción vigente; paquetes vigentes con N elementos elegibles; sin «Consultar precio» ni repetidos), detalle por Id o por código + hash del token, cambio de estado (transición 50003, permiso del usuario 50005, motivo 50002, versión 50004), comprobantes, entregas y regenerar el enlace.
  - **App:** `IOrderService` (código `AV-AAMM-XXXX` con reintento si se repite, token de 43 caracteres del que solo se guarda el SHA-256, teléfono en E.164), `IDeliveryProtector` con Data Protection y llaves en `almacen/llaves`, `IPaymentGateway` con `NotImplementedPaymentGateway` (desactivada, `PaymentGateway:Enabled = false`).
- **Decisiones de detalle:**
  - a «Comprobante recibido» solo se llega registrando un comprobante; confirmar o rechazar resuelve los comprobantes pendientes;
  - bots y pasarela (sin usuario) solo pueden registrar comprobantes y confirmar el pago; rechazar, cancelar, enviar y terminar los hace una persona con su permiso;
  - «Enviada» exige una entrega en cada elemento (los paquetes se entregan por componente); las entregas solo se registran con el pedido «Por realizar»;
  - `OrderCount` (botón Populares) suma al confirmar el pago por primera vez y resta si después se cancela;
  - las llaves de Data Protection se resuelven con la configuración final (en pruebas, la carpeta temporal de cada instancia);
  - `usp_Catalog_DeleteDev` borra también los pedidos y carritos de la categoría dev- (solo pruebas y checks).
- **Archivos:** `Infrastructure/Sales/{SalesModels,OrderCodes,OrderService,DeliveryProtector,PaymentGateway,SalesServiceCollectionExtensions}.cs`, `Data/Repositories/{SalesRepository,RepositoryBase}.cs` (varios resultados), `Models/Dtos/SalesDtos.cs`, `Infrastructure/Auth/Permissions.cs` (`Orders.Cancel`), `Program.cs`, `appsettings.json` (`PaymentGateway`), `Infrastructure/DevChecks/{B3_1_SalesChecks,DevCatalog}.cs`, pruebas `Unit/B3_1_SalesUnitTests.cs`, `Integration/B3_1_SalesTests.cs` y `Integration/AppFactory.cs` (`EnsureDevUserIdAsync`).
- **BD:** `scripts_db/historial/2026-12-16_010_F3-B3.1_ventas.sql` — 11 tablas, 7 SPs de ventas, `usp_Catalog_DeleteDev` actualizado, permiso `Orders.Cancel` (Desarrollador y Administrador), ajustes `Payment.Transfer*` vacíos. Consolidados 01–03 actualizados. Aplicado en AppVentas y AppVentas_Test; `recrear-bd.ps1` OK (10 versiones). **Hosting:** faltan 008, 009 y 010 (A-017).
- **Checks:** 3 nuevos (máquina de estados, flujo de un pedido con categoría dev-, cifrado y pasarela). 46/46 Ok.
- **Pruebas:** 20 nuevas de B3.1 en verde. `dotnet test` 472/472 tras el ajuste de B1.5 (entrada siguiente).
- **Por qué:** B3.1, decisiones 1A–9A.
- **Cómo revertir:** revertir el commit de B3.1 y quitar las tablas `sales.*`, los SPs nuevos, el permiso `Orders.Cancel` y los ajustes `Payment.*` (y restaurar `usp_Catalog_DeleteDev` de 007).
- **Commit:** `[F3/B3.1] Modelo de ventas`

### 2026-12-16 08:35 · F3 · B3.1 · Avisos
- **Qué:** A-017 anota que al hosting le faltan 008, 009 y 010. Nuevo **A-020**: respaldar `almacen/llaves` (sin esas llaves no se descifran las claves entregadas); marcado en B7.1 de Pasos.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Commit:** `[F3/B3.1] Modelo de ventas`

### 2026-12-16 08:50 · F1 · B1.5 · Ajuste de prueba por B3.1 (bloque cerrado)
- **Qué:** `Permissions_All_TieneLos12CodigosSinRepetir` esperaba 12 permisos; con `Orders.Cancel` son 13. Ahora se llama `Permissions_All_TieneLosCodigosEsperadosSinRepetir` y compara la lista completa por nombre, para que cada permiso nuevo sea explícito.
- **Archivos:** `tests/AppVentas.Tests/Unit/B1_5_AuthUnitTests.cs`.
- **BD:** —
- **Por qué:** regla de oro 8; el usuario aprobó el ajuste.
- **Pruebas:** `dotnet test` 472/472.
- **Commit:** `[F3/B3.1] Modelo de ventas`

### 2026-12-16 08:55 · F3 · B3.1 · Cierre
- **Qué:** el usuario confirmó el cierre de B3.1. T3.1.1–T3.1.5 marcadas en Pasos; «Estado actual» apunta a B3.2. El hosting sigue sin 008, 009 y 010 (A-017); A-020 abierto.
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Commit:** `[F3/B3.1] Modelo de ventas`

### 2026-12-16 09:05 · F3 · B3.2 · Decisión
- **Qué:** reglas del carrito. El usuario eligió A en todas:
  1. **A** — el carrito de invitado dura 30 días sin actividad; los vencidos se borran al crear uno nuevo (sin tareas programadas).
  2. **A** — solo la página `/carrito` (resumen fijo en escritorio, barra inferior en móvil); sin minicarrito.
  3. **A** — se agrega desde el detalle y el armador de paquetes; la tarjeta del grid sigue siendo un enlace.
  4. **A** — el detalle muestra «En tu carrito ✓ · Ver carrito»; un paquete absorbe al elemento suelto que incluye (con aviso); un elemento que ya está en un paquete no se agrega suelto.
  5. **A** — lo que deja de estar disponible queda marcado «Ya no disponible», no cuenta en el total y bloquea agendar hasta quitarlo.
  6. **A** — al iniciar sesión, el carrito de invitado se suma al de la cuenta sin repetidos.
  7. **A** — «Cambiar selección» abre el armador con el paquete marcado y reemplaza la línea.
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Commit:** `[F3/B3.2] Carrito`

### 2026-12-16 09:50 · F3 · B3.2 · Carrito
- **Qué:** carrito de invitado (cookie `av_cart`) y de usuario sobre las tablas de B3.1:
  - **BD:** `sales.tvf_CartOf`, `sales.tvf_CartLines` (precio vigente y disponibilidad con las reglas de `usp_Orders_Create`) y los SPs `usp_Cart_Ensure`, `_Get`, `_GetSummary`, `_AddItem`, `_AddBundle` (con reemplazo de línea, 7A), `_RemoveLine` y `_Merge` (6A). Límite de 50 líneas.
  - **App:** `ICartService` / `CartIdentity`, API `/api/carrito` (resumen, elementos, paquetes, quitar), página `/carrito`, indicador de la barra (`CartIndicatorViewComponent`), combinación al iniciar sesión y `cart.js`.
  - **Interfaz:** «Agregar al carrito» del detalle y «Agregar paquete al carrito» del armador ya funcionan; toast con «Ver carrito»; el ícono rebota al agregar (sin rebote con «reducir movimiento»); `/carrito` con resumen fijo (escritorio) o barra inferior (móvil); «Agendar pedido» avisa «Disponible pronto» hasta B3.3 y «Pagar en línea» queda desactivado.
- **Decisiones de detalle:**
  - la cookie `av_cart` es funcional (Guid aleatorio, HttpOnly, SameSite=Lax, Secure fuera de Development, 30 días que se renuevan al modificar); leer el carrito no la crea;
  - con sesión siempre se usa el carrito de la cuenta; al iniciar sesión se suma el de invitado y se borra su cookie; un fallo al combinar se registra y nunca impide entrar;
  - el subtotal suma precios normales y el total lo que se paga, igual que `sales.Orders` (un check compara el carrito con un pedido creado con sus líneas);
  - un paquete exige ahorro también en el servidor (antes solo lo validaba el navegador);
  - las acciones que modifican piden el token antifalsificación (cabecera `RequestVerificationToken`) y tienen límite de 60 por minuto por IP;
  - el indicador solo consulta la BD si hay sesión o cookie; si la BD falla se muestra vacío y el aviso va solo a la consola (no duplica el error de la página en el log);
  - `Carts.UserId` pasa a `ON DELETE CASCADE` (el carrito es desechable y no debe impedir borrar un usuario);
  - el evento `AddToCart` se registra al agregar; `BundleComplete` (B2.6) se registra ahora al agregar el paquete al carrito (ya no se llama a la cotización);
  - el texto del tipo de entrega pasa a `ItemCard.DeliveryOf` para usarlo en el detalle y en el carrito (sin cambio visible);
  - `toast()` acepta un enlace de acción (`action: { text, href }`).
- **Archivos:** `Infrastructure/Sales/{CartService,SalesServiceCollectionExtensions,OrderService}.cs`, `Data/Repositories/CartRepository.cs`, `Models/Dtos/CartDtos.cs`, `Controllers/{CartController,AccountController}.cs`, `Controllers/Api/CartApiController.cs`, `ViewComponents/CartIndicatorViewComponent.cs`, `Views/Cart/Index.cshtml`, `Views/Shared/{_Layout,_ItemDetail}.cshtml`, `Views/Shared/Components/CartIndicator/Default.cshtml`, `Views/Services/Category.cshtml`, `Infrastructure/Catalog/ItemCard.cs`, `Models/ViewModels/HomeViewModels.cs`, `wwwroot/js/{cart,catalog,site}.js`, `wwwroot/css/site.css`, `Infrastructure/DevChecks/{B3_2_CartChecks,DevCatalog}.cs`, pruebas `Unit/B3_2_CartUnitTests.cs` e `Integration/B3_2_CartTests.cs`.
- **BD:** `scripts_db/historial/2026-12-16_011_F3-B3.2_carrito.sql` (re-ejecutable). Consolidados 01–03 actualizados. Aplicado en AppVentas y AppVentas_Test; `recrear-bd.ps1` OK (11 versiones, 9 objetos del carrito, FK en cascada). **Hosting:** faltan 008–011 (A-017).
- **Checks:** 2 nuevos (invitado nuevo, flujo del carrito). 48/48 Ok.
- **Pruebas:** 16 nuevas de B3.2 en verde. Revisión en el navegador: detalle, armador, «Cambiar selección», quitar sin recargar, «Ya no disponible», móvil y oscuro.
  `dotnet test` 485/488 al primer intento: (1) B1.3 `Provocar_BdNoDisponible…` contaba un aviso extra del indicador → corregido en el indicador; (2) B2.5 `Fragmento_ContenidoCompleto` buscaba el marcador «Disponible pronto» del botón que B3.2 reemplaza; (3) B1.1 `GetLatestSchemaVersionsAsync_BdRecreada_IncluyeScriptBaseInicial` pide las 10 últimas versiones y con la 011 la 001 queda fuera. (2) y (3) ajustadas con aprobación (entrada siguiente); 488/488.
- **Por qué:** B3.2, decisiones 1A–7A.
- **Cómo revertir:** revertir el commit de B3.2; en la BD, borrar las funciones `sales.tvf_Cart*` y los SPs `sales.usp_Cart_*` y devolver `FK_Carts_Users` a sin acción.
- **Commit:** `[F3/B3.2] Carrito`

### 2026-12-16 10:05 · F1/F2 · B1.1 y B2.5 · Ajuste de pruebas por B3.2 (bloques cerrados)
- **Qué:** `B1_1_DatabaseTests.GetLatestSchemaVersionsAsync_BdRecreada_IncluyeScriptBaseInicial` pide ahora las 100 últimas versiones (con 11, la 001 quedaba fuera de las 10). `B2_5_ItemDetailTests.Fragmento_ContenidoCompleto` busca el botón real del carrito (`data-av-cart-add`) y «Disponible pronto» solo en «Preguntar».
- **Archivos:** `tests/AppVentas.Tests/Integration/{B1_1_DatabaseTests,B2_5_ItemDetailTests}.cs`.
- **BD:** —
- **Por qué:** regla de oro 8; el usuario aprobó el ajuste.
- **Pruebas:** `dotnet test` 488/488.
- **Commit:** `[F3/B3.2] Carrito`

### 2026-12-16 10:10 · F3 · B3.2 · Cierre
- **Qué:** el usuario confirmó el cierre de B3.2. T3.2.1–T3.2.4 marcadas en Pasos; «Estado actual» apunta a B3.3. El hosting sigue sin 008–011 (A-017).
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Commit:** `[F3/B3.2] Carrito`

### 2026-12-16 10:30 · F3 · B3.3 · Decisión
- **Qué:** reglas para agendar el pedido y el ticket. El usuario eligió A en todas:
  1. **A** — formulario en una página propia `/carrito/agendar` (paso 2 de 2) con el resumen al lado.
  2. **A** — al crear el pedido se vacía el carrito (lo pedido).
  3. **A** — si el total cambió desde que se vio el carrito, no se crea el pedido: se avisa y se muestra el total nuevo para confirmar.
  4. **A** — una cookie funcional recuerda los últimos 5 tickets del navegador; `/carrito` y el inicio muestran «Tus pedidos recientes».
  5. **A** — el ticket muestra un texto configurable para enviar el comprobante (vacío en el repositorio; el admin lo registra a mano, B3.1).
  6. **A** — sin datos de transferencia, el ticket dice «En breve te compartiremos los datos para transferir» y un check de `/dev` avisa.
  7. **A** — nota breve de privacidad con enlace a `/privacidad`, cuyo texto configurable proporciona el usuario (A-009); vacío: «Aviso de privacidad en preparación».
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Commit:** `[F3/B3.3] Agendar pedido y ticket`

### 2026-12-16 12:50 · F3 · B3.3 · Agendar pedido y ticket
- **Qué:** del carrito al ticket, con las decisiones 1A–7A.
  - `/carrito/agendar` (paso 2 de 2):
    - campos: nombre, teléfono (+52, 10 dígitos), correo opcional y notas;
    - validación por campo y token antifalsificación;
    - campo trampa invisible;
    - límite de 20 envíos por IP cada 10 minutos y de 5 pedidos creados por IP cada 10 minutos;
    - el botón se desactiva al enviar, y el mismo formulario (RequestId) devuelve el mismo pedido aunque llegue dos veces.
  - **Total cambiado (3A):** si cambió desde que se abrió el formulario, no se crea el pedido; se avisa con el total nuevo y se confirma con «Confirmar con el total nuevo».
  - **Carrito (2A):** al crear el pedido se quitan del carrito solo las líneas pedidas.
  - **Con sesión:** el pedido se asocia a la cuenta y se prellena el teléfono. El nombre no, porque la cuenta aún no lo guarda (llega con el perfil en B4.2).
  - **Ticket `/pedido/{código}?t={token}`:**
    - código grande con botón para copiarlo, insignia de estado y línea de avance;
    - «Guarda este enlace…» con Copiar enlace, Compartir (si el dispositivo lo permite) e Imprimir;
    - cómo pagar: monto, banco, titular, CLABE agrupada con botón para copiarla, tarjeta opcional y concepto = código;
    - sin datos capturados: «En breve te compartiremos los datos para transferir» (6A);
    - envío del comprobante con texto configurable (5A);
    - detalle con promociones y paquetes, y tus datos con el teléfono enmascarado;
    - Telegram, WhatsApp y pago en línea como «Próximamente»;
    - versión para imprimir (`@media print`);
    - seguridad: sin el token correcto, 404; `no-store`, `Referrer-Policy: no-referrer` y `noindex`; los logs y la analítica nunca guardan el token.
  - **Pedidos recientes (4A):** cookie funcional `av_orders` (HttpOnly, 1 año) con los últimos 5 tickets del navegador; «Tus pedidos recientes» aparece en el inicio y en `/carrito`, y solo se muestra lo que coincide en código y token.
  - **`/privacidad` (7A, A-009):** muestra el texto configurable `Legal.PrivacyNotice`; vacío dice «Aviso de privacidad en preparación». Hay una nota breve bajo el botón de agendar.
  - **Aviso al panel:** queda preparado (`IOrderNotifier`, vacío hasta B3.5). El evento `Sales.OrderCreated` se registra en el log y `OrderCreated` en la analítica.
  - **Ayudas genéricas en `site.js`:** `data-av-copy`, `data-av-share-link`, `data-av-print` y `data-av-once`.
- **Detalles internos decididos:**
  - el teléfono del ticket se muestra enmascarado (•••• últimos 4);
  - en móvil, la línea de avance muestra solo la etapa actual;
  - el código del pedido en minúsculas también abre el ticket.
- **Archivos:**
  - `scripts_db/historial/2026-12-16_012_F3-B3.3_agendar.sql`, `scripts_db/01`–`03`;
  - `Infrastructure/Sales/CheckoutService.cs` (nuevo), `OrderService.cs`, `SalesServiceCollectionExtensions.cs`, `Infrastructure/Settings/SiteSettingsService.cs`;
  - `Data/Repositories/CartRepository.cs` y `SalesRepository.cs`, `Models/Dtos/SalesDtos.cs`, `Models/ViewModels/CheckoutViewModels.cs` (nuevo);
  - `Controllers/CartController.cs`, `TicketController.cs` (nuevo), `PrivacyController.cs` (nuevo), `ViewComponents/RecentOrdersViewComponent.cs` (nuevo);
  - `Views/Cart/Checkout.cshtml`, `Views/Cart/Index.cshtml`, `Views/Ticket/Index.cshtml`, `Views/Privacy/Index.cshtml`, `Views/Shared/Components/RecentOrders/Default.cshtml`, `Views/Home/Index.cshtml`;
  - `wwwroot/js/site.js`, `wwwroot/css/site.css`;
  - `Infrastructure/DevChecks/B3_3_CheckoutChecks.cs` (nuevo), `DevCatalog.cs`;
  - pruebas `Unit/B3_3_CheckoutUnitTests.cs` e `Integration/B3_3_CheckoutTests.cs`;
  - `memoria/04_avisos.md` (A-009 y A-017).
- **BD:**
  - procedimientos `sales.usp_Cart_RemoveLines` y `sales.usp_Orders_GetRecent`;
  - ajustes `Payment.ReceiptInstructions` y `Legal.PrivacyNotice`, vacíos;
  - fila 012 en SchemaVersions;
  - aplicado en AppVentas y AppVentas_Test; `recrear-bd` OK con 12 versiones.
- **Pruebas:**
  - checks B3.3: «Del carrito al ticket» Ok; «Datos para el cliente» en aviso, porque faltan los datos reales;
  - B3.1 y B3.2 siguen en Ok;
  - 508/508 pruebas;
  - en el navegador: escritorio, móvil, claro y oscuro, validación, total cambiado, doble clic (un solo pedido en la BD) y 404 sin token.
  - La impresión solo se revisó por sus reglas CSS, no en la vista previa de impresión.
- **Commit:** `[F3/B3.3] Agendar pedido y ticket`

### 2026-12-16 13:40 · F3 · B3.3 · Protección de versión en los consolidados
- **Qué:** el usuario corrió `02_procedimientos.sql` sobre la BD del hosting, que está en 007 (A-017), y salieron errores `Invalid column name 'RowVer'`. Los consolidados no agregan columnas a tablas que ya existen. Lo reproduje en una BD armada con 001–007. Aplicando 008–012 queda igual que una BD nueva: 12 versiones, 7 columnas `RowVer` y 81 procedimientos.
- **Prevención** (decisión del usuario: opción A): al inicio de `01`, `02` y `03` hay una protección de versión.
  - Si `dbo.SchemaVersions` tiene registros pero le falta el último incremental, avisa y activa `SET NOEXEC ON`, así que no se ejecuta nada más.
  - Al final del script, `SET NOEXEC OFF` la apaga y el aviso se repite para que sea lo último que se lea en SSMS.
  - En SSMS pueden aparecer errores de compilación después del aviso; el mensaje aclara que no cambiaron nada.
  - Con `sqlcmd -b` termina con código 1.
  - **Al agregar un incremental nuevo** hay que actualizar su Id en la protección de `01`, `02` y `03`. Lo comprueba `B3_3_ScriptGuardTests`.
- **Archivos:** `scripts_db/01_base_de_datos.sql`, `02_procedimientos.sql`, `03_datos_iniciales.sql`, `tests/AppVentas.Tests/Unit/B3_3_ScriptGuardTests.cs` (nuevo), `memoria/04_avisos.md` (A-017).
- **BD:** — (sin cambios de esquema).
- **Pruebas:**
  - BD nueva: `recrear-bd` OK.
  - BD al día: `01`–`03` terminan con código 0.
  - BD vieja (001–007): los tres scripts avisan y no cambian ningún objeto; con `-b` terminan con código 1. Después de aplicar 008–012, `01`–`03` terminan con código 0.
  - 511/511 pruebas.
- **Commit:** `[F3/B3.3] Agendar pedido y ticket`

### 2026-12-16 13:15 · F3 · B3.3 · Arranque con `dotnet watch`: tiempo de espera de SQL y recarga por logs
- **Qué:** el usuario reportó tres cosas en consola al arrancar con `dotnet watch run --launch-profile https`:
  1. **Tiempo de espera de SQL Server** (13:03:29) en el «protocolo de enlace previo al inicio de sesión»: falló el usuario inicial, la configuración y el inicio. El servicio estaba encendido y el log de SQL Server no tiene errores a esa hora. Minutos después la misma app respondió con 200 en `/`, `/servicios` y `/carrito`. Causa probable: SQL Server Express saturado por mis pruebas en paralelo (recrear `AppVentas_Test`, 511 pruebas y crear y borrar BD temporales). Sin cambios de código. Si se repite sin pruebas corriendo, se investiga.
  2. **`dotnet watch` recargaba el proyecto** cada vez que la app escribía en `almacen/logs`. Se agregó `<Watch Remove="almacen\**" />` al proyecto web; `almacen/` guarda datos en ejecución (logs, llaves e imágenes).
  3. **NU1903:** `Microsoft.Bcl.Cryptography` 10.0.15 (vulnerabilidad alta, GHSA-jhxf-6qff-p2jg / CVE-2026-128145, denegación de servicio). Llega como dependencia de `Microsoft.Data.SqlClient` 8.0.0 y la corrige la 10.0.16. El runtime local ya es 10.0.16. Fijar el paquete requiere la aprobación del usuario (regla 7).
- **Archivos:** `src/AppVentas.Web/AppVentas.Web.csproj`.
- **BD:** —
- **Pruebas:** la app del usuario responde 200 en inicio, servicios y carrito, y 404 en un ticket inexistente. El ajuste de `watch` se verifica cuando el usuario reinicie su `dotnet watch`; el mío no pudo compilar porque el suyo tenía bloqueado `bin\Debug`.
- **Commit:** `[F3/B3.3] Agendar pedido y ticket`

### 2026-12-16 13:35 · F3 · B3.3 · Checks con tiempo agotado y lentitud de SQL Server local
- **Qué:** en `/dev/probar`, `CatalogOffersAdminRulesCheck` (B2.7) quedó registrado como excepción grave: «SqlException: … Operación cancelada por el usuario».
  - **Causa en el código** (B1.2/B1.3, corregido con la aprobación del usuario: «vamos a arreglar los siguientes errores»): al vencer el límite de 10 s, SqlClient lanza `SqlException` en lugar de `OperationCanceledException`, y el runner lo trataba como error del check. Ahora cualquier excepción tras vencer el límite da «Se agotó el tiempo (10 s)», con una advertencia en consola y sin registro en `logs.ErrorLogs`.
  - **Causa de fondo** (del entorno, no del código): SQL Server Express se congela a ratos.
    - En una ronda completa de checks contra `AppVentas`, checks de menos de 1 s tardaron 10–17 s.
    - Esperas acumuladas: `THREADPOOL` (hasta 57 s) y `MEMORY_ALLOCATION_EXT` (hasta 62 s).
    - El equipo tiene 7.8 GB de RAM con ~770 MB libres; Windows deja a SQL Server en 274 MB comprometidos y 160 MB de memoria en uso.
    - Ambas BD tienen `AUTO_CLOSE` activado.
    - Esto explica también el tiempo de espera de conexión de las 13:03.
  - **Pendiente de decisión:** ajustes del SQL Server local.
- **Archivos:** `Infrastructure/DevChecks/DevCheckRunner.cs`, `tests/AppVentas.Tests/Unit/B3_3_DevCheckTimeoutTests.cs` (nuevo).
- **BD:** —
- **Pruebas:** la prueba nueva y las de B1.2 y B1.3: 95/95.
- **Commit:** `[F3/B3.3] Agendar pedido y ticket`

### 2026-12-16 13:50 · F3 · B3.3 · Ajustes del SQL Server local (aprobados: «Sí, aplícalos»)
- **Qué:**
  1. **`AUTO_CLOSE OFF`** en `AppVentas` y `AppVentas_Test`. `00_crear_bd.sql` lo aplica al crear la BD y también a una BD que ya existía (re-ejecutable); `recrear-bd` lo deja apagado. No aplica al hosting (allí no se ejecuta `00`, A-010).
  2. **`min server memory (MB)` = 512** en la instancia local `.\SQLEXPRESS` (antes 0). Así Windows no deja a SQL Server con menos memoria cuando el equipo anda escaso de RAM. Se revierte con `sp_configure 'min server memory (MB)', 0; RECONFIGURE;`. También quedó activo `show advanced options` = 1, que solo muestra opciones avanzadas.
- **Archivos:** `scripts_db/00_crear_bd.sql`.
- **BD:** configuración de la instancia local y opción de BD (sin cambios de esquema).
- **Pruebas:**
  - 3 rondas completas de checks contra `AppVentas`: 48 Ok, 2 en aviso y 0 fallas en cada una. El check más lento tardó 0.7 s, contra 10–17 s antes.
  - 512/512 pruebas.
  - Con ~700 MB de RAM libre en el equipo pueden volver congelamientos ocasionales: cerrar apps ayuda.
- **Commit:** `[F3/B3.3] Agendar pedido y ticket`

### 2026-12-16 14:00 · F3 · B3.3 · Cierre
- **Qué:** el usuario confirmó el cierre de B3.3 («Sí, cierra B3.3»). T3.3.1–T3.3.6 marcadas en Pasos; «Estado actual» → B3.4 (Gestión de pedidos, admin).
- **Pendientes que siguen:**
  - capturar los datos de transferencia, el envío del comprobante y el aviso de privacidad (check «Datos para el cliente», A-009);
  - aplicar en el hosting los incrementales 008–012 (A-017);
  - decidir si se fija `Microsoft.Bcl.Cryptography` 10.0.16 (aviso NU1903).
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Pruebas:** 512/512; checks de B3.3 en Ok, salvo «Datos para el cliente», en aviso esperado.
- **Commit:** `[F3/B3.3] Agendar pedido y ticket`

### 2026-12-16 14:10 · F3 · B3.4 · Aviso A-019 resuelto (NU1903)
- **Qué:** con la aprobación del usuario («fijar el aviso NU1903»), `AppVentas.Web.csproj` referencia directamente `Microsoft.Bcl.Cryptography` 10.0.16, la versión corregida de GHSA-jhxf-6qff-p2jg. Llegaba como 10.0.15 por `Microsoft.Data.SqlClient` 8.0.0. A-019 pasó a «Avisos resueltos» y B2.1 queda en Pasos con ☑️ A-019. La referencia se quita cuando SqlClient traiga 10.0.16 o superior.
- **Archivos:** `src/AppVentas.Web/AppVentas.Web.csproj`, `memoria/04_avisos.md`, `memoria/03_pasos.md`.
- **BD:** —
- **Pruebas:** `dotnet list package --vulnerable` ya no reporta paquetes vulnerables; la compilación sale sin NU1903; 512/512.
- **Commit:** `[F3/B3.4] Gestión de pedidos (admin)`

### 2026-12-16 14:30 · F3 · B3.4 · Decisión
- **Qué:** reglas de la gestión de pedidos en el admin. El usuario eligió:
  1. **A** — comprobante en imagen (JPG, PNG o WebP; se vuelve a guardar como WebP, sin metadatos) o PDF validado, hasta 5 MB.
  2. **A + enlace** — entrega «Archivo» subida al servidor (hasta 25 MB, escrita directo a disco en `almacen/entregas`). **También** se permite registrarla como un enlace externo que contenga los archivos (Drive, etc.), sin subir nada.
  3. **A** — listado con pestañas por etapa («Por atender», «Esperando pago» con marca de 48 h, «Enviados», «Cerrados» y «Todos»), cada una con su conteo; filtros y búsqueda dentro de la pestaña.
  4. **A** — confirmar un pago sin comprobante registrado está permitido, con una nota obligatoria.
  5. **A** — contacto desde el detalle: teléfono completo con «Copiar» y «Abrir en WhatsApp» (`wa.me` con mensaje prellenado con el código), y el correo si lo dio.
  6. **A** — en el admin, las claves entregadas están ocultas con «Mostrar»; cada revelación se registra con quién y cuándo.
  7. **A** — regenerar el enlace del ticket desde el detalle, con confirmación; el nuevo se muestra una vez con «Copiar» y «Enviar por WhatsApp».
- **Archivos:** `memoria/02_cambios.md`.
- **BD:** —
- **Commit:** `[F3/B3.4] Gestión de pedidos (admin)`

### 2026-12-16 16:30 · F3 · B3.4 · Gestión de pedidos (admin)
- **Qué:** `/admin/pedidos` con las decisiones 1A–7A.
  - **Listado:** pestañas por etapa con su conteo, filtros por estado (los de la pestaña), canal y fechas, y búsqueda por código, teléfono (4 o más dígitos) o nombre. Un código completo abre el pedido. Los pedidos con más de 48 h sin pagar llevan marca. Se pagina de 25 en 25 desde la BD.
  - **Detalle:** acciones según el estado y los permisos. Cada una abre un diálogo de confirmación, con motivos rápidos para rechazar, cancelar o confirmar sin comprobante. Muestra:
    - comprobantes con vista previa;
    - elementos y entregas por línea (archivo subido o enlace externo para las de tipo archivo; clave; enlace), con su avance («2 de 3 entregas»);
    - el total;
    - la línea de tiempo con quién hizo cada cambio;
    - el contacto (teléfono con «Copiar» y «Abrir en WhatsApp» con el código; correo; notas; otros pedidos del mismo teléfono);
    - «Generar enlace nuevo».
  - **Cambios de estado:** usan la versión del pedido. Si otra persona lo cambió, se avisa del conflicto.
  - **Archivos:** quedan en `almacen/pedidos/{comprobantes|entregas}/AAAAMM/{aleatorio}`.
    - El comprobante en imagen se vuelve a guardar como WebP, de 2000 px de ancho como máximo y sin metadatos. El PDF se valida por su cabecera y `%%EOF`.
    - Las entregas se copian por partes a disco.
    - Solo se sirven a quien tiene `Orders.View`, con `nosniff` y `CSP: sandbox`. Las entregas siempre se sirven como descarga.
    - Si la BD rechaza el registro, el archivo se borra. Al reemplazar una entrega de archivo, se borra la anterior.
  - **Claves:** la página nunca trae una clave. «Mostrar» la pide por POST y no se muestra si no se pudo registrar `Sales.DeliveryKeyRevealed`, con quién y cuándo. El detalle lista quién la reveló.
  - **Enlace nuevo:** se muestra solo en la respuesta del POST, que no se guarda en caché ni se redirige (el token no pasa por TempData).
  - El menú «Pedidos» ya no dice «Próximamente».
- **Permisos:**
  - `Orders.View` para ver.
  - `Orders.Confirm` para comprobantes, confirmar, rechazar y el enlace nuevo.
  - `Orders.Deliver` para entregas, revelar claves, enviada y terminada.
  - `Orders.Cancel` para cancelar.
  - La BD vuelve a revisar el permiso de cada cambio de estado.
- **Decidido por Claude:**
  - límites de 5 MB (comprobante) y 25 MB (entrega) en `OrderFiles`;
  - pestaña «Esperando pago» = Pendiente de pago + Rechazada;
  - orden: «Por atender» y «Enviados», el que lleva más tiempo en su estado primero; «Esperando pago», el más antiguo primero; «Cerrados» y «Todos», el más nuevo primero;
  - las personas del equipo se identifican por su teléfono (las cuentas no tienen nombre);
  - `CatalogImageService.Orient` pasa a `internal` para reutilizarlo.
- **Archivos:**
  - **Datos:** `scripts_db/historial/2026-12-16_013_F3-B3.4_pedidos_admin.sql`; consolidados `01`–`03` (protección de versión → 013); `Data/Repositories/SalesRepository.cs`; `Models/Dtos/SalesDtos.cs`.
  - **Servicios:** `Infrastructure/Sales/OrderFileStore.cs` y `OrderAdminService.cs` (nuevos); `SalesServiceCollectionExtensions.cs`; `Infrastructure/Catalog/CatalogImageService.cs`; `Infrastructure/Admin/AdminMenu.cs`.
  - **Admin:** `Areas/Admin/Controllers/OrdersAdminController.cs`; `Areas/Admin/Views/OrdersAdmin/Index.cshtml` y `Detail.cshtml`; `Models/ViewModels/AdminOrderViewModels.cs`; `wwwroot/js/admin-orders.js`; `wwwroot/css/admin.css`.
  - **Checks:** `Infrastructure/DevChecks/B3_4_OrdersAdminChecks.cs`; `DevCatalog.cs`.
  - **Pruebas:** `tests/.../Integration/B3_4_OrdersAdminTests.cs`; `tests/.../Unit/B3_4_OrdersAdminUnitTests.cs`.
- **BD:** script 013, aplicado en AppVentas y AppVentas_Test y verificado con `recrear-bd.ps1`:
  - `sales.usp_Orders_Search` (página, total y conteo por pestaña con los mismos filtros; los comodines de LIKE se buscan como texto);
  - `sales.usp_Orders_FindByCode`;
  - `sales.usp_Orders_GetAdminExtras` (teléfono de las personas, claves reveladas y otros pedidos del mismo teléfono);
  - la transición «Pendiente de pago → Por realizar» ahora pide comentario (4A; nota en A-014 para la pasarela).
- **Pruebas:** 551/551 (39 nuevas). Checks de B3.4: «Archivos de pedidos» y «Recorrido desde el admin» en Ok; los de B3.1 siguen en Ok.
- **Commit:** `[F3/B3.4] Gestión de pedidos (admin)`

### 2026-12-16 17:30 · F3 · B3.4 · Revisión en el navegador y ajustes
- **Qué:** recorrido completo en `AppVentas_Test`, con sesión de administrador (el usuario inició sesión en el navegador de la app):
  - escritorio 1280 en claro: listado por pestañas, marca de 48 h, comprobante JPG → WebP, confirmar pago, entregas (clave, enlace externo en una línea de archivo, enlace), «Mostrar»/«Copiar» clave con «Revelada 1 vez», enviada → terminada, línea de tiempo y enlace nuevo con «Copiar» y WhatsApp;
  - móvil 375 en oscuro: detalle, diálogo de cancelar con motivo rápido y listado.
- **Ajustes:**
  - los diálogos ya no repiten el título en la pregunta;
  - «Abrir en WhatsApp» pasa a botón secundario (coral con mesura);
  - el código del pedido no se parte en dos líneas, y el título de la barra superior se corta con «…»;
  - las anclas (#comprobantes, #linea-N) ya no quedan tapadas por la barra superior;
  - tras «Generar enlace nuevo», la dirección vuelve a la del pedido para que recargar no falle;
  - en móvil, el detalle muestra primero el cliente, luego las acciones, y el enlace del ticket al final;
  - en móvil, cada pedido del listado es una tarjeta (código y total, cliente, estado) y las fechas ocupan el ancho.
- **Incidente:** el primer administrador de prueba no se creó porque guardé sus credenciales en el archivo temporal sin comillas; se generaron otras. Al terminar se recreó `AppVentas_Test` y se borró el archivo de credenciales.
- **Archivos:** `Models/ViewModels/AdminOrderViewModels.cs`, `Areas/Admin/Views/OrdersAdmin/Index.cshtml`, `Areas/Admin/Views/OrdersAdmin/Detail.cshtml`, `wwwroot/css/admin.css`, `wwwroot/js/admin-orders.js`, `tests/.../Unit/B3_4_OrdersAdminUnitTests.cs`.
- **Pruebas:** 551/551.
- **Commit:** `[F3/B3.4] Gestión de pedidos (admin)`

### 2026-12-16 17:45 · F3 · B3.4 · Cierre
- **Qué:** el usuario confirmó el cierre de B3.4 («Sí, cierra B3.4»). T3.4.1–T3.4.7 marcadas en Pasos; «Estado actual» → B3.5 (Notificaciones en tiempo real, ⚠️ A-003).
- **Pendientes que siguen:**
  - aplicar en el hosting los incrementales 008–013 (A-017);
  - capturar los datos de transferencia y el aviso de privacidad (A-009).
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Pruebas:** 551/551; checks de B3.4 en Ok.
- **Commit:** `[F3/B3.4] Gestión de pedidos (admin)`

### 2026-12-16 18:00 · F3 · B3.5 · Decisión
- **Qué:** el usuario eligió A en las 7 decisiones de B3.5 (Notificaciones en tiempo real):
  1. el contador del menú «Pedidos» = pedidos «Por atender» (comprobante recibido + por realizar), igual que la pestaña;
  2. el aviso flotante muestra código, nombre del cliente con el apellido abreviado («Laura M.»), total y canal;
  3. aviso flotante + contador en el título de la pestaña;
  4. los avisos se escuchan en todo el panel, para quien tenga `Orders.View`;
  5. si cambia lo que estás viendo, aparece una franja «Actualizar»/«Recargar» y nada se recarga solo;
  6. los cambios de otro administrador actualizan el contador y la franja, sin aviso flotante;
  7. reconexión automática (0, 2, 5, 10 s y luego cada 30 s) con «Sin conexión en tiempo real · reintentando» en gris frío.
- **Decisiones internas:**
  - el contador del título de la pestaña cuenta los avisos que llegan mientras la pestaña no está a la vista y se borra al volver a ella;
  - el aviso se dispara desde `OrderService`, así los bots de F6 avisan igual;
  - a quien hizo el cambio no le aparece el aviso flotante, pero su contador sí se actualiza;
  - si falla el envío por SignalR, el pedido no falla: solo se registra una advertencia;
  - el aviso de prueba de `/dev` llega solo a quien lo pide;
  - el transporte negociado lo informa el servidor.
- **Archivos:** —
- **Commit:** `[F3/B3.5] Notificaciones en tiempo real`

### 2026-12-16 21:30 · F3 · B3.5 · Notificaciones en tiempo real
- **Qué:**
  - **Hub `/hubs/admin`** (`AdminHub`), solo con `Orders.View`; sin sesión responde 401 y sin permiso 403 (`SessionValidator` trata `/hubs` como API).
    - Métodos: `GetBadge` (contador «Por atender»), `GetTransport` y `SendTest` (pide `Dev.Access` y solo avisa a quien lo pide).
  - **`IOrderNotifier`:** ahora es `NotifyAsync(tipo, pedido, línea, quién)`; `SignalROrderNotifier` lo envía al grupo «orders».
    - Lo llama `OrderService`: pedido creado, comprobante, cambio de estado y entrega. Así los bots de F6 avisarán igual.
    - `CheckoutService` ya no avisa por su cuenta.
    - Si falla un aviso, solo queda una advertencia en el log.
  - **`AdminNotice`:** el servidor arma el texto, por ejemplo «Pedido nuevo AV-… · Laura M. · $287.00 · Sitio», sin teléfono, correo ni token. Los cambios de estado y las entregas no muestran aviso flotante (6A).
  - **Panel** (`admin-live.js`, se carga solo con `Orders.View`):
    - aviso flotante con «Ver»;
    - contador «Por atender» en el menú, también con la barra contraída;
    - «(n)» en el título mientras la pestaña está oculta;
    - franja «Hay N pedidos nuevos · Actualizar» en el listado y «Llegó un comprobante / Otra persona cambió este pedido · Recargar» en el detalle;
    - reconexión 0/2/5/10 s y luego cada 30 s, con «Sin conexión en tiempo real · reintentando»; al reconectar recalcula el contador.
  - **`/dev/bloque/B3.5`:** panel propio (`DevBlock.Panel`, `_DevRealtime`, `dev-live.js`) con estado, transporte, contador, «Enviar aviso de prueba» y registro de avisos recibidos.
  - **Checks:** «Hub del panel protegido» y «Contenido de los avisos». Solo leen, así que se pueden correr en el hosting.
- **Revisión en el navegador** (`AppVentas_Test`, con sesión de administrador):
  - con el panel abierto, un pedido de invitado mostró al instante el aviso «Pedido nuevo AV-2612-88BE · Renata S. · $95.00 · Sitio» y la franja «Hay 1 pedido nuevo»;
  - al confirmar un pago, el contador del menú pasó a 1, también con la barra contraída;
  - al detener la app apareció «Reconectando…»; al volver se reconectó solo y recalculó el contador;
  - `/dev` mostró transporte WebSockets y recibió el aviso de prueba;
  - el título mostró «(2)» con la pestaña oculta;
  - revisado en modo claro y oscuro, en móvil y escritorio.
  - **Ajuste:** el aviso de prueba muestra la hora de Ciudad de México en vez de UTC.
  - Al terminar se recreó `AppVentas_Test` y se borró el archivo de credenciales temporales.
- **Archivos:**
  - `Infrastructure/Realtime/{AdminHub,AdminNotice,SignalROrderNotifier}.cs`, `Infrastructure/Sales/{OrderNotifier,OrderService,CheckoutService,SalesModels,SalesServiceCollectionExtensions}.cs`;
  - `Data/Repositories/SalesRepository.cs`, `Models/Dtos/SalesDtos.cs`, `Infrastructure/Auth/SessionValidator.cs`, `Program.cs`;
  - `Areas/Admin/Views/Shared/{_AdminLayout,_AdminSidebar}.cshtml`, `Areas/Admin/Views/OrdersAdmin/{Index,Detail}.cshtml`;
  - `Infrastructure/DevChecks/{DevCatalog,B3_5_RealtimeChecks}.cs`, `Areas/Dev/Views/Dev/{Block,_DevRealtime}.cshtml`;
  - `wwwroot/js/{admin-live,dev-live}.js`, `wwwroot/css/admin.css`;
  - pruebas `B3_5_RealtimeTests` (integración: hub por long polling sin paquetes extra) y `B3_5_RealtimeUnitTests`;
  - `memoria/04_avisos.md` (avance de A-003).
- **BD:** `2026-12-16_014_F3-B3.5_avisos_tiempo_real.sql` (`sales.usp_Orders_GetNotice`) + consolidados 01–03 (protección de versión 014). Aplicado en `AppVentas` y `AppVentas_Test`; `recrear-bd` correcto.
- **Pruebas:** 574/574 (23 nuevas); checks de B3.5 2/2 en Ok.
- **Commit:** `[F3/B3.5] Notificaciones en tiempo real`

### 2026-12-16 22:00 · F3 · B3.5 · Corrección: check «Hub del panel protegido» con el perfil https
- **Problema:** el usuario reportó que el check fallaba con `Sin sesión: negociar → 307 https://localhost:7135/hubs/admin/negotiate`. Con el perfil `https`, el check se llama a sí mismo por la dirección HTTP; en desarrollo solo `/dev/api` estaba exento de la redirección a HTTPS, así que el hub contestaba 307 en vez de 401. La app no tenía error: en el navegador la página ya está en HTTPS.
- **Decisión del usuario (opción A):** en Development, `/hubs/admin` tampoco se redirige a HTTPS, con el mismo criterio que `/dev/api` (B1.2). En producción todo se sigue redirigiendo.
- **También:** si algún día el hub responde con una redirección a HTTPS del mismo host, el check la sigue una vez. Si el certificado de desarrollo no es de confianza, da una advertencia que explica cómo resolverlo, en vez de fallar.
- **Verificado:** app con HTTPS + HTTP en otros puertos (7235/5293, sin tocar la del usuario): `/hubs/admin` por HTTP → 401, `/admin` por HTTP → 307 a HTTPS, y los 2 checks de B3.5 en Ok.
- **Archivos:** `Program.cs`, `Infrastructure/DevChecks/B3_5_RealtimeChecks.cs`.
- **Pruebas:** 574/574.
- **Commit:** `[F3/B3.5] Notificaciones en tiempo real`

### 2026-12-16 22:10 · F3 · B3.5 · Cierre
- **Qué:** el usuario confirmó el cierre de B3.5 («Sí, cierra B3.5»). T3.5.1–T3.5.4 marcadas en Pasos; «Estado actual» → B3.6 (Entrega al cliente).
- **Pendientes que siguen:**
  - A-003: abrir `/dev/bloque/B3.5` en MonsterASP y anotar el transporte;
  - aplicar en el hosting los incrementales 008–014 (A-017).
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** —
- **Pruebas:** 574/574; checks de B3.5 2/2 en Ok.
- **Commit:** `[F3/B3.5] Notificaciones en tiempo real`

### 2026-12-16 22:30 · F3 · B3.6 · Decisión
- **Qué:** el usuario eligió para B3.6 (Entrega al cliente):
  1. **1.a:** los entregables se ven en el ticket solo con el pedido «Enviada» o «Terminada»; antes aparece «Estamos preparando tus entregas».
  2. **2.a:** «Descargar» genera un enlace firmado que vence en 5 minutos; el archivo nunca tiene una dirección fija.
  3. **3.c con el funcionamiento de la a:**
     - descargas ilimitadas y registradas mientras el archivo exista; si el pedido se cancela, se cortan;
     - los archivos subidos se borran pasados 30 días (hasta 50 MB y 5 archivos por pedido) o 15 días (más de 50 MB o más de 5 archivos), contados desde que el pedido pasó a «Enviada» (o a «Cancelada», si nunca se envió);
     - los límites van en configuración (`DeliveryRetention`); las claves y los enlaces no se borran;
     - la limpieza la hace la app al arrancar y cada 6 horas, porque el plan gratuito no tiene tareas programadas, y registra cada archivo borrado;
     - el cliente ve «Disponible hasta…» y, al vencer, «Ya no está disponible» con WhatsApp; el administrador ve «Archivo vencido» y, si el pedido sigue «Enviada», puede volver a subirlo con «Corregir entrega». Regla aprobada.
  4. **4.a:** claves ocultas con «Mostrar» y «Copiar»; cada vez que se muestran queda registrado; al imprimir no salen.
  5. **5.a:** el administrador ve en el detalle las descargas y las claves mostradas por el cliente (línea de tiempo y contador por entrega).
  6. **6.a:** «¿Algo no funciona? Escríbenos por WhatsApp» con el código ya escrito, si hay número de contacto capturado.
  7. **7.a:** nada extra; el administrador marca «Terminada».
- **Archivos:** —
- **Commit:** `[F3/B3.6] Entrega al cliente`

### 2026-12-16 18:05 · F3 · B3.6 · Entrega al cliente
- **Qué:** sección «Tus entregables» del ticket y retención de archivos, según las decisiones 1A, 2A, 3C (regla aprobada), 4A, 5A, 6A y 7A.
  - **Ticket:**
    - con «Por realizar» dice «Estamos preparando tus entregas»; con «Enviada» o «Terminada» muestra una fila por elemento (los componentes de un paquete, cada uno);
    - **archivo:** «Descargar» manda el token del ticket en un formulario POST con antifalsificación (nunca en la dirección); el servidor responde con un enlace firmado de 5 minutos (`/pedido/descarga/{firma}`, Data Protection con límite de tiempo). Al abrirlo se vuelve a leer el pedido (cancelado o corregido = no descarga) y se sirve como adjunto con `nosniff`, `no-store` y CSP `sandbox`;
    - **clave:** oculta, con «Mostrar» y «Copiar» (POST con antifalsificación, respuesta JSON `no-store`); al imprimir aparece «Consulta tu clave en el sitio»;
    - **enlace:** «Abrir» (`noopener noreferrer`) y «Copiar»;
    - «Disponible hasta…», «Ya no está disponible» y «¿Algo no funciona? Escríbenos por WhatsApp» con el código del pedido (ajuste `Support.WhatsApp`; si está vacío, no se muestra).
  - **Registro y límites:** nuevos eventos `Sales.DeliveryDownloaded`, `Sales.DeliveryKeyShown` y `Sales.DeliveryFileExpired`, sin el valor de la clave; límite «deliveries» de 30 por minuto por IP en las tres rutas.
  - **Retención (3C):**
    - 30 días hasta 50 MB y 5 archivos por pedido, 15 si pasa de alguno, contados desde el **último** paso a «Enviada» o «Cancelada» (detalle interno: si se corrige y se reenvía, el archivo nuevo tiene su plazo completo);
    - `DeliveryFileCleanupService` corre al arrancar (60 s) y cada 6 h: marca `FileExpiredAt`, borra el archivo y lo registra. Configurable en `DeliveryRetention` (`appsettings.json`); apagado en las pruebas;
    - las claves y los enlaces no se borran.
  - **Panel (5A):** por entrega, «Descargado por el cliente N veces» o «Mostrada al cliente N veces», «disponible hasta…» o «Archivo vencido el …» y el peso del archivo; la línea de tiempo incluye las acciones del cliente y los borrados; el encabezado de entregas resume el plazo.
  - **BD — script 015:**
    - `sales.Deliveries.SizeBytes` y `FileExpiredAt`;
    - `usp_Deliveries_Save` (`@SizeBytes`, quita la marca de vencido) y `usp_Orders_GetDetail` (devuelve las columnas nuevas), actualizados;
    - nuevos `usp_Deliveries_GetFileCandidates`, `usp_Deliveries_MarkFileExpired` y `usp_Orders_GetCustomerActivity`;
    - ajuste `Support.WhatsApp`.
  - **/dev/bloque/B3.6:** 3 *checks*: plazo de los archivos (solo lee, limpieza en seco), rutas protegidas (solo lee) y recorrido del cliente (escribe, protegido por DevWriteGuard).
  - **Verificación:**
    - 35 pruebas nuevas; suite completa 609/609;
    - en el navegador, pedido de invitado → pago → tres entregas → «Enviada» → «Mostrar» clave y descarga de 2.4 MB → el panel muestra el uso → archivo vencido simulado; en claro y oscuro, móvil y escritorio.
- **Archivos:**
  - **nuevos:** `scripts_db/historial/2026-12-16_015_F3-B3.6_entrega_cliente.sql`, `Infrastructure/Sales/{CustomerDeliveryService,DeliveryRetention,DeliveryFileCleanup}.cs`, `Infrastructure/DevChecks/B3_6_CustomerDeliveryChecks.cs`, `Views/Ticket/DownloadUnavailable.cshtml`, `wwwroot/js/ticket-deliveries.js`, `tests/.../B3_6_CustomerDeliveryTests.cs` y `B3_6_CustomerDeliveryUnitTests.cs`;
  - **modificados:** consolidados 01–03, `TicketController`, `Ticket/Index.cshtml`, `OrdersAdmin/Detail.cshtml`, `AdminOrderViewModels`, `CheckoutViewModels`, `SalesRepository`, `SalesDtos`, `OrderService`, `OrderAdminService`, `SalesServiceCollectionExtensions`, `SiteSettingsService`, `DevCatalog`, `site.css`, `site.js` (`window.av.copy`), `appsettings.json` y `appsettings.Test.json`.
- **Pendiente para el usuario:**
  - aplicar el script 015 en el hosting después del 014;
  - capturar `Support.WhatsApp` si quiere el enlace de soporte;
  - A-020 (respaldo de `almacen/llaves`) sigue abierto.
- **Observación:** `B2_7_CatalogAdminItemsOffersTests.Paquetes_CrearMoverYConflicto` falló una vez en la suite completa y pasó en las 4 corridas siguientes (intermitente, sin relación con B3.6).
- **Commit:** `[F3/B3.6] Entrega al cliente`

### 2026-12-16 18:40 · F3 · B3.6 · Revisión de BD, pendientes y avisos antes del cierre
- **Qué:** a petición del usuario, antes de cerrar B3.6 se revisaron la BD, los pendientes y los avisos.
  - **BD:**
    - `AppVentas` y `AppVentas_Test` tienen las 15 versiones (001–015);
    - se comparó la estructura (tablas, columnas, índices, *checks*), los datos del sistema (ajustes, permisos, roles, estados y transiciones) y el código de todos los SP: son iguales. Solo cambian comentarios de encabezado, por cómo se separa cada lote;
    - además, aplicar 001–015 a una BD vacía con la nueva herramienta da exactamente lo mismo que los consolidados.
  - **Pendientes de Pasos:** antes de B4.1 solo queda B1.7 (publicación de prueba), omitido por decisión del usuario el 2026-12-15.
  - **Prueba intermitente de B2.7:** `Paquetes_CrearMoverYConflicto` falló una vez y no se reprodujo en 8 corridas de B2.7, B3.4 y B3.6 (992 pruebas). El primer guardado sí funcionó (el orden se comprobó); el segundo no mostró el conflicto por una causa que no quedó registrada. Se agregó un diagnóstico al *assert* (estado, dirección final, título, aviso y errores de la página) para identificarla si vuelve a pasar. El procedimiento `usp_Bundles_Save` se revisó y es correcto.
  - **Avisos:**
    - **A-010 y A-017:** nueva `herramientas/aplicar-incrementales.ps1`. Al hosting le faltan 008–015.
    - **A-020:** nueva `herramientas/respaldar-llaves.ps1` (no guarda dentro del repositorio).
    - **A-001:** nota sobre la limpieza dentro de la app.
    - Los demás avisos abiertos dependen del usuario (A-002, A-003, A-005, A-009, A-014), del hosting o de bloques futuros (A-006, A-008, A-011, A-018); A-007 y A-015 son reglas permanentes. No hay nada más que se pueda resolver ahora.
- **Archivos:** `herramientas/aplicar-incrementales.ps1` y `herramientas/respaldar-llaves.ps1` (nuevos), `tests/.../B2_7_CatalogAdminItemsOffersTests.cs`, `memoria/04_avisos.md`, `CLAUDE.md` (comandos frecuentes).
- **Pruebas:** 609/609.
- **Commit:** `[F3/B3.6] Entrega al cliente`

### 2026-12-16 18:45 · F3 · B3.6 · Cierre
- **Qué:** el usuario pidió cerrar B3.6 tras la revisión y continuar con B4.1 en un chat nuevo. T3.6.1–T3.6.3 marcadas en Pasos; «Estado actual» → B4.1 (Registro e inicio de sesión de clientes). Con B3.6 se completa F3.
- **Pendientes que siguen (usuario):**
  - aplicar en el hosting 008–015 con `herramientas/aplicar-incrementales.ps1` (A-017);
  - ver en producción el transporte de `/dev/bloque/B3.5` (A-003);
  - capturar `Payment.*`, `Legal.PrivacyNotice` (A-009, se revisa en B4.1) y `Support.WhatsApp`;
  - respaldar `almacen/llaves` (A-020);
  - decidir la etiqueta `fase-3`.
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **BD:** script 015 (local y pruebas).
- **Pruebas:** 609/609; *checks* de B3.6 3/3 en Ok.
- **Commit:** `[F3/B3.6] Entrega al cliente`

### 2026-12-16 19:00 · F3 · Etiqueta de fase y estado del hosting
- **Qué:**
  - con aprobación del usuario se creó y subió la etiqueta anotada `fase-3` en `fd0a734` (`[F3/B3.6]`): «Fase 3 — Carrito y pedidos (B3.1–B3.6)»;
  - el usuario revisó el hosting con `herramientas/aplicar-incrementales.ps1 -SoloRevisar`: 15 versiones, al día (A-017);
  - confirmó que las llaves están respaldadas (A-020);
  - envió el aviso de prueba de `/dev/bloque/B3.5` y llegó; falta anotar el transporte (A-003);
  - decidió hacer la captura de ajustes (`Legal.PrivacyNotice`, `Payment.*`, `Support.WhatsApp`) dentro de B4.1 (A-009).
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **Commit:** `[F3] Etiqueta de fase y estado del hosting`

### 2026-12-16 19:25 · F4 · B4.1 · Registro e inicio de sesión de clientes (implementación)
- **Decisiones del usuario:** 1A (página mínima `/admin/configuracion` para Pagos, Legal y Soporte; B5.3 suma lo demás); 2A (un solo inicio de sesión en `/cuenta/entrar` para clientes y equipo); correo opcional y sin repetirse (el método principal será el teléfono con Telegram); 4A («Recordarme» 30 días); 5 (los pedidos de invitado no se vinculan solos: B4.4, A-008); 6 (pidió que Claude Code sugiera el texto del aviso de privacidad).
- **Qué:**
  - rutas de cuenta en `/cuenta`: `entrar`, `registro`, `salir`, `contrasena`. `/admin/entrar` y `/admin/contrasena` redirigen (conservan `returnUrl`); la cookie manda a `/cuenta/entrar`;
  - registro: nombre, teléfono (10 dígitos → E.164), correo opcional (minúsculas, único), contraseña con la política de B1.5 (**10 caracteres mínimo** por la decisión 5A de B1.5, no 8 como decía `05_instrucciones.md`), casilla obligatoria del aviso. Crea la cuenta con el rol Cliente y entra con «Recordarme». Duplicados: el error va en su campo (teléfono o correo). Límite por IP igual que entrar;
  - inicio de sesión público: «Recordarme» marcado por omisión (cookie persistente de `Auth:RememberMeDays` = 30 días, deslizante; sin marcar, termina al cerrar el navegador). Cambiar la contraseña conserva el tipo de sesión;
  - fusión del carrito de invitado (T4.1.4) en el inicio de sesión y en el registro (reutiliza `CartService.MergeAsync` de B3.2);
  - barra: «Entrar» (vuelve a la página actual) o menú de la cuenta con «Hola, {nombre}», Administración (con Admin.Access), Cambiar contraseña y Salir;
  - `/admin/configuracion` (Settings.Manage; menú activado): CLABE con dígito verificador, tarjeta con Luhn (se guardan solo dígitos), WhatsApp a 10 dígitos, textos con límite (4,000 el aviso; contador). Si algo falla no se guarda nada; solo se guarda lo que cambió;
  - `/privacidad`: una línea que empieza con «## » es un subtítulo;
  - el evento `Settings.Changed` ya no guarda el valor (solo clave y longitud), por la CLABE y la tarjeta (§1.8);
  - borrador del aviso de privacidad en `documentos/aviso_privacidad_borrador.txt` (2,986 caracteres, datos entre corchetes, no es asesoría legal; A-009).
- **BD:** `2026-12-16_016_F4-B4.1_registro_clientes.sql`: `auth.Users.FullName` y `PrivacyAcceptedAt`; nuevo `auth.usp_Users_Register` (rol Cliente fijo; 50004 por teléfono o correo repetido); `auth.usp_Users_GetSessionState` devuelve `FullName`; descripciones de `Legal.PrivacyNotice` y del rol Cliente. Consolidados 01–03 y protección de versión → 016. Aplicado en `AppVentas`; `AppVentas_Test` recreada; mismo código de SP en ambas. **Revertir:** `DROP PROCEDURE auth.usp_Users_Register`, restaurar `usp_Users_GetSessionState` de 02 anterior, `ALTER TABLE auth.Users DROP COLUMN FullName, PrivacyAcceptedAt`, borrar la fila 016 de `dbo.SchemaVersions`. **Hosting:** le falta 016 (A-017).
- **Checks** (`/dev/bloque/B4.1`): reglas del registro y de los ajustes; registro de punta a punta (usuario `__dev__`, se salta en el hosting); rutas de la cuenta; ajustes capturados (advertencia mientras falten el aviso o banco, titular y CLABE).
- **Archivos:** `Controllers/AccountController.cs`, `Infrastructure/Auth/{AccountService,AuthOptions,AuthServiceCollectionExtensions,MustChangePasswordMiddleware}.cs`, `Data/Repositories/AuthRepository.cs`, `Models/Dtos/AuthDtos.cs`, `Models/ViewModels/{AccountViewModels,AdminSettingsViewModels}.cs`, `Infrastructure/Settings/{SettingsEditor,SiteSettingsService,SettingsServiceCollectionExtensions}.cs`, `Areas/Admin/Controllers/SettingsAdminController.cs`, `Areas/Admin/Views/SettingsAdmin/Index.cshtml`, `Views/Account/{Login,Register,ChangePassword}.cshtml`, `Views/Shared/_AccountNav.cshtml`, `Views/Privacy/Index.cshtml`, `Infrastructure/Admin/AdminMenu.cs`, `Infrastructure/DevChecks/{B4_1_CustomerAccountChecks,DevCatalog}.cs`, `wwwroot/js/{account,admin-settings}.js`, `wwwroot/css/{site,admin}.css`, pruebas (`B4_1_*` nuevas; rutas `/cuenta` en `AppFactory`, B1.5, B1.6, B2.7 y B3.4), `scripts_db/…`, `documentos/aviso_privacidad_borrador.txt`.
- **Pruebas:** 649/649 (609 + 40 nuevas). Compilación sin advertencias nuevas. Revisión visual de `/cuenta/registro` en una instancia aparte (puerto 5199).
- **Commit:** `[F4/B4.1] Registro e inicio de sesión de clientes` (a petición del usuario; el bloque sigue en revisión hasta su confirmación).

### 2026-12-16 19:37 · F4 · B4.1 · Cierre
- **Qué:** el usuario revisó B4.1 y pidió cerrarlo. T4.1.1–T4.1.5 marcadas en Pasos; «Estado actual» → B4.2 (Perfil). La implementación ya está en `387f9c9` (subido a `origin/main`).
- **Pendientes que siguen (usuario):**
  - aplicar 016 en el hosting con `herramientas/aplicar-incrementales.ps1` (A-017);
  - capturar en `/admin/configuracion` el aviso de privacidad final (A-009, sigue abierto hasta entonces), los datos de pago y el WhatsApp de soporte;
  - anotar el transporte de `/dev/bloque/B3.5` en producción (A-003).
- **Archivos:** `memoria/03_pasos.md`, `memoria/02_cambios.md`.
- **Commit:** `[F4/B4.1] Cierre del bloque`
