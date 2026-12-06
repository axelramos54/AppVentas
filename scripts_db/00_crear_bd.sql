/* 00_crear_bd.sql · F0/B0.3 · 2026-12-06
   Crea la base de datos indicada en la variable de sqlcmd $(NombreBD).
   Uso: sqlcmd -S ".\SQLEXPRESS" -E -C -b -f 65001 -v NombreBD="AppVentas" -i "scripts_db/00_crear_bd.sql"
   No se ejecuta en el hosting: allí la BD se crea desde el panel (A-010).
   Se completa en B1.1. */

