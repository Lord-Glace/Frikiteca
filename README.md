# Frikiteca

Biblioteca personal de películas, series y anime para Windows y Android. Busca por título o enlace de IMDb y marca películas, temporadas o capítulos vistos.

El modo local funciona sin cuenta. Si activas la sincronización, tus dispositivos se conectan directamente a tu propia cuenta de GitHub. Este repositorio público contiene la aplicación y las actualizaciones.

## Descargas

| Plataforma | Aplicación | Instalación |
| --- | --- | --- |
| Windows | [Frikiteca.exe](dist/Frikiteca.exe?raw=true) | [Requisitos y conexión](#instalación-en-windows) |
| Android | [Frikiteca.apk](android/dist/Frikiteca.apk?raw=true) | [Instalación y conexión](android/README.md) |

Para mantener la sincronización de favoritos y valoraciones, actualiza ambos dispositivos. Si actualizas manualmente, cierra Frikiteca antes de sustituir el EXE e instala el APK sobre la aplicación existente.

## ✦ Recomiéndame

Elige una categoría o **Todo**. Películas, series y anime tienen perfiles separados. Puedes consultar la ficha o añadir el título directamente. La primera consulta descarga el catálogo y el archivo de votos, por lo que puede tardar unos segundos.

| Modo | Qué propone |
| --- | --- |
| Para ti | Ordena por afinidad estimada. Si aún no tienes valoraciones, se apoya en IMDb y en las demás señales disponibles. |
| Sorpréndeme | Añade variación aleatoria al orden de afinidad. |
| Similar a… | Busca por título o elige una portada de tu biblioteca. El parecido aporta el 65 % y la afinidad personal, el 35 %. |
| Joyas ocultas | Nota de IMDb de al menos 7 y entre 1 y 50 000 votos. |
| De mi biblioteca | Solo títulos guardados que no has empezado. Este modo ignora el filtro de excluir la biblioteca. |

Puedes combinar dos categorías. Al marcar las tres se activa **Todo** y se desmarcan las opciones individuales.

En **Filtros** puedes indicar nota y votos mínimos de IMDb, intervalo de años, tiempo y capítulos máximos, géneros incluidos o excluidos, solo series finalizadas y exclusión de la biblioteca. Se admite cualquiera de los géneros incluidos y se descarta cualquier coincidencia con los excluidos. Separa los [géneros](android/assets/genres.txt) con comas. Si no hay datos para verificar un límite, el título queda fuera. Los títulos completados, los cortometrajes y las obras clasificadas como documentales se excluyen en los cinco modos. Las películas, incluidas las de anime, requieren una duración conocida superior a 40 minutos. Los capítulos no tienen duración mínima.

| Botón | Acción |
|---|---|
| 🟢 Aceptar | Añade el título como pendiente y registra interés. Si ya estaba en la biblioteca, conserva el progreso. |
| 🔵 Flecha | Guarda el título como visto, incluidos los capítulos normales. |
| 🔴 Rechazar | Descarta el título. Si nunca lo has visto no influye en la afinidad de otros títulos. Puedes revertirla desde **Historial de rechazados**. |
| 🟡 Rombo | Salta el título en esta ronda sin votar. |

En Windows usa los botones de texto. **Añadir como pendiente** registra interés. **Añadir como visto** abre una fila de diez estrellas en ambas plataformas. Pasa el ratón o el dedo por las estrellas para previsualizar la nota. En Windows haz clic para guardarla. En Android puedes corregir la selección antes de pulsar **Aceptar**. Puedes cerrarla sin perder el visionado ni cambiar una nota previa. **Añadir a biblioteca** guarda el título sin votar ni cambiar de tarjeta. Android admite además deslizar a la izquierda para rechazar y a la derecha para aceptar.

### Afinidad y datos

En **Recomiéndame → Valorar pendientes** puedes puntuar seguidos los títulos vistos o empezados que aún no tienen nota. La ronda abarca toda la biblioteca. **Saltar** deja el título para otra ronda y **Salir** conserva las notas guardadas.

El perfil automático solo utiliza películas vistas y series o anime con al menos un capítulo visto que hayas puntuado. Las notas 1–2 penalizan mucho las obras similares, 3–4 las penalizan moderadamente, 5 es neutral, 6 suma ligeramente, 7–8 suman bastante y 9–10 tienen el mayor peso. Un favorito solo refuerza una nota positiva. Los rechazos ocultan títulos sin penalizar otros. Los pendientes pueden aparecer en **De mi biblioteca** o como referencia manual en **Similar a…**.

La afinidad combina las notas y el parecido en géneros, reparto, dirección, estudios y características de la obra. IMDb mantiene un peso del 15 %. La nota de IMDb se pondera con una referencia de 6,5 y 1000 votos para moderar las muestras pequeñas. Sin señales personales relevantes se utiliza principalmente IMDb. El resultado depende del catálogo disponible y de los metadatos de cada obra.

El cálculo se hace en el dispositivo. Frikiteca guarda las preferencias y opiniones en el historial local y, si lo activas, en tu repositorio privado. Para resolver metadatos se consultan fichas por identificador en Cinemeta. Las notas personales y las marcas de visionado se quedan fuera de esas consultas. La selección de candidatos se renueva cada 24 horas. Se completan hasta 24 fichas nuevas del perfil por apertura, dando prioridad a los títulos puntuados que influyen en la afinidad. Las referencias de similitud y los recuentos de capítulos se consultan bajo demanda.

Las notas y votos proceden de [IMDb Non-Commercial Datasets](https://developer.imdb.com/non-commercial-datasets/), para uso personal no comercial. El dispositivo descarga `title.ratings.tsv.gz` y lo reutiliza hasta siete días. Si no está disponible, se usa la nota de Cinemeta cuando existe y se indica la falta de recuento.

El índice `android/assets/studios.gz` deriva de [Anime Offline Database de Manami Project, edición 2026-27](https://github.com/manami-project/anime-offline-database/releases/tag/2026-27) bajo [ODbL 1.0 y DbCL 1.0](https://github.com/manami-project/anime-offline-database/blob/2026-27/LICENSE). Conserva año, títulos normalizados y estudios, omitiendo coincidencias ambiguas. Se distribuye bajo las mismas licencias. Para regenerarlo usa Python 3.14 y `python studio-index.py anime-offline-database-minified.json.zst`. La coincidencia de título y año puede faltar en traducciones o temporadas.

## Biblioteca

En Windows, el clic izquierdo abre la ficha. El clic derecho sobre la tarjeta marca la película o todos los capítulos de la serie como vistos. Los extras se gestionan por separado. Repetir el clic derecho conserva las marcas.

- **Buscar** abre los resultados del catálogo o una ficha de IMDb. En los resultados, **Ver ficha** permite explorar las temporadas. **Añadir a biblioteca** guarda el título sin salir de la lista. Los títulos guardados muestran **✓ En biblioteca**.
- **Filtrar** busca dentro de la biblioteca de la pestaña. Hay filtros por favoritos, progreso, formato, novedades y títulos valorados. Puedes ordenar por incorporación, nombre, año, progreso, último visionado, valoración personal o saga. **Progreso** va del 0 % al 100 %, con los títulos terminados al final.
- En Windows, escribe un título o una saga y pulsa **Filtrar** o Intro para buscar en la pestaña actual. La nota de 1 a 10, los favoritos y la portada se guardan por título.
- **Calendario** reúne capítulos futuros de todas las pestañas. Las fechas y la cuenta atrás se calculan en hora local. Nuevo identifica capítulos sin marcar estrenados durante los últimos 14 días. Los datos dependen de la disponibilidad de fechas en Cinemeta.
- Las fichas de series se revisan automáticamente al abrir si han pasado 12 horas desde la revisión anterior. Las marcas se conservan por temporada y capítulo. También puedes pulsar Actualizar.
- Los títulos completados tienen la portada atenuada. Se puede elegir entre la portada predeterminada, la de IMDb y una imagen de fondo. Según el catálogo, dos opciones pueden mostrar la misma ilustración o faltar.
- En **Anime**, elige **Saga** en Windows o **Editar saga** en Android para completar los títulos, la agrupación, el orden, la guía y los números de relleno. Usa el mismo nombre de saga en las fichas relacionadas y ordena por Saga. El idioma vuelve al título original si falta una traducción.
- Los extras de la temporada cero se presentan por separado cuando están disponibles. Sus marcas no afectan al progreso de los capítulos normales. La clasificación de OVAs, especiales y películas se basa en los títulos y en reglas locales, por lo que puede ser incompleta.

La [guía local](android/assets/anime.txt) incluye títulos, órdenes sugeridos y datos de relleno de una selección de series. La numeración es continua desde el primer capítulo de la serie y excluye especiales. La guía no accede a cuentas externas. Se han consultado las listas de [Hunter × Hunter](https://www.animefillerlist.com/node/4337), [Black Clover](https://www.animefillerlist.com/shows/black-clover), [Great Teacher Onizuka](https://www.animefillerlist.com/shows/great-teacher-onizuka), [Naruto](https://www.animefillerlist.com/shows/naruto) y [Shippuden](https://www.animefillerlist.com/shows/naruto-shippuden).

## Actualizaciones

- **Windows** comprueba la firma de `desktop.release` al arrancar. Si hay una actualización y la carpeta permite escribir, reemplaza el ejecutable y conserva una copia `.old`. El cambio se aplica al volver a abrir Frikiteca.
- **Android** comprueba las actualizaciones al abrir la aplicación incluso en modo local. Pulsa **Frikiteca ▾** para ver la versión y buscar actualizaciones manualmente. El instalador solicita confirmación.

## Categorías

Frikiteca comprueba el formato en IMDb y los géneros y el país en Cinemeta. Anime reúne las películas y series con género Anime o con género Animation y Japón entre los países de producción. Las demás obras se separan por formato. Si faltan los datos necesarios se bloquea el alta. Las coproducciones y las fichas incompletas pueden dar lugar a errores. El filtro no reorganiza la biblioteca anterior.

## Instalación en Windows

Descarga el EXE en una carpeta con permisos de escritura. Requiere Windows de 64 bits y .NET Framework 4.8. Para compilar ejecuta `./build.ps1` en PowerShell. Las pruebas requieren Git y se ejecutan con `./test.ps1` y `./Verify.exe`.

## Biblioteca y sincronización opcional

1. **Modo local.** Usa la aplicación sin conectar ninguna cuenta. En Windows los datos quedan en `%LOCALAPPDATA%\MiVideotecaIMDb` y en Android en el almacenamiento privado de la aplicación. La búsqueda, las portadas, los metadatos y las actualizaciones públicas utilizan Internet.
2. **Sincronización.** Crea [Frikiteca-Data](https://github.com/new?name=Frikiteca-Data&visibility=private) en tu cuenta personal. Comprueba que sea **Private**. Puedes inicializarlo con un README. Si ya existe, conserva su rama predeterminada. No uses un fork.
3. En [GitHub](https://github.com/settings/personal-access-tokens/new) genera un token específico con caducidad. Selecciona solo tu repositorio **Frikiteca-Data** y el permiso **Contents → Read and write**. Se recomienda uno por dispositivo.
4. Abre **Local · GitHub**, pega el token y pulsa **Conectar**. La aplicación comprueba la propiedad y privacidad del repositorio y combina tu historial local con `historial.json` en la rama predeterminada. Si el archivo falta, se crea con el primer cambio. El mismo identificador de evento se procesa una sola vez. Cuando varias marcas afectan al mismo capítulo prevalece la más reciente según el reloj de los dispositivos.
5. Espera a **Sincronizado** antes de cambiar de equipo. Sin conexión los cambios siguen en local. **Desconectar** conserva la biblioteca local y elimina la credencial guardada. Si conectas otra cuenta se combinarán los datos del dispositivo con esa cuenta.

Windows protege el token con DPAPI para el usuario actual. Android utiliza Android Keystore. Mantén el repositorio privado y sin colaboradores. El historial incluye títulos retirados y queda en la historia de Git. Conserva una copia privada antes de desinstalar. No envíes el historial, el token ni tus claves de firma a este proyecto.

La búsqueda utiliza Cinemeta, las portadas MetaHub y los estados [TVmaze](https://www.tvmaze.com/api). Los datos de TVmaze se distribuyen bajo [CC BY-SA](https://creativecommons.org/licenses/by-sa/4.0/).
