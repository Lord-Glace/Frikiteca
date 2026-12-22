# Frikiteca para Android

Aplicación nativa en Java para Android 8.0 o posterior. Puedes utilizarla en local o conectarla a tu propio repositorio privado, compartido con Windows.

[Volver a la guía de Frikiteca](../README.md)

## Actualizaciones

Pulsa **Frikiteca ▾** para consultar la versión y buscar actualizaciones. Funciona también sin cuenta. La comprobación automática funciona en primer plano, independientemente de la sincronización de la biblioteca.

La aplicación comprueba el identificador, la firma y la versión del APK antes de abrir el instalador. Puedes posponer la instalación. Si Play Protect bloquea la actualización, cancélala.

## Primera conexión

[Descarga el APK firmado](dist/Frikiteca.apk?raw=true). Puedes usarlo en modo local. Para sincronizar sigue los [pasos de conexión](../README.md#biblioteca-y-sincronización-opcional). Si ya tienes una biblioteca, instala la actualización encima de la versión anterior.

La app cifra el token mediante Android Keystore. No lo compartas por chat ni lo añadas al repositorio. Al caducar, reemplázalo desde el botón superior derecho. Desconectar elimina el token del dispositivo y mantiene la biblioteca local. Puedes revocarlo también desde GitHub.

## Uso

Abre el menú de **Recomiéndame → Valorar pendientes** para puntuar títulos vistos o empezados sin nota. Pulsa **Aceptar** para guardar cada nota. Puedes saltar un título o salir sin perder las valoraciones anteriores.

Pulsa **✦ Recomiéndame** debajo del buscador de Películas, Series o Anime. La categoría inicial coincide con la pestaña desde la que entras. El menú verde de la derecha permite cambiarla, elegir uno de los [cinco modos](../README.md#-recomiéndame) y ajustar los filtros. Puedes combinar dos categorías. Al marcar la tercera se activa **Todo**. En **Similar a…** busca por título o toca una portada de tu biblioteca sin cambiar las categorías elegidas.

| Acción | Resultado |
| --- | --- |
| Deslizar a la izquierda o pulsar el círculo rojo | Rechaza la sugerencia y muestra otra. |
| Deslizar a la derecha o pulsar el círculo verde | Añade el título a la biblioteca sin marcarlo como visto, conserva tu progreso, registra interés y muestra otra recomendación. |
| Pulsar la flecha azul | **Ya la he visto** guarda el título como visto, incluidos todos los capítulos normales. Toca una de las diez estrellas o desliza el dedo sobre ellas para elegir la nota. Puedes cambiarla hasta pulsar **Aceptar**. Si cierras con Atrás, se conservan el visionado y la nota anterior. Después se muestra otra tarjeta. |
| Pulsar el rombo amarillo | Salta el título sin registrar una opinión. |
| Tocar la tarjeta | Abre la ficha. |

En **Menú → Historial de rechazados**, pulsa **Restaurar** para retirar el rechazo. El título podrá volver a aparecer si cumple tus filtros. La restauración y las opiniones se sincronizan con Windows. El historial de rechazados incluye las tres categorías.

Busca por nombre o por ficha de IMDb. La categoría se comprueba antes de añadir. Las series y películas de animación japonesa van a Anime. La ficha permite abrir varias temporadas, marcar capítulos, cambiar el estado o retirar el título. Los datos se obtienen de IMDb, Cinemeta, MetaHub y [TVmaze](https://www.tvmaze.com/api) ([CC BY-SA](https://creativecommons.org/licenses/by-sa/4.0/)).

Se guarda una copia local en el almacenamiento privado de la app. El registro compartido se combina por identificador y hora UTC. Cuando dos equipos cambian el mismo capítulo prevalece la marca más reciente según sus relojes. Si GitHub detecta una edición concurrente, la aplicación lee la nueva versión y reintenta la combinación.

La sincronización se activa al abrir, al volver a primer plano, tras un cambio y cada minuto en primer plano. Sin conexión puedes modificar tus marcas. Antes de desinstalar o cambiar de dispositivo espera a que indique **Sincronizado**. Las búsquedas nuevas requieren Internet.

## Compilación

En Windows con PowerShell 7, JDK 17 y el SDK de Android 35, configura JAVA_HOME y ANDROID_HOME y ejecuta `./build.ps1` en esta carpeta. También puedes pasar -Jdk, -Tools y -Platform. Se usan Build Tools 35.0.0. El APK se genera en build. La primera compilación crea una clave local en signing salvo que indiques -Signing. Para actualizar una instalación conserva la clave y su contraseña protegida con DPAPI en la misma cuenta de Windows. No publiques estos archivos.
