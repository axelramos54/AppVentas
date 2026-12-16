/* 04_datos_demo.sql · F0/B0.3 · 2026-12-06 · actualizado F2/B2.6 · 2026-12-16
   Datos ficticios para pruebas locales y AppVentas_Test.
   NUNCA se ejecuta en producción (A-010, A-011).
   B2.1: 4 categorías (Películas, Música, Programas, Aplicaciones) con atributos, botones y 48 elementos
   cada una, generados de forma determinista a partir de listas de palabras inventadas (sin marcas ni
   títulos reales). Sin imágenes: el sitio dibuja un marcador (decisión 6A). Re-ejecutable: una categoría
   que ya existe (por slug) no se toca.
   B2.6: promociones y paquetes de ejemplo (una vencida para probar que no se muestra); solo si la categoría no tiene. */

SET NOCOUNT ON;
SET XACT_ABORT ON;
GO

/* ===== Definición ===== */

DECLARE @Cats TABLE (Slug NVARCHAR(100), Name NVARCHAR(100), Description NVARCHAR(500), SortOrder INT, GridSize CHAR(1),
                     DeliveryType NVARCHAR(10), PriceBase DECIMAL(10,2), Noun NVARCHAR(40));
INSERT INTO @Cats VALUES
    (N'peliculas',    N'Películas',    N'Cine para cada momento: estrenos, clásicos y series completas.',           1, 'L', N'Link', 59, N'Película ficticia'),
    (N'musica',       N'Música',       N'Álbumes y discografías en alta calidad.',                                   2, 'M', N'File', 39, N'Álbum ficticio'),
    (N'programas',    N'Programas',    N'Herramientas para tu computadora: diseño, oficina, audio y más.',          3, 'M', N'Key',  149, N'Programa ficticio'),
    (N'aplicaciones', N'Aplicaciones', N'Apps para tu teléfono: productividad, salud, finanzas y entretenimiento.', 4, 'S', N'Key',  29, N'Aplicación ficticia');

-- Nombres: 8 primeras partes × 6 segundas = 48 elementos por categoría.
DECLARE @NameA TABLE (Cat NVARCHAR(100), n INT, Name NVARCHAR(60), Slug NVARCHAR(60));
INSERT INTO @NameA VALUES
    (N'peliculas',0,N'Sombras',N'sombras'),(N'peliculas',1,N'Ecos',N'ecos'),(N'peliculas',2,N'Reflejos',N'reflejos'),(N'peliculas',3,N'Senderos',N'senderos'),
    (N'peliculas',4,N'Latidos',N'latidos'),(N'peliculas',5,N'Mareas',N'mareas'),(N'peliculas',6,N'Susurros',N'susurros'),(N'peliculas',7,N'Fragmentos',N'fragmentos'),
    (N'musica',0,N'Horizonte',N'horizonte'),(N'musica',1,N'Neón',N'neon'),(N'musica',2,N'Vértigo',N'vertigo'),(N'musica',3,N'Eco',N'eco'),
    (N'musica',4,N'Prisma',N'prisma'),(N'musica',5,N'Pulso',N'pulso'),(N'musica',6,N'Viaje',N'viaje'),(N'musica',7,N'Paisaje',N'paisaje'),
    (N'programas',0,N'Nimbo',N'nimbo'),(N'programas',1,N'Kora',N'kora'),(N'programas',2,N'Vexel',N'vexel'),(N'programas',3,N'Lumo',N'lumo'),
    (N'programas',4,N'Trazo',N'trazo'),(N'programas',5,N'Orbe',N'orbe'),(N'programas',6,N'Pixa',N'pixa'),(N'programas',7,N'Zenda',N'zenda'),
    (N'aplicaciones',0,N'Mapi',N'mapi'),(N'aplicaciones',1,N'Notix',N'notix'),(N'aplicaciones',2,N'Fitro',N'fitro'),(N'aplicaciones',3,N'Calmo',N'calmo'),
    (N'aplicaciones',4,N'Rutia',N'rutia'),(N'aplicaciones',5,N'Ahorrix',N'ahorrix'),(N'aplicaciones',6,N'Lexi',N'lexi'),(N'aplicaciones',7,N'Foco',N'foco');

DECLARE @NameB TABLE (Cat NVARCHAR(100), n INT, Name NVARCHAR(60), Slug NVARCHAR(60));
INSERT INTO @NameB VALUES
    (N'peliculas',0,N'de Ámbar',N'de-ambar'),(N'peliculas',1,N'del Norte',N'del-norte'),(N'peliculas',2,N'de Cristal',N'de-cristal'),
    (N'peliculas',3,N'de Medianoche',N'de-medianoche'),(N'peliculas',4,N'del Valle',N'del-valle'),(N'peliculas',5,N'de Papel',N'de-papel'),
    (N'musica',0,N'Nocturno',N'nocturno'),(N'musica',1,N'Interior',N'interior'),(N'musica',2,N'Lejano',N'lejano'),
    (N'musica',3,N'Infinito',N'infinito'),(N'musica',4,N'Sereno',N'sereno'),(N'musica',5,N'Austral',N'austral'),
    (N'programas',0,N'Studio',N'studio'),(N'programas',1,N'Pro',N'pro'),(N'programas',2,N'Editor',N'editor'),
    (N'programas',3,N'Lab',N'lab'),(N'programas',4,N'Manager',N'manager'),(N'programas',5,N'Suite',N'suite'),
    (N'aplicaciones',0,N'Go',N'go'),(N'aplicaciones',1,N'Plus',N'plus'),(N'aplicaciones',2,N'Lite',N'lite'),
    (N'aplicaciones',3,N'Pocket',N'pocket'),(N'aplicaciones',4,N'Max',N'max'),(N'aplicaciones',5,N'Duo',N'duo');

-- Atributos. Picks: valores por elemento; Step: salto en la lista para variar las combinaciones.
DECLARE @Attrs TABLE (Cat NVARCHAR(100), [Key] NVARCHAR(50), Label NVARCHAR(100), DataType NVARCHAR(10),
                      IsFilterable BIT, IsMultiValue BIT, SortOrder INT, Picks INT, Step INT);
INSERT INTO @Attrs VALUES
    (N'peliculas',N'director',N'Director',N'Text',1,0,1,1,5),
    (N'peliculas',N'actors',N'Reparto',N'Text',1,1,2,2,7),
    (N'peliculas',N'genre',N'Género',N'Text',1,0,3,1,1),
    (N'peliculas',N'year',N'Año',N'Year',0,0,4,1,1),
    (N'peliculas',N'quality',N'Calidad',N'Text',1,0,5,1,1),
    (N'musica',N'artist',N'Artista',N'Text',1,1,1,1,5),
    (N'musica',N'genre',N'Género',N'Text',1,0,2,1,1),
    (N'musica',N'year',N'Año',N'Year',0,0,3,1,1),
    (N'musica',N'format',N'Formato',N'Text',1,0,4,1,1),
    (N'programas',N'developer',N'Desarrollador',N'Text',1,0,1,1,5),
    (N'programas',N'category',N'Tipo',N'Text',1,0,2,1,1),
    (N'programas',N'year',N'Versión (año)',N'Year',0,0,3,1,1),
    (N'programas',N'platform',N'Sistema',N'Text',1,1,4,1,1),
    (N'aplicaciones',N'developer',N'Desarrollador',N'Text',1,0,1,1,5),
    (N'aplicaciones',N'category',N'Tipo',N'Text',1,0,2,1,1),
    (N'aplicaciones',N'year',N'Año',N'Year',0,0,3,1,1),
    (N'aplicaciones',N'platform',N'Sistema',N'Text',1,1,4,1,1);

-- Valores posibles por atributo (personas y empresas inventadas). El año se calcula.
DECLARE @Vals TABLE (Cat NVARCHAR(100), [Key] NVARCHAR(50), n INT, Value NVARCHAR(200));
INSERT INTO @Vals VALUES
    (N'peliculas',N'director',0,N'Ana Ríos'),(N'peliculas',N'director',1,N'Bruno Salas'),(N'peliculas',N'director',2,N'Carla Méndez'),
    (N'peliculas',N'director',3,N'Diego Varela'),(N'peliculas',N'director',4,N'Elena Prado'),(N'peliculas',N'director',5,N'Fabián Olmos'),
    (N'peliculas',N'actors',0,N'Gael Ortiz'),(N'peliculas',N'actors',1,N'Inés Robles'),(N'peliculas',N'actors',2,N'Julián Ferro'),
    (N'peliculas',N'actors',3,N'Lucía Andrade'),(N'peliculas',N'actors',4,N'Mateo Cuevas'),(N'peliculas',N'actors',5,N'Nora Ibarra'),
    (N'peliculas',N'actors',6,N'Óscar Lemus'),(N'peliculas',N'actors',7,N'Paula Serna'),(N'peliculas',N'actors',8,N'Ramiro Tapia'),
    (N'peliculas',N'genre',0,N'Drama'),(N'peliculas',N'genre',1,N'Comedia'),(N'peliculas',N'genre',2,N'Acción'),
    (N'peliculas',N'genre',3,N'Ciencia ficción'),(N'peliculas',N'genre',4,N'Animación'),(N'peliculas',N'genre',5,N'Documental'),
    (N'peliculas',N'quality',0,N'HD'),(N'peliculas',N'quality',1,N'4K'),
    (N'musica',N'artist',0,N'Los Faros'),(N'musica',N'artist',1,N'Marina Vela'),(N'musica',N'artist',2,N'Trío Alcance'),
    (N'musica',N'artist',3,N'Sol de Agosto'),(N'musica',N'artist',4,N'Tomás Brena'),(N'musica',N'artist',5,N'Ciudad Satélite'),
    (N'musica',N'artist',6,N'Valeria Luna'),
    (N'musica',N'genre',0,N'Pop'),(N'musica',N'genre',1,N'Rock'),(N'musica',N'genre',2,N'Electrónica'),
    (N'musica',N'genre',3,N'Jazz'),(N'musica',N'genre',4,N'Regional'),(N'musica',N'genre',5,N'Clásica'),
    (N'musica',N'format',0,N'MP3'),(N'musica',N'format',1,N'FLAC'),
    (N'programas',N'developer',0,N'Estudio Cumbre'),(N'programas',N'developer',1,N'Nodo Software'),(N'programas',N'developer',2,N'Brújula Labs'),
    (N'programas',N'developer',3,N'Taller Binario'),(N'programas',N'developer',4,N'Puerto Digital'),
    (N'programas',N'category',0,N'Diseño'),(N'programas',N'category',1,N'Oficina'),(N'programas',N'category',2,N'Audio'),
    (N'programas',N'category',3,N'Video'),(N'programas',N'category',4,N'Utilidades'),(N'programas',N'category',5,N'Desarrollo'),
    (N'programas',N'platform',0,N'Windows'),(N'programas',N'platform',1,N'Mac'),
    (N'aplicaciones',N'developer',0,N'Apps del Sur'),(N'aplicaciones',N'developer',1,N'Bit Colibrí'),(N'aplicaciones',N'developer',2,N'Ola Móvil'),
    (N'aplicaciones',N'developer',3,N'Pixel Norte'),(N'aplicaciones',N'developer',4,N'Raíz Apps'),
    (N'aplicaciones',N'category',0,N'Productividad'),(N'aplicaciones',N'category',1,N'Salud'),(N'aplicaciones',N'category',2,N'Finanzas'),
    (N'aplicaciones',N'category',3,N'Educación'),(N'aplicaciones',N'category',4,N'Entretenimiento'),(N'aplicaciones',N'category',5,N'Viajes'),
    (N'aplicaciones',N'platform',0,N'Android'),(N'aplicaciones',N'platform',1,N'iOS');

-- Botones por categoría (Config según el tipo). Promociones y Arma tu paquete quedan apagados hasta B2.6.
DECLARE @Acts TABLE (Cat NVARCHAR(100), TypeCode NVARCHAR(30), Label NVARCHAR(60), Icon NVARCHAR(60), IsEnabled BIT, SortOrder INT, Config NVARCHAR(1000));
INSERT INTO @Acts VALUES
    (N'peliculas',N'Creator',N'Director',N'bi-camera-reels',1,1,N'{"attribute":"director"}'),
    (N'peliculas',N'Creator',N'Reparto',N'bi-people',1,2,N'{"attribute":"actors"}'),
    (N'peliculas',N'Genre',N'Género',N'bi-tags',1,3,N'{"attribute":"genre"}'),
    (N'peliculas',N'Collections',N'Series completas',N'bi-collection-play',1,4,NULL),
    (N'peliculas',N'New',N'Estrenos',N'bi-stars',1,5,N'{"attribute":"year"}'),
    (N'peliculas',N'Format',N'Calidad',N'bi-badge-4k',1,6,N'{"attribute":"quality"}'),
    (N'peliculas',N'Popular',N'Más pedidas',N'bi-graph-up-arrow',1,7,NULL),
    (N'peliculas',N'Promotions',N'Promociones',N'bi-percent',0,8,NULL),
    (N'peliculas',N'Bundle',N'Arma tu paquete',N'bi-box-seam',0,9,NULL),
    (N'peliculas',N'Recommend',N'Recomiéndame algo',N'bi-magic',1,10,N'{"count":3}'),
    (N'musica',N'Creator',N'Artista',N'bi-mic',1,1,N'{"attribute":"artist"}'),
    (N'musica',N'Genre',N'Género',N'bi-tags',1,2,N'{"attribute":"genre"}'),
    (N'musica',N'Collections',N'Discografías',N'bi-collection',1,3,NULL),
    (N'musica',N'New',N'Lanzamientos',N'bi-stars',1,4,N'{"attribute":"year"}'),
    (N'musica',N'Format',N'Formato',N'bi-file-music',1,5,N'{"attribute":"format"}'),
    (N'musica',N'Popular',N'Más pedidos',N'bi-graph-up-arrow',1,6,NULL),
    (N'musica',N'Promotions',N'Promociones',N'bi-percent',0,7,NULL),
    (N'musica',N'Bundle',N'Arma tu paquete',N'bi-box-seam',0,8,NULL),
    (N'musica',N'Recommend',N'Recomiéndame algo',N'bi-magic',1,9,N'{"count":3}'),
    (N'programas',N'Creator',N'Desarrollador',N'bi-building',1,1,N'{"attribute":"developer"}'),
    (N'programas',N'Genre',N'Tipo',N'bi-grid',1,2,N'{"attribute":"category"}'),
    (N'programas',N'Collections',N'Suites',N'bi-collection',1,3,NULL),
    (N'programas',N'New',N'Nuevas versiones',N'bi-stars',1,4,N'{"attribute":"year"}'),
    (N'programas',N'Format',N'Sistema',N'bi-laptop',1,5,N'{"attribute":"platform"}'),
    (N'programas',N'Popular',N'Más pedidos',N'bi-graph-up-arrow',1,6,NULL),
    (N'programas',N'Promotions',N'Promociones',N'bi-percent',0,7,NULL),
    (N'programas',N'Bundle',N'Arma tu paquete',N'bi-box-seam',0,8,NULL),
    (N'programas',N'Recommend',N'Recomiéndame algo',N'bi-magic',1,9,N'{"count":3}'),
    (N'aplicaciones',N'Creator',N'Desarrollador',N'bi-building',1,1,N'{"attribute":"developer"}'),
    (N'aplicaciones',N'Genre',N'Tipo',N'bi-grid',1,2,N'{"attribute":"category"}'),
    (N'aplicaciones',N'Collections',N'Packs',N'bi-collection',1,3,NULL),
    (N'aplicaciones',N'New',N'Novedades',N'bi-stars',1,4,N'{"attribute":"year"}'),
    (N'aplicaciones',N'Format',N'Sistema',N'bi-phone',1,5,N'{"attribute":"platform"}'),
    (N'aplicaciones',N'Popular',N'Más pedidas',N'bi-graph-up-arrow',1,6,NULL),
    (N'aplicaciones',N'Promotions',N'Promociones',N'bi-percent',0,7,NULL),
    (N'aplicaciones',N'Bundle',N'Arma tu paquete',N'bi-box-seam',0,8,NULL),
    (N'aplicaciones',N'Recommend',N'Recomiéndame algo',N'bi-magic',1,9,N'{"count":3}');

/* ===== Carga (solo las categorías que no existen) ===== */

DECLARE @New TABLE (Slug NVARCHAR(100));
INSERT INTO @New SELECT c.Slug FROM @Cats c WHERE NOT EXISTS (SELECT 1 FROM catalog.Categories x WHERE x.Slug = c.Slug);

BEGIN TRANSACTION;

INSERT INTO catalog.Categories (Name, Slug, Description, SortOrder, GridSize)
SELECT c.Name, c.Slug, c.Description, c.SortOrder, c.GridSize
FROM @Cats c JOIN @New n ON n.Slug = c.Slug;

INSERT INTO catalog.CategoryAttributes (CategoryId, [Key], Label, DataType, IsFilterable, IsMultiValue, SortOrder)
SELECT k.Id, a.[Key], a.Label, a.DataType, a.IsFilterable, a.IsMultiValue, a.SortOrder
FROM @Attrs a JOIN @New n ON n.Slug = a.Cat JOIN catalog.Categories k ON k.Slug = a.Cat;

INSERT INTO catalog.CategoryActions (CategoryId, ActionTypeId, Label, Icon, IsEnabled, SortOrder, Config)
SELECT k.Id, t.Id, a.Label, a.Icon, a.IsEnabled, a.SortOrder, a.Config
FROM @Acts a JOIN @New n ON n.Slug = a.Cat JOIN catalog.Categories k ON k.Slug = a.Cat
JOIN catalog.ActionTypes t ON t.Code = a.TypeCode;

-- 48 elementos por categoría: i = 0..47 → parte A = i / 6, parte B = i % 6.
-- Colección cada 9; destacado cada 6 (desfase 1); «Consultar precio» en i = 7 y 29; alta escalonada por días.
WITH N AS (SELECT TOP (48) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) - 1 AS i FROM sys.all_objects)
INSERT INTO catalog.Items (CategoryId, Name, Slug, ShortDescription, Description, Price, IsPriceOnRequest, DeliveryType,
                           IsCollection, IsFeatured, OrderCount, CreatedAt)
SELECT k.Id,
       a.Name + N' ' + b.Name,
       a.Slug + N'-' + b.Slug,
       CASE WHEN N.i % 9 = 0 THEN N'Colección completa · ' ELSE N'' END
           + c.Noun + N' para probar el catálogo.',
       N'Descripción de ejemplo de «' + a.Name + N' ' + b.Name + N'». Este texto es ficticio y sirve para ver cómo se acomoda '
           + N'una descripción de varias líneas en el panel de detalle.',
       CASE WHEN N.i IN (7, 29) THEN NULL ELSE c.PriceBase + (N.i % 8) * 10 + CASE WHEN N.i % 9 = 0 THEN 150 ELSE 0 END END,
       CASE WHEN N.i IN (7, 29) THEN 1 ELSE 0 END,
       c.DeliveryType,
       CASE WHEN N.i % 9 = 0 THEN 1 ELSE 0 END,
       CASE WHEN N.i % 6 = 1 THEN 1 ELSE 0 END,
       (N.i * 37) % 50,
       DATEADD(DAY, -N.i * 3, SYSUTCDATETIME())
FROM @Cats c
JOIN @New nw ON nw.Slug = c.Slug
JOIN catalog.Categories k ON k.Slug = c.Slug
CROSS JOIN N
JOIN @NameA a ON a.Cat = c.Slug AND a.n = N.i / 6
JOIN @NameB b ON b.Cat = c.Slug AND b.n = N.i % 6;

-- Valores de atributo (i se recupera del slug): de la lista, índice (i·Step + p·3) mod tamaño; el año, 2015 + i mod 11.
WITH P AS (SELECT 0 AS p UNION ALL SELECT 1),
     Cnt AS (SELECT Cat, [Key], COUNT(*) AS Total FROM @Vals GROUP BY Cat, [Key])
INSERT INTO catalog.ItemAttributeValues (ItemId, AttributeId, Value, SortOrder)
SELECT DISTINCT it.Id, ca.Id, v.Value, P.p
FROM @Attrs a
JOIN @New nw ON nw.Slug = a.Cat
JOIN catalog.Categories k ON k.Slug = a.Cat
JOIN catalog.CategoryAttributes ca ON ca.CategoryId = k.Id AND ca.[Key] = a.[Key]
JOIN catalog.Items it ON it.CategoryId = k.Id
CROSS APPLY (SELECT na.n * 6 + nb.n AS i FROM @NameA na JOIN @NameB nb ON nb.Cat = na.Cat
             WHERE na.Cat = a.Cat AND na.Slug + N'-' + nb.Slug = it.Slug) x
JOIN P ON P.p < a.Picks
JOIN Cnt ON Cnt.Cat = a.Cat AND Cnt.[Key] = a.[Key]
JOIN @Vals v ON v.Cat = a.Cat AND v.[Key] = a.[Key] AND v.n = (x.i * a.Step + P.p * 3) % Cnt.Total
WHERE a.[Key] <> N'year'
UNION ALL
SELECT it.Id, ca.Id, CAST(2015 + x.i % 11 AS NVARCHAR(10)), 0
FROM @Attrs a
JOIN @New nw ON nw.Slug = a.Cat
JOIN catalog.Categories k ON k.Slug = a.Cat
JOIN catalog.CategoryAttributes ca ON ca.CategoryId = k.Id AND ca.[Key] = a.[Key]
JOIN catalog.Items it ON it.CategoryId = k.Id
CROSS APPLY (SELECT na.n * 6 + nb.n AS i FROM @NameA na JOIN @NameB nb ON nb.Cat = na.Cat
             WHERE na.Cat = a.Cat AND na.Slug + N'-' + nb.Slug = it.Slug) x
WHERE a.[Key] = N'year';

COMMIT TRANSACTION;

SELECT c.Name AS Categoria, COUNT(i.Id) AS Elementos
FROM catalog.Categories c LEFT JOIN catalog.Items i ON i.CategoryId = c.Id
GROUP BY c.Name, c.SortOrder ORDER BY c.SortOrder;
GO

/* ===== B2.6 · Promociones y paquetes de ejemplo ===== */

BEGIN TRANSACTION;

DECLARE @Now DATETIME2(0) = SYSUTCDATETIME();
DECLARE @Peliculas INT = (SELECT Id FROM catalog.Categories WHERE Slug = N'peliculas');
DECLARE @Musica INT = (SELECT Id FROM catalog.Categories WHERE Slug = N'musica');
DECLARE @Programas INT = (SELECT Id FROM catalog.Categories WHERE Slug = N'programas');
DECLARE @Aplicaciones INT = (SELECT Id FROM catalog.Categories WHERE Slug = N'aplicaciones');
DECLARE @PromoId INT;

-- Películas: 20 % en dos sagas, por 30 días.
IF @Peliculas IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog.Promotions WHERE CategoryId = @Peliculas)
BEGIN
    INSERT INTO catalog.Promotions (CategoryId, Name, Description, DiscountType, DiscountValue, Scope, EndsAt)
    VALUES (@Peliculas, N'Semana de cine', N'20 % en las sagas Ecos y Mareas.', N'Percent', 20, N'Items', DATEADD(DAY, 30, @Now));
    SET @PromoId = SCOPE_IDENTITY();
    INSERT INTO catalog.PromotionItems (PromotionId, ItemId)
    SELECT @PromoId, Id FROM catalog.Items WHERE CategoryId = @Peliculas AND IsPriceOnRequest = 0 AND (Slug LIKE N'ecos-%' OR Slug LIKE N'mareas-%');
END

-- Música: 15 % en toda la categoría, sin fecha de fin.
IF @Musica IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog.Promotions WHERE CategoryId = @Musica)
    INSERT INTO catalog.Promotions (CategoryId, Name, Description, DiscountType, DiscountValue, Scope)
    VALUES (@Musica, N'Música al 15 %', N'Todos los álbumes con 15 % de descuento.', N'Percent', 15, N'Category');

-- Programas: precio fijo de $99 en Kora y 10 % en todo por 14 días (en Kora gana el más bajo).
IF @Programas IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog.Promotions WHERE CategoryId = @Programas)
BEGIN
    INSERT INTO catalog.Promotions (CategoryId, Name, Description, DiscountType, DiscountValue, Scope)
    VALUES (@Programas, N'Kora a $99', N'Toda la línea Kora a un solo precio.', N'FixedPrice', 99, N'Items');
    SET @PromoId = SCOPE_IDENTITY();
    INSERT INTO catalog.PromotionItems (PromotionId, ItemId)
    SELECT @PromoId, Id FROM catalog.Items WHERE CategoryId = @Programas AND IsPriceOnRequest = 0 AND Slug LIKE N'kora-%';
    INSERT INTO catalog.Promotions (CategoryId, Name, Description, DiscountType, DiscountValue, Scope, EndsAt)
    VALUES (@Programas, N'Programas −10 %', N'10 % en todos los programas.', N'Percent', 10, N'Category', DATEADD(DAY, 14, @Now));
END

-- Aplicaciones: 30 % en una de cada cuatro (por nombre) y una promoción ya vencida que no debe verse.
IF @Aplicaciones IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog.Promotions WHERE CategoryId = @Aplicaciones)
BEGIN
    INSERT INTO catalog.Promotions (CategoryId, Name, Description, DiscountType, DiscountValue, Scope, EndsAt)
    VALUES (@Aplicaciones, N'Apps de temporada', N'30 % en apps seleccionadas.', N'Percent', 30, N'Items', DATEADD(DAY, 7, @Now));
    SET @PromoId = SCOPE_IDENTITY();
    INSERT INTO catalog.PromotionItems (PromotionId, ItemId)
    SELECT @PromoId, Id
    FROM (SELECT Id, ROW_NUMBER() OVER (ORDER BY Name, Id) AS n FROM catalog.Items WHERE CategoryId = @Aplicaciones AND IsPriceOnRequest = 0) x
    WHERE x.n % 4 = 1;
    INSERT INTO catalog.Promotions (CategoryId, Name, Description, DiscountType, DiscountValue, Scope, StartsAt, EndsAt)
    VALUES (@Aplicaciones, N'Liquidación (vencida)', N'Ejemplo de promoción que ya terminó.', N'Percent', 50, N'Category', DATEADD(DAY, -10, @Now), DATEADD(DAY, -1, @Now));
END

-- Paquetes: Música (5 por $249) y Programas (3 por $349; Kora: 2 por $199).
IF @Musica IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog.Bundles WHERE CategoryId = @Musica)
    INSERT INTO catalog.Bundles (CategoryId, Name, Slug, Description, ItemCount, Price, Scope, SortOrder)
    VALUES (@Musica, N'5 álbumes por $249', N'cinco-albumes', N'Arma tu colección con cinco álbumes.', 5, 249, N'Category', 1);

IF @Programas IS NOT NULL AND NOT EXISTS (SELECT 1 FROM catalog.Bundles WHERE CategoryId = @Programas)
BEGIN
    INSERT INTO catalog.Bundles (CategoryId, Name, Slug, Description, ItemCount, Price, Scope, SortOrder)
    VALUES (@Programas, N'3 programas por $349', N'tres-programas', N'Elige tres programas cualesquiera.', 3, 349, N'Category', 1);
    INSERT INTO catalog.Bundles (CategoryId, Name, Slug, Description, ItemCount, Price, Scope, SortOrder)
    VALUES (@Programas, N'Dúo Kora por $199', N'duo-kora', N'Dos programas de la línea Kora.', 2, 199, N'Items', 2);
    INSERT INTO catalog.BundleItems (BundleId, ItemId)
    SELECT SCOPE_IDENTITY(), Id FROM catalog.Items WHERE CategoryId = @Programas AND IsPriceOnRequest = 0 AND Slug LIKE N'kora-%';
END

-- Botones: Promociones en las cuatro; Arma tu paquete donde hay paquetes.
UPDATE a SET IsEnabled = 1
FROM catalog.CategoryActions a
JOIN catalog.ActionTypes t ON t.Id = a.ActionTypeId
JOIN catalog.Categories c ON c.Id = a.CategoryId
WHERE c.Slug IN (N'peliculas', N'musica', N'programas', N'aplicaciones')
  AND (t.Code = N'Promotions' OR (t.Code = N'Bundle' AND c.Slug IN (N'musica', N'programas')))
  AND a.IsEnabled = 0;

COMMIT TRANSACTION;
GO
