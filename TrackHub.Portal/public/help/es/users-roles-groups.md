---
id: users-roles-groups
title: Usuarios, roles y grupos
description: Agregue las personas que inician sesión en su cuenta, asígneles roles y políticas, y organice unidades, personal y usuarios en grupos.
category: administration
screens: [manageAdmin]
related: [roles-and-permissions, management-overview, admin-account-setup]
tags: [usuarios, roles, políticas, grupos, permisos]
order: 20
---

# Usuarios, roles y grupos

Estas secciones se encuentran en la pantalla [Administración de Cuentas](topic:management-overview), que solo los **Gestores** pueden abrir. **Usuarios**, **Roles** y **Políticas** están bajo el grupo **Usuarios y Accesos**; **Grupos** está bajo el grupo **Flota y Rastreo**. Elija una sección en la lista de secciones para abrirla.

## Usuarios

La sección **Usuarios** administra las personas que pueden iniciar sesión en su cuenta.

Columnas: **Nombre de Usuario** (cada fila muestra el correo electrónico de la persona con su nombre de usuario debajo), **Primer Nombre**, **Apellido**, **Estado**, **Acción** y **Contraseña**.

Para agregar un usuario, presione **Agregar**. El diálogo **Detalle del Usuario** recopila:

- **Correo Electrónico** — obligatorio.
- **Contraseña** — obligatoria, y se muestra solo al crear un nuevo usuario.
- **Nombre de Usuario** — obligatorio.
- **Primer Nombre** (obligatorio), **Segundo Nombre**, **Apellido** (obligatorio), **Segundo Apellido**.
- **Fecha de Nacimiento**.
- Casillas **Activo** y **Usuario de Integración**.

Presione **Guardar**. Una nueva contraseña debe cumplir la política de contraseñas de su cuenta (el servidor rechaza las contraseñas demasiado débiles — normalmente al menos 8 caracteres con una letra mayúscula, una minúscula y un número).

Acciones de fila:

- **Editar** — reabre el diálogo **Detalle del Usuario** para cambiar los datos de la persona. El campo de contraseña se oculta al editar.
- **Eliminar** — quita al usuario (se le pide confirmar).
- **Contraseña** — el enlace en la columna **Contraseña** abre el diálogo **Actualizar Contraseña**; escriba una nueva contraseña y presione **Guardar**.
- **Estado** — un usuario que no está bloqueado muestra **Activo**. Cuando un usuario está bloqueado (por ejemplo, tras demasiados intentos fallidos de inicio de sesión) la columna muestra un botón **Desbloquear**; haga clic para desbloquear la cuenta de inmediato.

### Personas que ya ingresan a TrackHub

Una persona tiene **un solo ingreso** — su correo y una contraseña — sin importar a cuántas cuentas pertenezca. Eso es lo que permite que un consultor o un contratista trabaje en dos cuentas con el mismo ingreso.

- **Agregar por correo** (junto a **Agregar**) pide el **Correo Electrónico**, el **Nombre**, el **Apellido** y un rol, y termina en un mensaje que usted copia y envía a la persona. El mensaje se muestra **una sola vez**: el secreto que contiene no se guarda.
  - Una **dirección nueva** recibe un enlace y una **contraseña temporal**. La persona abre el enlace, elige su propia contraseña en la página **Elija su contraseña** y luego ingresa. Mientras no lo haga, el ingreso se rechaza.
  - Una dirección que **ya ingresa a TrackHub** recibe un **código de acceso**, válido por 7 días. La persona ingresa con su correo y contraseña de siempre, abre **Perfil** y lo escribe en **Acceso a otra cuenta**. Hasta entonces la fila muestra **Código de acceso pendiente**, con **Nuevo código** para emitir otro, y usted no puede ponerle una contraseña ni desbloquearla: el ingreso es de la persona, y su cuenta no decide sobre él antes de que ella acepte.
  - A una persona que ya usa su cuenta no hay que enviarle nada.
- Crear un usuario con **Agregar** para una dirección que ya existe se rechaza; use **Agregar por correo**.
- **Contraseña** — cuando usted le pone una contraseña nueva a alguien, esa persona debe elegir la suya en el próximo ingreso. Si también usa TrackHub en otra cuenta, ese acceso queda en pausa hasta que el administrador de esa cuenta le entregue un nuevo código de acceso: una contraseña que usted conoce no debe abrir la cuenta de otro.
- **Cambiar de cuenta** — una persona que pertenece a más de una cuenta ve un botón **Cambiar de cuenta** (dos flechas opuestas) en la barra superior; al abrirlo aparecen sus cuentas.
Los roles y las políticas que tiene un usuario se asignan en las secciones **Roles** y **Políticas**, no en este diálogo. **Un usuario que cree aquí no tiene ningún rol hasta que le asigne uno** — vea [Configuración de su cuenta](topic:admin-account-setup) para saber qué hacer a continuación, y en qué orden.

## Roles

Los roles agrupan permisos. Los roles integrados de su cuenta son **Gestor**, **Usuario** y **Administrador**.

La sección lista cada rol con una columna **Roles** y una columna **Acción**. Los roles no se crean ni se eliminan aquí — usted solo asigna usuarios a ellos.

Haga clic en **Asignar** en un rol para abrir el diálogo **Asignar Rol**:

- Elija un **Usuario** de la lista desplegable para agregarlo al rol.
- La tabla lista por **Nombre de Usuario** los usuarios que ya están en el rol; seleccione una o más filas para quitarlos.
- Cierre el diálogo cuando termine.

Para conocer lo que puede hacer cada rol, vea [Roles y permisos](topic:roles-and-permissions).

## Políticas

Las políticas son conjuntos de permisos más detallados: **Acceso Total**, **Administrar Usuarios**, **Solo Lectura**, **Actualización Limitada** y **Auditoría**. Esta sección controla qué usuarios tienen cada política.

La sección lista cada política con una columna **Políticas** y una columna **Acción**. Haga clic en **Asignar** para abrir el diálogo **Asignar Política**, que funciona igual que el diálogo de roles: agregue un usuario de la lista desplegable, o seleccione usuarios listados y quítelos, luego cierre.

Vea [Roles y permisos](topic:roles-and-permissions) para saber cómo se combinan los roles y las políticas.

## Grupos

Los grupos le permiten organizar unidades, personal y usuarios juntos — por ejemplo, por sucursal, región o dependencia. Las unidades y el personal se asignan a los grupos, y los grupos se asignan a los usuarios.

![Tabla de grupos con las acciones Asignar para usuarios, unidades y personal](assets/es/groups.png)

Los grupos deciden lo que ve un **Usuario** sencillo: solo las unidades y el personal de sus grupos aparecen en su mapa, en sus selectores de viajes y en sus reportes. Un Usuario sin grupos no ve nada. Los Gestores y Administradores ven todo lo de la cuenta sin importar los grupos.

Columnas: **Grupos** (nombre), **Descripción**, **Acción**, **Usuarios**, **Unidades** y **Personal**.

Para agregar un grupo, presione **Agregar**. El diálogo **Detalle del Grupo** solicita un **Nombre** (obligatorio), una **Descripción** (obligatoria) y una casilla **Activo**. Presione **Guardar**.

Acciones de fila:

- **Editar** y **Eliminar** en la columna **Acción** cambian o quitan el grupo (la eliminación pide confirmar).
- **Asignar** en la columna **Usuarios** abre el diálogo **Asignar Usuario**: agregue usuarios al grupo desde la lista desplegable, o seleccione usuarios listados y quítelos.
- **Asignar** en la columna **Unidades** abre el diálogo **Asignar Unidad**: agregue unidades al grupo desde la lista desplegable, o seleccione unidades listadas y quítelas.
- **Asignar** en la columna **Personal** abre el diálogo **Asignar Personal**: agregue miembros del personal al grupo desde la lista desplegable, o seleccione miembros listados y quítelos. Un miembro del personal inactivo no se puede agregar.
