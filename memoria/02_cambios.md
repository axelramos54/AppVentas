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
- **Commit:** —

### 2026-12-05 23:53 · F0 · B0.1 · T0.1.1–T0.1.3 · Memoria
- **Qué:** creación de la carpeta `memoria/` y de los 5 archivos de memoria a partir de `plantillas/` (con `{FECHA_INICIO}` = 2026-12-05), y de `CLAUDE.md` en la raíz desde `plantillas/CLAUDE_raiz.md`. `PROMPT_AppVentas.md` y `plantillas/` quedan en la raíz como referencia, sin modificar.
- **Archivos:** `memoria/01_contexto_general.md`, `memoria/02_cambios.md`, `memoria/03_pasos.md`, `memoria/04_avisos.md`, `memoria/05_instrucciones.md`, `CLAUDE.md` (creados)
- **BD:** —
- **Por qué:** arranque del proyecto (prompt §8.1), tareas T0.1.1–T0.1.3.
- **Cómo revertir:** eliminar la carpeta `memoria/` y `CLAUDE.md`.
- **Commit:** —

### 2026-12-05 23:53 · F0 · B0.1 · — · Memoria
- **Qué:** se aplica la decisión `scripts_db/`: texto de T0.3.7 en Pasos, ruta en las reglas de oro y en los comandos frecuentes de `CLAUDE.md`. Se agregan en `05_instrucciones.md` (F0) las decisiones aprobadas que ajustan el prompt §8.
- **Archivos:** `memoria/03_pasos.md`, `CLAUDE.md`, `memoria/05_instrucciones.md` (modificados)
- **BD:** —
- **Por qué:** decisión del usuario (entrada anterior).
- **Cómo revertir:** volver a `scripts bd/` en esos tres archivos y quitar el bloque de decisiones de F0.
- **Commit:** —

### 2026-12-05 23:53 · F0 · B0.1 · T0.3.7 · Aviso
- **Qué:** nuevo aviso A-015: el contexto general y el prompt dicen `scripts bd/`, pero la carpeta real es `scripts_db/`. T0.3.7 marcada con `⚠️ A-015`.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md` (modificados)
- **BD:** —
- **Por qué:** el contexto general es inmutable; la discrepancia se documenta en Avisos (prompt §5.2).
- **Cómo revertir:** eliminar A-015 y su marca en T0.3.7.
- **Commit:** —

### 2026-12-05 23:55 · F0 · B0.1 · T0.1.1–T0.1.4 · Memoria
- **Qué:** cierre de B0.1 confirmado por el usuario: tareas marcadas ✅ y "Estado actual" actualizado (siguiente: B0.2).
- **Archivos:** `memoria/03_pasos.md` (modificado)
- **BD:** —
- **Por qué:** confirmación del usuario (prompt §6.9). Sin commit propio por la excepción de F0.
- **Cómo revertir:** desmarcar T0.1.1–T0.1.4 y restaurar "Estado actual".
- **Commit:** — (entra en el commit de B0.3)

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
- **Commit:** —

### 2026-12-06 00:33 · F0 · B0.2 · T0.2.2–T0.2.3 · Decisión
- **Qué:** versión de SQL Server local. Opciones: A) actualizar `SQLEXPRESS` a 2025, B) instancia nueva 2025, C) quedarse en 2022 con compatibilidad 160. El usuario desinstaló 2022 e instaló **SQL Server 2025 Express** en `.\SQLEXPRESS` (equivalente a A, sin conservar bases anteriores).
- **Archivos:** —
- **BD:** — (instancia nueva, solo bases del sistema)
- **Por qué:** A-012.
- **Cómo revertir:** —
- **Commit:** —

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
- **Commit:** —

### 2026-12-06 00:33 · F0 · B0.2 · — · Aviso
- **Qué:** A-012 resuelto y movido a "Avisos resueltos"; marcas `⚠️ A-012` → `☑️ A-012` en B0.2, B1.1 y B7.1. La comparación de intercalación con el hosting queda anotada para B1.7/B7.1.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md` (modificados)
- **BD:** —
- **Por qué:** SQL Server local = 2025, igual que el hosting.
- **Cómo revertir:** regresar A-012 a "Abierto" y restaurar las marcas.
- **Commit:** —

### 2026-12-06 00:37 · F0 · B0.2 · T0.2.1–T0.2.4 · Memoria
- **Qué:** cierre de B0.2 confirmado por el usuario: tareas marcadas ✅ y "Estado actual" actualizado (siguiente: B0.3).
- **Archivos:** `memoria/03_pasos.md` (modificado)
- **BD:** —
- **Por qué:** confirmación del usuario. Sin commit propio por la excepción de F0.
- **Cómo revertir:** desmarcar T0.2.1–T0.2.4 y restaurar "Estado actual".
- **Commit:** — (entra en el commit de B0.3)

### 2026-12-06 00:37 · F0 · B0.3 · T0.3.1–T0.3.3 · Creación
- **Qué:** repositorio Git (rama `main`, sin commits todavía), `.gitignore` de .NET + exclusiones (`src/AppVentas.Web/almacen/*`, `appsettings.Local.json`, `*.local.json`, `.claude/settings.local.json`). Solución `AppVentas.slnx` (formato del SDK 10), `src/AppVentas.Web` (MVC, net10.0) y `tests/AppVentas.Tests` (xUnit, con referencia a la web). Estructura de carpetas del prompt §8.3 con `.gitkeep`.
- **Archivos:** `.gitignore`, `AppVentas.slnx`, `src/AppVentas.Web/**` (plantilla), `tests/AppVentas.Tests/AppVentas.Tests.csproj` (creados); `.gitkeep` en Areas/Admin, Areas/Dev, Controllers/Api, Data/Repositories, Services, Models/Entities, Models/ViewModels, Models/Dtos, Infrastructure/Auth, Infrastructure/Logging, Infrastructure/DevChecks, Hubs, almacen, scripts_db/historial (creados)
- **BD:** —
- **Por qué:** T0.3.1–T0.3.3.
- **Cómo revertir:** borrar `.git/`, `.gitignore`, `AppVentas.slnx`, `src/` y `tests/`.
- **Commit:** —

### 2026-12-06 00:37 · F0 · B0.3 · T0.3.4–T0.3.5 · Configuración
- **Qué:** paquetes preaprobados en la web: `Dapper` 2.1.100 y `Microsoft.Data.SqlClient` 8.0.0. LibMan CLI 3.0.114 como herramienta local (`dotnet-tools.json`). `libman.json` (proveedor jsDelivr): `bootstrap-icons@1.13.2`, `@microsoft/signalr@10.0.0` (misma versión mayor que .NET 10), `chart.js@4.6.2`, `@fontsource-variable/inter@5.3.0` (latin y latin-ext, normal e itálica, + `LICENSE` OFL en `wwwroot/fonts/inter/`, A-013). Las librerías se versionan en Git como las de la plantilla.
- **Archivos:** `dotnet-tools.json`, `src/AppVentas.Web/libman.json`, `src/AppVentas.Web/wwwroot/lib/{bootstrap-icons,microsoft-signalr,chartjs}/**`, `src/AppVentas.Web/wwwroot/fonts/inter/**` (creados); `src/AppVentas.Web/AppVentas.Web.csproj` (modificado)
- **BD:** —
- **Por qué:** T0.3.4–T0.3.5; decisiones del 2026-12-05.
- **Cómo revertir:** `dotnet remove package`, borrar `libman.json`, las carpetas de librerías y `dotnet-tools.json`.
- **Commit:** —

### 2026-12-06 00:37 · F0 · B0.3 · T0.3.6 · Configuración
- **Qué:** `user-secrets` inicializado; `ConnectionStrings:AppVentas` local guardada ahí (Windows auth, BD `AppVentas`). `appsettings.json`: `ConnectionStrings:AppVentas` vacía, `Regional` (`es-MX`, `America/Mexico_City`, `MXN`) y `Storage:RootPath = almacen`. `Program.cs`: cultura por defecto y `UseRequestLocalization` con es-MX; `public partial class Program` para pruebas de integración. Pruebas: `appsettings.Test.json` (apunta a `AppVentas_Test`, sin secretos, copiado a la salida); `RegionalSettingsTests` (zona horaria y formato de moneda) reemplaza a `UnitTest1.cs` de la plantilla.
- **Archivos:** `src/AppVentas.Web/appsettings.json`, `src/AppVentas.Web/Program.cs`, `src/AppVentas.Web/AppVentas.Web.csproj` (`UserSecretsId`), `tests/AppVentas.Tests/AppVentas.Tests.csproj` (modificados); `tests/AppVentas.Tests/appsettings.Test.json`, `tests/AppVentas.Tests/RegionalSettingsTests.cs` (creados); `tests/AppVentas.Tests/UnitTest1.cs` (eliminado, archivo de plantilla)
- **BD:** —
- **Por qué:** T0.3.6, A-007.
- **Cómo revertir:** `dotnet user-secrets clear`, restaurar los archivos de la plantilla.
- **Commit:** —

### 2026-12-06 00:37 · F0 · B0.3 · T0.3.7 · Creación
- **Qué:** `scripts_db/00`–`04` con encabezado (sin objetos) y `historial/`; esqueleto de `herramientas/recrear-bd.ps1` (parámetros `-Servidor`, `-Base`, `-SinDemo`, `-Forzar`; lista los scripts y no ejecuta nada; UTF-8 con BOM para PowerShell 5.1). Probado: corre y termina con código 0.
- **Archivos:** `scripts_db/00_crear_bd.sql`, `scripts_db/01_base_de_datos.sql`, `scripts_db/02_procedimientos.sql`, `scripts_db/03_datos_iniciales.sql`, `scripts_db/04_datos_demo.sql`, `herramientas/recrear-bd.ps1` (creados)
- **BD:** —
- **Por qué:** T0.3.7, A-015.
- **Cómo revertir:** borrar `scripts_db/` y `herramientas/`.
- **Commit:** —

### 2026-12-06 00:37 · F0 · B0.3 · T0.3.8 · Aviso
- **Qué:** `dotnet build` correcto (0 advertencias, 0 errores), pero **Smart App Control** de Windows (estado 1 = activo) bloquea la carga de `AppVentas.Tests.dll` y la ejecución de `AppVentas.Web.exe` ("An Application Control policy has blocked this file", 0x800711C7). No se puede ejecutar la app ni `dotnet test`. Nuevo aviso A-016; T0.3.8 marcada con `⚠️ A-016`.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md` (modificados)
- **BD:** —
- **Por qué:** bloqueo del entorno; la decisión es del usuario (configuración de seguridad del sistema).
- **Cómo revertir:** —
- **Commit:** —

### 2026-12-06 00:46 · F0 · B0.3 · T0.3.1 · Decisión
- **Qué:** repositorio remoto. Opciones: GitHub / solo local → GitHub: `https://github.com/axelramos54/AppVentas` (configurado como `origin`; estaba vacío). El usuario configuró su identidad de Git (`user.name`, `user.email`).
- **Archivos:** — (configuración de `.git/`)
- **BD:** —
- **Por qué:** T0.3.1; regla de Git §1.12 (push después de cada commit confirmado).
- **Cómo revertir:** `git remote remove origin`.
- **Commit:** —

### 2026-12-06 00:46 · F0 · B0.3 · T0.3.8 · Aviso
- **Qué:** A-016 resuelto (el usuario desactivó Smart App Control) y movido a "Avisos resueltos"; T0.3.8 marcada `☑️ A-016`. Ronda de pruebas: `dotnet build` 0 advertencias / 0 errores; `dotnet test` 2/2 correctas; `dotnet run` → `http://localhost:5193` responde 200 ("Home Page - AppVentas.Web") y sirve Inter (licencia), Bootstrap Icons, SignalR y Chart.js con 200.
- **Archivos:** `memoria/04_avisos.md`, `memoria/03_pasos.md` (modificados)
- **BD:** —
- **Por qué:** T0.3.8.
- **Cómo revertir:** —
- **Commit:** —

### 2026-12-06 00:47 · F0 · B0.3 · T0.3.1–T0.3.9 · Memoria
- **Qué:** cierre de B0.3 y de la Fase 0 confirmado por el usuario: tareas marcadas ✅, "Estado actual" actualizado (siguiente: B1.1). Commit `[F0/B0.3] Plantilla base MVC` (incluye B0.1 y B0.2), etiqueta `fase-0` y push a `origin`.
- **Archivos:** `memoria/03_pasos.md` (modificado)
- **BD:** —
- **Por qué:** confirmación del usuario (prompt §6.9 y §7).
- **Cómo revertir:** desmarcar T0.3.1–T0.3.9; `git tag -d fase-0`.
- **Commit:** ver entrada siguiente (hash agregado tras el commit).
