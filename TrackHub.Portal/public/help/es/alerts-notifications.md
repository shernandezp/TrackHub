---
id: alerts-notifications
title: Alertas y notificaciones
description: Vea los eventos de alerta registrados, gestiónelos, defina reglas de notificación y lea la campana de la barra superior.
category: administration
screens: [manageAdmin]
related: [geofences, units-devices, staff-workforce]
tags: [alertas, notificaciones, reconocer, resolver, reglas, campana]
order: 60
---

# Alertas y notificaciones

TrackHub registra las condiciones que necesitan atención como **eventos de alerta**, y puede avisar automáticamente a las personas correctas mediante **reglas de notificación**. Ambas residen en el grupo **Alertas y Notificaciones** de la pantalla **Administración de Cuentas**, y las notificaciones en la aplicación también le llegan por la campana de la barra superior.

## Eventos de alerta vs mensajes de error

Dos cosas distintas pueden parecer "una alerta":

- Los **eventos de alerta** son condiciones registradas que TrackHub conserva hasta que alguien las atiende — una conexión GPS perdida, un documento por vencer, una violación de geocerca. Permanecen en una lista con un **Estado** y usted las gestiona.
- Los **mensajes de error (toasts)** son los pequeños avisos emergentes que aparecen brevemente cuando una acción falla (por ejemplo, cuando una pantalla no se pudo cargar). Son momentáneos y **no** se almacenan — no hay nada que reconocer.

## La campana de notificaciones

El icono de campana en la barra de navegación superior es su feed personal dentro de la aplicación. Una insignia roja muestra cuántas notificaciones sin leer tiene. Haga clic en la campana para abrir la lista; cada entrada muestra el **tipo de evento** y una línea de **severidad · hora** (crítica en rojo, advertencia en ámbar, el resto en azul). Al hacer clic en una entrada sin leer, se marca como leída y desaparece del contador. Cuando no hay nada que mostrar, el menú dice **"No hay notificaciones"**.

La campana refleja las notificaciones que le fueron entregadas a usted personalmente. Para gestionar el registro de alertas de la cuenta, use **Eventos de Alerta** más abajo.

En el Tablero, la cifra **Alertas Críticas** cuenta las alertas críticas abiertas que nadie ha reconocido ni resuelto todavía.

## Eventos de Alerta

Abra **Administración de Cuentas** y elija **Eventos de Alerta** en el grupo **Alertas y Notificaciones**. Esta es la lista de trabajo donde reconoce y resuelve alertas.

- Columnas: **Tipo**, **Severidad** (**Informativa**, **Advertencia**, **Alta** o **Crítica**), **Unidad**, **Estado** (**Abierto**, **Reconocido** o **Resuelto**), **Primera vez**, **Última vez** y **Acción**.
- Acote la lista con los filtros **Estado** y **Severidad** (**Todos los estados** / **Todas las severidades** por defecto).
- Acciones de fila:
  - **Reconocer Alerta** — marca una alerta abierta como vista y en revisión. Se muestra mientras la alerta sigue abierta.
  - **Resolver Alerta** — la marca como atendida. Se muestra hasta que la alerta se resuelve.

Una alerta que ha reconocido aún puede resolverse después. Una vez que una alerta está **resuelta**, no se ofrecen más acciones. La lista se actualiza después de cada acción.

> Las alertas de conexión GPS también aparecen en modo solo lectura en la pantalla **Integración GPS** para que pueda revisar la salud de las conexiones allí, pero reconocer y resolver se hace aquí. Vea [Integración GPS](topic:gps-integration).

## Reglas de Notificación

Las reglas de notificación deciden **a quién se le avisa, y cómo, cuando ocurre un evento** — de modo que usted no tenga que vigilar la lista de alertas por su cuenta. Elija **Reglas de Notificación** en el mismo grupo.

**Paquetes de reglas listos.** Para no crear las reglas una por una, **Paquetes de reglas listos** ofrece un interruptor por módulo (Viajes, Conexiones GPS, Documentos, Habilitaciones del personal). Elija **a quién se avisa** y **por dónde**, y active los módulos que le interesan: cada paquete crea sus reglas con la misma alerta máximo una vez por hora. Desactivar un paquete deshabilita sus reglas; cualquiera se puede ajustar después en la lista.

![Diálogo Crear regla de notificación](assets/es/notification-rule-create.png)

Cada fila de regla muestra su **Clave**, su **Tipo** (siempre **Notifications**), si está habilitada (**Estado**) y cuándo se **Modificó** por última vez, con las acciones **Editar** y **Deshabilitar**. **Deshabilitar** desactiva una regla habilitada sin eliminarla.

Para crear una regla, presione **Agregar** y complete el diálogo **Crear Regla de Notificación**. **No** escribe JSON — todo se elige mediante campos estructurados:

- **Clave** (obligatorio) — un identificador corto para la regla.
- **Evento Disparador** (obligatorio) — el evento que dispara la regla, elegido de una lista (ver abajo).
- **Canales** — marque los canales de entrega: **En la Aplicación**, **Correo**, **Webhook** y **WhatsApp**. Al seleccionar **Webhook** aparecen los campos **URL del Webhook** y **Secreto del Webhook**.
- **Destinatarios** — marque los roles a notificar (**Administrador**, **Gestor**) y/o **Notificar a los suscriptores**.
- **Contactos adicionales** — presione **Agregar contacto** para añadir destinatarios puntuales, cada uno con un canal (Correo o WhatsApp) y una **Dirección**; elimine una fila con su icono de eliminar.
- **Limitación** — límites opcionales para que las personas no se saturen: **Ventana de Deduplicación (minutos)**, **Resumen** (Ninguno, Cada hora o Diario) y **Máximo por Hora**.
- **Habilitada** — marque para activar la regla.

Presione **Guardar** para crear la regla, o **Guardar** en el diálogo **Actualizar Regla de Notificación** al editar.

### Eventos disparadores

La lista **Evento Disparador** cubre los eventos que la plataforma puede generar:

| Evento disparador | Se genera cuando |
|---|---|
| **Entrada a Geocerca** / **Salida de Geocerca** | Una unidad cruza el límite de una geocerca. |
| **Permanencia Excedida en Geocerca** | Una unidad permanece demasiado tiempo dentro de una geocerca. |
| **Pérdida de Comunicación** | Un dispositivo deja de reportar. |
| **Credencial GPS por Expirar** | Una credencial de integración GPS está por expirar. |
| **Fallo de Sincronización de la Conexión GPS** | Una sincronización de la conexión GPS no se completó. |
| **Documento por Vencer** / **Documento Vencido** | Un documento controlado se acerca o pasa su vencimiento. |
| **Habilitación del Personal por Vencer** / **Habilitación del Personal Vencida** | Una licencia, examen médico, capacitación, verificación de antecedentes o permiso de materiales peligrosos de un miembro del personal se acerca o pasa su vencimiento. |
| **Fallo de Entrega de Notificación** | Una notificación no pudo entregarse. |
| **Viaje Asignado** | Se asigna un miembro del personal a un viaje. |
| **Inicio de Viaje Vencido** | Se acerca el inicio planeado de un viaje. |
| **Viaje Iniciado** / **Viaje Completado** / **Viaje Cancelado** | Un viaje comienza, termina o se cancela. |
| **Llegada a Parada** / **Salida de Parada** | La unidad llega a una parada o sale de ella. |
| **Viaje Retrasado** | Una parada va más tarde que su ventana prometida. |
| **Desviación de Ruta** | La unidad sale del corredor de la ruta planeada. |
| **Comprobante de Entrega Enviado** | Se captura la prueba de entrega en una parada. |

Los eventos de geocerca provienen de las geocercas que usted define — vea [Geocercas](topic:geofences). Los eventos de pérdida de comunicación y de documentos se relacionan con sus [Unidades y dispositivos](topic:units-devices). Los eventos de habilitación de personal provienen de la revisión diaria de vencimientos y requieren la funcionalidad de personal — vea [Personal y fuerza de trabajo](topic:staff-workforce). Los eventos de viajes requieren la gestión de viajes — vea [Viajes y planificación de rutas](topic:trip-management).

Los dos eventos de habilitación del personal se comportan de forma algo distinta a los demás: se generan a distancias fijas de la fecha de vencimiento — **30**, **15**, **7** y **0** días — y cada una de ellas se dispara exactamente una vez por habilitación. Los tres primeros son **Habilitación del Personal por Vencer**; el día en que caduca es **Habilitación del Personal Vencida**, con mayor severidad. No hay nada que configurar en la revisión misma; se ejecuta una vez al día para cada cuenta que tenga la funcionalidad de personal.

> **Reglas de Notificación**, **Suscripciones de Alertas**, **Plantillas de Notificación** y **Entregas de Notificaciones** solo aparecen cuando la funcionalidad de notificaciones está activada para su cuenta. Los canales **Correo** y **WhatsApp** solo aparecen cuando esas funcionalidades también están activadas. Vea el [Catálogo de funcionalidades](topic:feature-catalog).

## Otras secciones de este grupo

El grupo **Alertas y Notificaciones** también contiene **Suscripciones de Alertas** (quién sigue qué tipos de evento en qué canal), **Plantillas de Notificación** (personalice el asunto y el cuerpo de un mensaje por canal e idioma) y **Entregas de Notificaciones** (un historial de solo lectura de lo que se envió, entregó o falló). Son configuración avanzada y normalmente las configura un administrador.

## Quién puede usar esto

Los Eventos de Alerta y las Reglas de Notificación residen dentro de **Administración de Cuentas** y requieren los permisos correspondientes. Vea [Administración de Cuentas](topic:management-overview).
