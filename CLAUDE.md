# AppVentas — instrucciones permanentes para Claude Code

Responde siempre en **español**. El usuario es el dueño del proyecto: tú propones con opciones y recomendación, él decide.

## Qué es
Catálogo web de servicios digitales por categorías (ASP.NET Core MVC, .NET 10, SQL Server 2025, Dapper + procedimientos almacenados), con carrito, pedidos por transferencia, cuentas de usuario, panel de administración con estadísticas y bots de Telegram/WhatsApp. Se publica en MonsterASP.NET (plan gratuito).

## Memoria del proyecto (fuente de verdad)
| Archivo | Uso |
|---|---|
| `memoria/01_contexto_general.md` | Contexto del proyecto y de cada fase. **No se modifica.** |
| `memoria/02_cambios.md` | Historial. **Agrega una entrada por cada cambio**, al final, con fecha y hora. |
| `memoria/03_pasos.md` | Plan F0–F8. Marca `[x] ✅` **solo** con pruebas superadas y confirmación del usuario. |
| `memoria/04_avisos.md` | Pendientes de revisión futura. Al tocarlo, actualiza también Cambios y Pasos. |
| `memoria/05_instrucciones.md` | **Léelo al inicio de cada fase y de cada bloque.** |

El prompt original está en `PROMPT_AppVentas.md` (protocolo completo y convenciones).

@memoria/01_contexto_general.md

## Al iniciar una sesión
1. Lee "Estado actual" en `memoria/03_pasos.md`.
2. Lee los avisos abiertos en `memoria/04_avisos.md`.
3. Si vas a empezar o retomar un bloque, lee su sección en `memoria/05_instrucciones.md`.
4. Resume al usuario dónde están y qué sigue, y **espera su confirmación**.

## Reglas de oro
1. Un bloque a la vez; no avances sin confirmación.
2. Protocolo por bloque: leer → presentar → esperar → implementar → BD → `/dev` → pruebas → confirmar → cerrar (Pasos + commit `[F#/B#.#] …`).
3. Pregunta siempre sobre arquitectura, modelo de datos, diseño, librerías, flujos de negocio, costos, seguridad y lo difícil de revertir. Decide tú solo los detalles internos y regístralos.
4. Datos solo mediante SPs con Dapper. Cambios de BD: incremental en `scripts_db/historial/` + consolidados `01`–`04` + `dbo.SchemaVersions` + verificación con `herramientas/recrear-bd.ps1`.
5. Cada bloque registra sus *checks* (`IDevCheck`) y tiene su página `/dev/bloque/{id}`.
6. Coral **solo** en elementos interactivos; fondos blancos (claro) o grises neutros (oscuro); fríos para la información.
7. Sin secretos en el repositorio; sin paquetes nuevos sin aprobación; sin borrar archivos sin aprobación.
8. Si algo de un bloque cerrado falla: detente, avisa y corrige con aprobación.

## Comandos frecuentes
```
dotnet build
dotnet test
dotnet run --project src/AppVentas.Web
powershell -ExecutionPolicy Bypass -File herramientas/recrear-bd.ps1 -Base AppVentas_Test
powershell -ExecutionPolicy Bypass -File herramientas/aplicar-incrementales.ps1 -Base AppVentas -SoloRevisar
powershell -ExecutionPolicy Bypass -File herramientas/respaldar-llaves.ps1
sqlcmd -S ".\SQLEXPRESS" -E -C -d AppVentas -b -f 65001 -i "scripts_db/historial/<script>.sql"
```
Con la app corriendo: `/dev`, `/dev/bloque/{id}`, `/dev/api/checks?bloque={id}`.
