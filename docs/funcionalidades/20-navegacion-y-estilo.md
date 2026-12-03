# 20 · Navegación y controles coherentes

Issue: [#51](https://github.com/switchyard-project/switchyard/issues/51).

El nombre del almacén aparece por encima de Actividad, Robots, Tareas, Historial y Diseño. El orden es el mismo en el HTML y en pantalla: volver a almacenes, título, pestañas y contenido. Así también coincide el recorrido con teclado o lector de pantalla.

## Qué cambia en la interfaz

- Volver a almacenes, Usuarios y Salir comparten bordes, colores, estados de foco y tamaño de los controles secundarios. Usuarios marca la página activa.
- Diseño permanece oculto mientras se carga la sesión y solo se muestra al administrador o al gestor autorizado. Escribir la URL como empleado devuelve a Actividad; la API sigue rechazando operaciones de diseño.
- La cabecera admite varias filas y nombres largos. En móvil conserva los controles de sesión y tema sin crear desplazamiento horizontal.
- Equipo e Historial usan el encabezado con espaciado de los demás paneles. Los nombres, correos, mensajes y rutas pueden partirse sin salir de sus contenedores.
- Los campos de texto usan la tipografía de la aplicación. Los identificadores y comandos técnicos conservan su formato propio. Las casillas de almacenes y cuenta activa tienen el tamaño de una casilla, no el de un campo de texto.
- El control de modo aparece al principio de Robots, antes del listado. Los datos de comunicación siguen visibles en móvil y las credenciales se despliegan en una fila separada de la ficha.
- Cambiar de gestor a empleado mientras se edita una tarea sale de la edición y vuelve a preparar una tarea nueva, que el empleado sí puede crear.

## Vistas de la entrega

Capturas de la aplicación con la base temporal de demostración:

![Panel de Robots en modo claro, con el nombre del almacén antes de las pestañas y el control de modo antes del listado.](../assets/panel-robots.png)

![Gestión del equipo en modo oscuro, con encabezados, formulario y casillas alineados.](../assets/panel-users.png)

## Recorrido del código

`warehouse.html`, `robots.html`, `tasks.html`, `history.html` y `design.html` sitúan físicamente `.page-heading` antes de `.section-nav`. `warehouse-context.js` sigue rellenando el nombre y conservando `?warehouse=ID` en los enlaces.

`session.js` calcula `data-can-manage-warehouse` a partir de la sesión actual. `operations.css` lo usa para ocultar gestión de robots, asignación y diseño antes de cargar permisos y tras un cambio de rol. Los enlaces de Diseño llevan además `hidden`, que el módulo retira únicamente cuando corresponde. No se depende de que su dirección sea relativa: después de añadir el contexto puede ser una URL absoluta.

`styles.css` conserva la estructura compartida y la tipografía; `operations.css` reúne los ajustes de navegación, formularios, filas y pantallas pequeñas. Ambos consumen los colores semánticos de `theme.css`: no se introduce otra paleta ni se guarda un tema por página. El botón principal conserva el color de acción incluso dentro de `.actions`.

`users.html` utiliza las mismas clases de encabezado, ayuda y mensajes que el resto. `users.js` marca la contraseña como obligatoria solo al crear una cuenta. Los cambios de permisos siguen el comportamiento de la [entrega 18](18-permisos-en-sesion.md).

## Comprobaciones y preguntas para la exposición

Chromium recorre almacenes, actividad, diseño, robots, tareas, historial y usuarios en claro y oscuro; comprueba el orden del título y las pestañas, las superficies compartidas, ausencia de desbordamiento en móvil y reglas WCAG A/AA con axe. También comprueba que un empleado no ve Diseño ni los controles de gestión, incluso al abrir directamente la URL del editor. Se revisan capturas reales de los paneles en escritorio y móvil.

**¿Ocultar pestañas es suficiente para proteger el diseño?** No. La API verifica rol y almacén con `AccessFilter`. La ocultación evita mostrar una herramienta que no se puede utilizar; no sustituye la autorización.

**¿Por qué mover el HTML y no usar `order` en CSS?** El orden de lectura, tabulación y presentación debe coincidir. El cambio estructural es pequeño y no necesita otro componente JavaScript.

**¿Se han probado teléfonos físicos?** Se ha comprobado Chromium con anchura móvil y entrada táctil simulada. No equivale a probar todos los navegadores o dispositivos ni a una auditoría completa de accesibilidad.
