/* 00_crear_bd.sql · F0/B0.3 · 2026-12-06 · actualizado F3/B3.3 · 2026-12-16
   Crea la base de datos indicada en la variable de sqlcmd NombreBD (si no existe).
   Uso: sqlcmd -S ".\SQLEXPRESS" -E -C -b -f 65001 -v NombreBD="AppVentas" -i "scripts_db/00_crear_bd.sql"
   No se ejecuta en el hosting: allí la BD se crea desde el panel (A-010).
   Sin intercalación forzada: hereda la del servidor, igual que en el hosting (decisión B1.1).
   AUTO_CLOSE OFF (B3.3): SQL Server Express lo activa en las BD nuevas; cerrar y reabrir la BD vacía su caché y la hace lenta. */

IF DB_ID(N'$(NombreBD)') IS NULL
BEGIN
    CREATE DATABASE [$(NombreBD)];
    PRINT N'Base de datos $(NombreBD) creada.';
END
ELSE
    PRINT N'La base de datos $(NombreBD) ya existe.';
GO

-- AUTO_CLOSE desactivado también en una BD que ya existía (re-ejecutable).
IF DATABASEPROPERTYEX(N'$(NombreBD)', N'IsAutoClose') = 1
BEGIN
    ALTER DATABASE [$(NombreBD)] SET AUTO_CLOSE OFF;
    PRINT N'AUTO_CLOSE desactivado en $(NombreBD).';
END
GO
