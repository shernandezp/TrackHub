---
id: dashboard-live-map
title: Mapa en vivo
description: Vigile su flota en tiempo real — resumen de la flota, filtros, marcadores, capas, modo Seguir y la lista lateral de unidades.
category: operation
screens: [dashboard]
related: [dashboard-trips-replay, geofences, glossary]
tags: [mapa, unidades, seguir, filtros]
order: 10
---

# Mapa en vivo

Vigile toda su flota en tiempo real: dónde está cada unidad en este momento, cuáles se están moviendo y cuáles permanecen dentro de una geocerca.

Abra **Tablero** desde el menú de la izquierda. La pantalla tiene dos pestañas en la parte superior:

- **Unidades** — el mapa en vivo con cada unidad y su posición actual (esta página).
- **Posiciones** — viajes históricos y reproducción, que se cubren en [Viajes y reproducción](topic:dashboard-trips-replay).

Se encuentra en la pestaña **Unidades** de forma predeterminada.

El mapa que ve (Google u OpenStreetMap) depende de su cuenta. TrackHub puede configurarse para usar cualquiera de los dos proveedores; si su cuenta usa Google, se le asigna una Clave de Mapas. Este es un ajuste a nivel de cuenta que administra su administrador, por lo que el mapa puede verse distinto al de otra empresa que use TrackHub. Todo lo descrito a continuación funciona igual en ambos.

En la parte superior derecha de la pantalla se encuentra el cuadro **Buscar**. Escriba el nombre o la placa de una unidad para filtrar al instante la [lista lateral de unidades](#la-lista-lateral-de-unidades). Este cuadro aparece solo en la pestaña **Unidades**.

## El resumen de la flota

Una franja de resumen se ubica en la parte superior y siempre refleja **toda** su flota autorizada — los filtros que están a su lado no cambian estas cifras:

| Cifra | Qué cuenta |
|---|---|
| **Total de Unidades** | Cada unidad que reporta una posición. |
| **Unidades Activas** | Unidades en línea: su última posición está dentro de la ventana en línea de su tipo de unidad. |
| **Unidades en Movimiento** | Unidades actualmente en movimiento (velocidad mayor que cero). |
| **En Geocerca** | Unidades ubicadas actualmente dentro de una de sus geocercas (solo se muestra cuando el geocercado está activado para su cuenta). |
| **Alertas Críticas** | Alertas abiertas de severidad crítica que aún no han sido reconocidas ni resueltas. |

**Unidades Activas**, **Unidades en Movimiento** y **En Geocerca** también muestran ese conteo como porcentaje de su total.

## La barra de filtros

Junto al resumen hay una fila de filtros que acotan **lo que muestra el mapa**. No cambian el resumen ni la lista lateral. Cada filtro es un menú desplegable que inicia en su valor "todos":

- **Grupo** — muestra solo las unidades de un grupo elegido (*Todos los grupos* de forma predeterminada).
- **Tipo de Unidad** — muestra solo un tipo de unidad, por ejemplo Camión o Automóvil (*Todos los tipos* de forma predeterminada).
- **Conexión GPS** — muestra solo las unidades atendidas por una conexión GPS elegida (*Todas las conexiones GPS* de forma predeterminada).
- **Estado** — *Todos los estados*, **En Movimiento**, **Detenida** o **Sin Conexión**.

Los chips de capas — **Geocercas** (cuando el geocercado está activado), **Puntos de Interés**, **Seguir** y **Recorrido** — se ubican sobre el propio mapa, en su esquina superior izquierda (explicados en [Capas del mapa](#capas-del-mapa) y [Modo Seguir](#modo-seguir)).

## El mapa en vivo

Cada unidad aparece como una insignia de color con su nombre debajo. La forma y el color indican el estado de la unidad: una gota verde que apunta en la dirección de desplazamiento para en movimiento, un cuadrado redondeado ámbar para detenida y un disco gris con una barra para sin conexión. Una unidad se considera sin conexión cuando su última posición es más antigua que la ventana en línea de su tipo de unidad (mientras una unidad basada en ignición reporta la ignición encendida se usa una ventana más corta); de lo contrario está en movimiento cuando su velocidad es mayor que cero o su ignición está encendida, y detenida el resto del tiempo.

![Pestaña Unidades con el resumen de la flota, la barra de filtros, el mapa en vivo y la lista de unidades](assets/es/dashboard-live-map.png)

Cuando muchas unidades están cerca entre sí, se agrupan en un **clúster** que muestra un conteo; acerque el zoom o haga clic en el clúster para separarlo en marcadores individuales. El mapa se centra en su flota la primera vez que se carga.

Haga clic en cualquier marcador para seleccionar esa unidad, abrir su panel de detalles y centrar el mapa en ella. La unidad seleccionada queda resaltada con un anillo en el mapa. Al seleccionar una fila de la [lista lateral de unidades](#la-lista-lateral-de-unidades) también se selecciona la unidad y se centra el mapa en ella.

## Detalles de la unidad

Al seleccionar una unidad se abre un panel en la parte inferior del mapa con sus últimos detalles; ciérrelo con la **X**. Según lo que reporte el dispositivo, es posible que vea:

- El **Nombre** de la unidad, su estado (**En Movimiento**, **Detenido** o **Sin Conexión**) y su tipo de unidad.
- El **Último Reporte** como una nota amigable de "justo ahora / hace X min", con la fecha y hora completas debajo de la dirección.
- La **Velocidad** en km/h, el **Rumbo** (mientras está en movimiento) y la **Altitud**.
- **Kilometraje**, **Temperatura**, **Horómetro**, **Ignición** (encendido/apagado) y **Satélites** — solo cuando el dispositivo los envía.
- **Dirección** — la dirección de calle de la posición. Si aún no hay una dirección almacenada, el panel muestra en su lugar la **Ubicación** (ciudad, estado, país) o las coordenadas en crudo con un botón **Obtener dirección**; haga clic en él para consultar la dirección de calle bajo demanda.
- Dos botones de acción rápida: **Compartir por WhatsApp** (envía un enlace de Google Maps a la ubicación) y **Street View** (abre Google Street View en ese punto).

![Tarjeta de detalles de la unidad abierta en la parte inferior del mapa](assets/es/dashboard-unit-detail.png)

## Capas del mapa

Se pueden activar tres capas de forma independiente, cada una desde su chip en el mapa.

**Puntos de Interés** — haga clic en el chip **Puntos de Interés** para mostrar sus ubicaciones guardadas (bodegas, estaciones de combustible, sitios de clientes, etc.) en el mapa. Se cargan la primera vez que activa la capa.

**Geocercas** — haga clic en el chip **Geocercas** para activar y desactivar la capa de geocercas. Sus geocercas aparecen entonces como formas de color sobre el mapa. Consulte [Geocercas](topic:geofences) para saber cómo crearlas y darles color.

**Recorrido** — haga clic en el chip **Recorrido** para dibujar una breve línea de rastro con las posiciones más recientes de la unidad **seleccionada**, de modo que pueda ver por dónde acaba de pasar. Seleccione primero una unidad.

## Modo Seguir

Haga clic en el chip **Seguir** para mantener el mapa centrado en la unidad seleccionada a medida que llegan nuevas posiciones. Seguir solo está disponible una vez que ha seleccionado una unidad; el chip permanece deshabilitado hasta entonces. Si usted mismo desplaza (arrastra) el mapa, Seguir se desactiva de nuevo.

## Controles del mapa

Sobre el propio mapa se ubican pequeños controles:

- **Zoom** (arriba a la derecha) — acerca y aleja el mapa.
- **Pantalla completa** (arriba a la derecha) — expande el mapa para llenar la pantalla; haga clic de nuevo para salir.
- **Medir distancia** (arriba a la derecha) — mide la distancia entre los puntos que marque en el mapa, en unidades métricas.
- **Barra de escala** (abajo a la izquierda) — muestra la escala actual del mapa en unidades métricas.

El mapa también intenta usar la ubicación de su navegador como centro inicial, y sigue el tema claro/oscuro de la aplicación, por lo que cambiar la aplicación a modo oscuro también oscurece las capas del mapa.

## Actualización automática y el contador

Cuando la actualización automática está habilitada para su cuenta, un indicador **En vivo** en el mapa (por ejemplo `En vivo 45 s`) cuenta hacia atrás hasta la siguiente actualización. Cuando llega a cero, TrackHub recarga todas las posiciones y el conteo **En Geocerca**, y luego reinicia la cuenta. El intervalo de actualización es un ajuste de cuenta que administra su administrador. Si la actualización automática está desactivada, no se muestra ningún indicador y las posiciones se actualizan cuando recarga la página. Una actualización fallida conserva las últimas posiciones conocidas en el mapa en lugar de dejarlo en blanco.

## La lista lateral de unidades

A la derecha hay una lista desplazable de todas sus unidades, con columnas:

- **Est.** — una marca de estado igual a la del mapa: una flecha verde en movimiento, un cuadrado ámbar detenida, un anillo gris sin conexión.
- **Nombre** — el nombre o la placa de la unidad.
- **Fecha Hora** — hora de su último reporte.
- **Velocidad (Km/Hr)**.

Haga clic en una fila para seleccionar esa unidad, resaltarla y centrar el mapa en ella. El cuadro **Buscar** de la parte superior derecha filtra esta lista. El encabezado de la lista muestra cuántas unidades tiene, con un conteo por tipo de unidad debajo (por ejemplo *Camión 12 · Automóvil 4*).

## Por qué falta una unidad en el mapa

El mapa muestra **unidades**, no dispositivos. Un dispositivo GPS solo aparece cuando se cumplen dos condiciones, y si falta una el resultado se parece exactamente a una falla de conexión aunque el proveedor esté funcionando con normalidad:

1. **El dispositivo está vinculado a una unidad.** Sincronizar una conexión GPS llena la lista de dispositivos, pero un dispositivo por sí solo no tiene nada que dibujar. Vincúlelo en la página de [Integración GPS](topic:gps-integration).
2. **La unidad pertenece a uno de sus grupos.** Usted solo ve las unidades de los grupos a los que pertenece. Una unidad sin grupo, o en un grupo del que usted no es miembro, le resulta invisible por muy bien que funcione su dispositivo: un administrador la ve y usted no.

Revíselo en ese orden. Si la lista de dispositivos tiene datos pero el mapa está vacío, casi siempre es el vínculo o el grupo, y no el proveedor GPS. Un Gerente puede corregir ambos: vincule el dispositivo en Integración GPS y luego coloque la unidad en el grupo correcto desde [Administración de la cuenta](topic:units-devices).

Para ver el mapa en vivo se requiere acceso a las posiciones. Consulte [Roles y permisos](topic:roles-and-permissions).
