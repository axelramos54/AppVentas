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

### {FECHA_INICIO} HH:mm · F0 · B0.1 · T0.1.2 · Memoria
- **Qué:** creación de la carpeta `memoria/` y de los 5 archivos de memoria a partir de `plantillas/`.
- **Archivos:** `memoria/01_contexto_general.md`, `memoria/02_cambios.md`, `memoria/03_pasos.md`, `memoria/04_avisos.md`, `memoria/05_instrucciones.md` (creados)
- **BD:** —
- **Por qué:** arranque del proyecto (prompt §8.1).
- **Cómo revertir:** eliminar la carpeta `memoria/`.
- **Commit:** —
