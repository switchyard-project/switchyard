# 14 · Operación, edición e historial del almacén

Issue: [#41](https://github.com/switchyard-project/switchyard/issues/41).

## Qué cambia para quien lo usa

La entrada muestra almacenes. Al abrir uno aparece su nombre y la vista **Actividad**, con el plano de consulta. Los enlaces internos son Actividad, Robots, Tareas, Historial y Diseño; la flecha de vuelta y el logotipo llevan a la selección de almacenes.

El mapa operativo se ajusta al contenedor sin barras de desplazamiento. Usa celdas redondeadas, símbolos de estantería/carga y robots dibujados como vehículos. Conserva la paleta semántica y los modos claro y oscuro. En planos muy grandes, las celdas se hacen pequeñas; el editor conserva las coordenadas numéricas para poder trabajar con precisión.

**Diseño** conserva el dibujo por arrastre y el formulario. La ficha de una zona añade Editar y Borrar. Editar conserva su ID. La eliminación pide confirmación y no altera otras zonas.

Las tareas eligen recogida y entrega en un plano en miniatura. Se puede seleccionar una celda exacta o pulsar directamente una estantería para elegir un acceso. El selector toma la celda transitable del perímetro más cercana a la parte pulsada. Las estanterías sin acceso siguen fuera de la selección. El selector admite clic, toque y flechas/Intro. El control de cada celda cubre toda su superficie, incluidos los bordes y las esquinas. Una elección se guarda al enviar el formulario. [Issue #43](https://github.com/switchyard-project/switchyard/issues/43).

Solo las tareas pendientes, todavía sin robot, permiten Editar y Borrar. Las completadas aparecen en **Historial** y siguen guardadas en SQLite. El listado de la API mantiene todos los estados por compatibilidad; cada página filtra el suyo.

## Recorrido del código

| Archivo / método | Responsabilidad |
| --- | --- |
| `warehouse-context.js / loadWarehouseContext` | Conserva `?warehouse=ID`, carga el nombre y actualiza cabecera y título. |
| `activity.js / refresh` | Consulta la instantánea del almacén cada segundo con la pestaña visible y conserva la vista anterior si falla la consulta. |
| `plan-view.js / drawPlan` | Renderiza el SVG con zonas, robots, selección y rutas previstas. |
| `WarehouseActivityRepository.Get` | Calcula las [rutas previstas en la API](23-rutas-en-paralelo.md) desde la instantánea. Cada paso se valida al solicitar el movimiento. |
| `warehouse-geometry.js / shelfAccessCells` | Enumera las celdas contiguas a cada lado de una estantería y descarta las que quedan fuera del plano o dentro de otro estante. |
| `task-locations.js / mountTaskLocations` | Conserva por separado el nombre elegido y las coordenadas del acceso. Vuelve a comprobar que las coordenadas sean transitables antes de guardar. |
| `tasks-dashboard.js` | Crea y edita tareas, muestra solo las activas y ofrece acciones permitidas. |
| `history.js` | Presenta las entregas completadas, de la última a la primera. |
| `warehouse-dashboard.js` | Mantiene selección, borrador y estado de edición de una zona. |
| `warehouse-map.js / updateZones` | Actualiza zonas modificadas y conserva los botones que no han cambiado para no perder el foco durante las consultas. |
| `TransportTaskRepository.Update / Delete` | Modifica únicamente registros con `robot_id IS NULL AND completed=0`. |
| `WarehouseRepository.SaveZone / DeleteZone` | Inserta o actualiza conservando ID y aplica las comprobaciones espaciales en la escritura SQL. |

`TransportTaskResponse.PickedUp` permite dibujar el camino hacia la recogida o hacia la entrega según la fase guardada. No se calcula la fase a partir de una animación.

## Contratos añadidos

Todos requieren sesión y permiso de gestión sobre el almacén del recurso.

| Petición | Resultado |
| --- | --- |
| `PUT /api/tasks/{id}` | Recibe el mismo cuerpo que crear una tarea. 200 si sigue pendiente; 409 si está asignada, cambia de almacén o cubre una estantería. |
| `DELETE /api/tasks/{id}` | 204 si se elimina una tarea pendiente; 409 si ya no está disponible. |
| `PUT /api/warehouses/{id}/zones/{zoneId}` | Cuerpo `CreateZoneRequest`. 200 al actualizar; 409 ante incompatibilidad. |
| `DELETE /api/warehouses/{id}/zones/{zoneId}` | 204 al borrar; 409 si no existe o contiene puntos de tareas vigentes. |

La validación de datos sigue en los contratos. La API verifica las coordenadas y aplica los permisos; ocultar un botón no sustituye esas comprobaciones.

## Decisiones que conviene explicar

**¿Por qué bloquear la edición desde la asignación?** No podemos saber si el cliente ya ha leído la orden. Cambiarla mientras trabaja introduciría una carrera. La condición está en el propio UPDATE/DELETE y compite con la asignación en SQLite; no es un «consultar primero y escribir después» sin protección.

**¿Qué impide que una estantería aparezca sobre un robot?** La escritura comprueba posiciones, puntos de tareas sin terminar, otras zonas y límites. Mover o cambiar una bahía/cargador que contiene puntos de una tarea vigente se rechaza; renombrarla sin cambiar su geometría sí se permite. Un estante existente puede seguir siendo un obstáculo y obligar a recalcular caminos; no reservamos el trayecto completo.

**¿La línea del mapa es una reserva?** No. Es una previsión calculada con los últimos datos. La posición válida es la que confirma la API en cada paso. Tampoco garantiza que nunca haya interbloqueos.

**¿Cómo se elige el acceso a un estante?** Se comparan las celdas vecinas con la celda pulsada contando diferencias de filas y columnas. El nombre guardado es el del estante y el robot recibe las coordenadas del pasillo más cercano. Elegir otra parte del estante o una celda del pasillo permite ajustar el recorrido.

**¿Por qué SVG?** Permite ajustar la planta a distintos tamaños sin un lienzo desplazable, mantener símbolos nítidos y ofrecer controles con nombre accesible en el selector.

**¿Por qué no borrar tareas completadas?** Son el registro de lo sucedido. Separarlas en otra página despeja el trabajo pendiente sin perder trazabilidad.

## Comprobaciones

Pruebas de API: modificación y eliminación pendiente, bloqueo tras asignación, límites y ocupación de zonas, acceso a recursos ajenos. Pruebas de Chromium: arrastre, edición/borrado de zonas, selección exacta de celdas y accesos a estanterías con ratón y teclado, tareas pendientes, mapa de consulta, planta de 50 × 50, temas, ancho móvil y reglas de accesibilidad con axe. La matriz y los comandos están en [ejecución](../ejecucion.md) y [tests/browser](../../tests/browser/README.md).

Límites: no hay deshacer, versionado optimista entre dos ediciones humanas simultáneas ni paginación del historial. Dos ediciones válidas de una tarea aún pendiente pueden sobrescribirse; la protección implementada es frente a asignación/ejecución, no frente a toda edición concurrente.
