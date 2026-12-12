# Qué hace el navegador

La API sirve archivos estáticos desde [wwwroot](../src/Switchyard.Api/wwwroot). Una vez descargados, HTML, CSS y JavaScript se interpretan en el navegador de cada persona. No hay un framework de frontend ni un servidor Node en la aplicación; Node se usa en las pruebas del navegador.

## Mapa de páginas

| Página | Módulos principales | Responsabilidad |
| --- | --- | --- |
| [index.html](../src/Switchyard.Api/wwwroot/index.html) | `warehouses-dashboard.js` | Abrir un almacén. El administrador también puede crearlo, editarlo y eliminarlo. |
| [warehouse.html](../src/Switchyard.Api/wwwroot/warehouse.html) | `activity.js`, `plan-view.js` | Mapa operativo de consulta y rutas previstas. |
| [design.html](../src/Switchyard.Api/wwwroot/design.html) | `warehouse-dashboard.js`, `warehouse-map.js` | Editor por formulario o arrastre; consulta de características, edición y borrado. |
| [robots.html](../src/Switchyard.Api/wwwroot/robots.html) | `dashboard.js`, `robot-card.js` | Registro, edición, borrado, modo, colocación y conexión por ficha. |
| [tasks.html](../src/Switchyard.Api/wwwroot/tasks.html) | `tasks-dashboard.js`, `task-locations.js`, `task-assignment.js` | Crear tareas pendientes o asignadas a un robot manual, elegir celdas y gestionar pendientes. |
| [history.html](../src/Switchyard.Api/wwwroot/history.html) | `history.js` | Consultar tareas completadas. |
| [login.html](../src/Switchyard.Api/wwwroot/login.html) | `login.js` | Iniciar sesión. |
| [users.html](../src/Switchyard.Api/wwwroot/users.html) | `users.js` | Administración de cuentas y permisos. |

[warehouse-context.js](../src/Switchyard.Api/wwwroot/warehouse-context.js), `loadWarehouseContext`, valida el parámetro `warehouse` y consulta el almacén. Mantiene sus enlaces y sitúa su nombre por encima de las pestañas. El parámetro mantiene contexto, no concede autorización.

Las cinco secciones comparten la misma cabecera. La flecha vuelve a Almacenes. Junto al selector de tema se agrupan las acciones de sesión, incluida la entrada a Usuarios para el administrador. El nombre del almacén aparece sobre el título de la sección y la pestaña activa se identifica también con `aria-current`. En pantallas estrechas el tamaño del título se ajusta al ancho disponible para mantener alineadas las pestañas entre secciones.

## Transporte y actualización

[http-client.js](../src/Switchyard.Api/wwwroot/http-client.js), `requestJson`, centraliza petición, antifalsificación, diez segundos de espera, cancelación y mensajes HTTP. El módulo de sesión realiza sus propias peticiones porque debe obtener la identidad antes de que ese transporte la exija.

[collection-panel.js](../src/Switchyard.Api/wwwroot/collection-panel.js), `mountCollectionPanel`, comparte registro y consulta de listas. `submit` conserva el formulario si falla, impide envíos duplicados mientras espera y, tras éxito, espera una lectura anterior antes de consultar el nuevo estado. `refresh` reutiliza una petición pendiente: no lanza otra consulta idéntica por cada pulsación.

| Consulta | Frecuencia prevista con la pestaña visible | Dónde |
| --- | --- | --- |
| Colecciones de formularios | 5 segundos | `collection-panel.js` |
| Actividad del almacén | 1 segundo | `activity.js` |
| Sesión y permisos | 5 segundos y al recuperar foco/visibilidad | `session.js` |
| Avisos | 2 segundos | `notifications.js` |

Son intervalos de consulta, no garantías de latencia. El servidor puede tardar y los navegadores limitan temporizadores. Si falla Actividad, el plano conserva lo último recibido y advierte que puede estar desactualizado. No hay una animación que decida el movimiento por su cuenta ni un canal WebSocket.

## Editor: de un gesto a una zona

```mermaid
flowchart TD
    G["Puntero o formulario"] --> R["Rectángulo en celdas"]
    R --> B["Borrador y validación visual"]
    B --> Confirmar["Guardar"]
    Confirmar --> API["API valida y escribe"]
    API -->|"correcto"| Plano["Refrescar zonas guardadas"]
    API -->|"conflicto"| Conservar["Conservar borrador y explicar error"]
```

[warehouse-geometry.js](../src/Switchyard.Api/wwwroot/warehouse-geometry.js) contiene funciones pequeñas: `cellAtPoint` traduce píxeles a celda según el tamaño visible; `rectangleBetween` normaliza arrastres en cualquier dirección; `placementError` comprueba límites y solapamientos; `zoneContainsCell` y `shelfAccessCells` ayudan a seleccionar zonas y accesos.

[warehouse-map.js](../src/Switchyard.Api/wwwroot/warehouse-map.js), `mountWarehouseMap`, mantiene borrador, gesto, selección y nodos de zonas. La captura de puntero permite acabar un arrastre fuera de la celda inicial. Cancelar el gesto restaura el borrador anterior. Actualizar las zonas conserva los botones que no cambiaron para no perder foco o selección. En pantallas táctiles se distingue explorar de dibujar.

[warehouse-dashboard.js](../src/Switchyard.Api/wwwroot/warehouse-dashboard.js) sincroniza formulario, dibujo y ficha. Seleccionar una zona muestra nombre, tipo y medidas; editarla cambia la zona existente, no crea una segunda encima. El servidor repite todas las comprobaciones necesarias frente a cambios de otras personas.

## Plano operativo y minimapas

[plan-view.js](../src/Switchyard.Api/wwwroot/plan-view.js), `drawPlan`, dibuja una vista SVG adaptable con zonas, robots y rutas. En Actividad se selecciona un robot mediante clic, toque, Intro o espacio. Los minimapas mantienen su propio callback para elegir una celda.

En Actividad, el panel ajusta su ancho a las proporciones del plano y al espacio disponible bajo las pestañas. En escritorio los robots y avisos aparecen a su derecha. En móvil pasan debajo.

El plano y los minimapas usan los mismos símbolos que Diseño para estanterías, bahías y puntos de carga. En una zona de 1×1 o cuando el nombre completo no cabe, se muestra solo el símbolo. Si hay espacio, `drawZoneLabel` coloca el nombre encima del símbolo en una o dos líneas. En zonas altas y estrechas puede girar el nombre y mantener el símbolo vertical.

`zoneLabelSpace` busca espacio libre sin tapar robots, rutas, destinos ni la celda seleccionada. Si toda la zona está ocupada, el rótulo reaparece cuando queda espacio. El desplegable **Nombres de las zonas** permite consultar cada nombre completo, su categoría y su celda de origen en todo momento.

En tareas, pulsar una estantería permite seleccionar una celda de acceso; la coordenada enviada es transitable. En colocación de robots no se utiliza ese atajo para aceptar el interior de una estantería. Los minimapas no sustituyen las validaciones de ocupación del servidor.

El foco, el paso del puntero y la selección utilizan el mismo rectángulo redondeado que las celdas, con borde verde y relleno suave. La superficie que recibe el clic sigue cubriendo la celda completa, incluidas sus esquinas: el aspecto redondeado no debe dejar huecos que impidan elegirla. Las flechas del teclado y la selección confirmada siguen disponibles.

En Actividad, `activity.js` asocia cada recorrido con la recogida o entrega actual de su tarea. `drawPlan` marca esa celda y solo dibuja una línea si la previsión empieza en el robot y termina en ese objetivo. La línea discontinua, su flecha, el marco del robot y su ficha comparten color. Los robots sin posición no desplazan la correspondencia de colores entre mapa y fichas.

El marco señala la **celda exacta**, incluso dentro de una bahía grande o en un pasillo elegido para una tarea anterior. No se mueve el destino a otra zona para que el dibujo parezca correcto. Si no hay camino, se mantiene el objetivo marcado sin inventar una línea; tras recoger, el marco pasa a la entrega. Las rutas se dibujan antes que los robots para no taparlos y siguen siendo previsiones, no reservas.

La selección se guarda por ID entre consultas. El robot seleccionado conserva el resaltado en el plano, la ruta y el listado. La ficha muestra conexión, modo, posición, tarea y objetivo, y enlaza al registro del mismo almacén. Un robot sin posición se selecciona en la lista. Al desaparecer el robot se cierra la ficha.

**Ampliar plano** conserva el mismo SVG y el mismo sondeo al entrar en pantalla completa. Cuando el navegador carece de esa capacidad o rechaza la petición, se usa un diálogo modal. El botón de salida devuelve el plano a su lugar.

El historial recibe una colección ya ordenada con la fecha de cada entrega. El navegador la muestra en la zona horaria del dispositivo e indica las fechas desconocidas. El nombre del robot es su nombre visible actual.

![Actividad: recorridos con flecha, objetivos marcados y fichas de robot.](assets/warehouse-activity.png)

![Minimapa: selección y foco redondeados sobre las celdas.](assets/minimap-selection.png)

## Fichas, permisos y avisos

`createRobotCard` en [robot-card.js](../src/Switchyard.Api/wwwroot/robot-card.js) conserva su elemento DOM entre consultas. `update` aplica estado, modo y disponibilidad; `perform` evita acciones simultáneas desde esa ficha y muestra su resultado. Una acción fallida no se presenta como conexión confirmada.

[session.js](../src/Switchyard.Api/wwwroot/session.js) consulta la identidad y aplica los controles visibles. Si se retira acceso, redirige fuera del almacén. Ocultar Diseño, credenciales o Usuarios evita ofrecer acciones inútiles; **AccessFilter es quien impide usarlas**.

[notifications.js](../src/Switchyard.Api/wwwroot/notifications.js) consulta eventos con cursor. La primera carga no dispara una ráfaga de avisos antiguos; después muestra como máximo tres simultáneos y conserva hasta veinte entradas visibles en la lista. El cursor se asocia a usuario y almacén en `sessionStorage`. Ese almacenamiento es una ayuda del navegador, no la fuente persistente de los eventos.

Los textos variables se insertan con `textContent`. Los fragmentos `innerHTML` de diálogos son estructura fija, no nombres recibidos. Esa distinción importa al explicar por qué un nombre que contiene HTML debe mostrarse como texto.

## Temas y accesibilidad

[theme.js](../src/Switchyard.Api/wwwroot/theme.js) se carga pronto para aplicar preferencia guardada o la del sistema; escucha cambios entre pestañas y tolera que el almacenamiento no esté disponible. [theme.css](../src/Switchyard.Api/wwwroot/theme.css) define colores semánticos compartidos. Otros estilos distribuyen páginas, operaciones y editor; no son capas de servidor.

Hay textos alternativos, foco, controles de teclado, etiquetas y avisos accesibles. Los estados no dependen solo del color. Las pruebas [de Chromium](../tests/browser/warehouse-editor.test.cjs) revisan dibujo, teclado, móvil, foco, red, roles y contraste con axe. Una suite automática no sustituye una auditoría completa de accesibilidad ni probar todos los teléfonos.
