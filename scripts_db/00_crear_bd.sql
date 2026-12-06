/* 00_crear_bd.sql · F0/B0.3 · 2026-12-06 · actualizado F1/B1.1 · 2026-12-06
   Crea la base de datos indicada en la variable de sqlcmd NombreBD (si no existe).
   Uso: sqlcmd -S ".\SQLEXPRESS" -E -C -b -f 65001 -v NombreBD="AppVentas" -i "scripts_db/00_crear_bd.sql"
   No se ejecuta en el hosting: allí la BD se crea desde el panel (A-010).
   Sin intercalación forzada: hereda la del servidor, igual que en el hosting (decisión B1.1). */

IF DB_ID(N'$(NombreBD)') IS NULL
BEGIN
    CREATE DATABASE [$(NombreBD)];
    PRINT N'Base de datos $(NombreBD) creada.';
END
ELSE
    PRINT N'La base de datos $(NombreBD) ya existe.';
GO
