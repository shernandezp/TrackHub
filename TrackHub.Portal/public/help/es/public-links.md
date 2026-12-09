---
id: public-links
title: Enlaces públicos
description: Otorgue acceso limitado y con tiempo definido a un recurso, sin inicio de sesión, con un token que puede revocar cuando quiera.
category: administration
screens: [manageAdmin]
related: [management-overview, dashboard-live-map, public-trip-tracking]
tags: [enlaces públicos, token, revocar, accesos, vencimiento]
order: 50
---

# Enlaces públicos

Los enlaces públicos (tokens de acceso compartido) le permiten otorgar acceso limitado y con tiempo definido a un recurso específico **sin necesidad de iniciar sesión**. Los administra en la sección **Enlaces Públicos** de la pantalla **Administración de Cuentas**, dentro del grupo **Documentos y Compartidos**.

## La lista

Cada enlace existente se muestra con estas columnas:

| Columna | Significado |
|---|---|
| **Recurso** | El recurso al que apunta el enlace: su tipo y nombre (el código del viaje, el nombre de la unidad o el título del documento). |
| **Ámbitos** | Los ámbitos que el token puede usar. |
| **Vence En** | Cuándo deja de funcionar el enlace. |
| **Accesos** | Cuántas veces se ha usado el enlace. |
| **Estado** | **Activo**, o **Revocado** una vez que el enlace ha sido revocado. |
| **Acción** | **Revocar Enlace Público**, visible mientras el enlace sigue activo. |

## Crear un enlace

Un enlace se crea desde lo que comparte, nunca se escribe aquí: use **Compartir** en un documento (vea [Documentos](topic:documents)) o **Compartir** en un viaje (vea [Seguimiento de viajes para clientes](topic:public-trip-tracking)). Cada uno muestra el enlace una sola vez al crearlo. Todos los enlaces creados así aparecen en esta sección.

> La sección **Enlaces Públicos** solo aparece cuando la funcionalidad de enlaces públicos está activada para su cuenta. Desactivarla nunca elimina los enlaces ya emitidos.

## Revocar un enlace

Para detener un enlace activo, presione **Revocar Enlace Público** en su fila. El enlace se deshabilita de inmediato, su **Estado** pasa a revocado y no puede volver a usarse — no hay forma de deshacer la revocación, así que emita un nuevo enlace si aún se necesita acceso.

## Compartir relacionado

Los documentos compartidos usan el mismo mecanismo de enlace público internamente: compartir un archivo desde el panel de documentos genera un enlace acotado a ese documento. Vea [Documentos](topic:documents). Los enlaces de seguimiento de viajes funcionan igual: compartir un viaje genera un enlace acotado a ese viaje, listado aquí junto con los demás; vea [Seguimiento de viajes para clientes](topic:public-trip-tracking). Los enlaces públicos también sirven para exponer una vista en vivo limitada sin entregar una cuenta; para lo que su flota muestra en el mapa, vea [Mapa en vivo](topic:dashboard-live-map).

## Quién puede usar esto

Enlaces Públicos reside dentro de **Administración de Cuentas**, disponible para los Gestores con los permisos correspondientes. Vea [Vista general de administración](topic:management-overview).
