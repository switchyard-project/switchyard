# 10 · Colocar robots en el plano

> Documento de una entrega anterior. Para ejecutar la versión actual, consulta [acceso y roles](../acceso-y-roles.md) y [ejecución](../ejecucion.md). La API ahora requiere autenticación; el alta habitual pide un nombre y genera el ID, el cliente automático reclama tareas y la web selecciona celdas exactas. Las entregas terminadas están en Historial. Los ejemplos antiguos de peticiones anónimas o de registro desde consola no describen el arranque actual.


Cada robot registrado puede tener una posición guardada en SQLite. En **Robots** eliges su celda. En **Plano** ves el marcador en esa fila y columna. [Issue #33](https://github.com/switchyard-project/switchyard/issues/33)

## Demostración

1. Abre un almacén y registra dos robots en **Robots**.
2. Debajo del registro, en **Colocar un robot en el plano**, selecciona uno e indica una celda libre, por ejemplo fila 2 y columna 3.
3. Pulsa **Guardar posición** y abre **Plano**. El marcador muestra el identificador del robot. La lista bajo el plano muestra las coordenadas completas.
4. Con el plano abierto en otra pestaña, guarda una posición distinta para el mismo robot. Su marcador cambia de celda en la siguiente consulta del plano cuando la pestaña está visible. También puedes pulsar **Actualizar**.
5. Intenta colocar el segundo robot en esa celda. El panel muestra un conflicto y conserva la posición del primero. Reinicia con el mismo archivo SQLite para comprobar que el plano vuelve a mostrarla.

Los índices empiezan en 1 arriba a la izquierda. Una estantería ocupa las celdas de su rectángulo. Las bahías y los puntos de carga permiten colocar un robot, con una sola posición por celda en cada almacén.

## Contrato y almacenamiento

| Petición | Resultado |
| :--- | :--- |
| `PUT /api/robots/{id}/position` | Guarda `{ "row": 2, "column": 3 }` y devuelve la posición con `200`. Responde `400` si las coordenadas salen del almacén, `404` si no existe el robot y `409` si la celda está ocupada. |
| `GET /api/robots/{id}` y `GET /api/robots?warehouseId=…` | Incluyen `position` como un objeto con fila y columna. Los robots pendientes de colocar llevan `null`. |
| `POST /api/warehouses/{id}/zones` | También devuelve `409` si una estantería nueva cubriría una celda ocupada por un robot. |

La tabla `robot_positions` guarda una fila por robot y usa una restricción única por almacén, fila y columna. Los datos anteriores conservan sus registros y aparecen sin posición hasta que los sitúes. El robot conserva su almacén de registro. La aplicación toma de ahí el almacén al guardar la celda.

## Recorrido del código

| Pieza | Qué hace |
| :--- | :--- |
| [RobotsController](../../src/Switchyard.Api/Controllers/RobotsController.cs) | `SetPosition` comprueba el robot, sus límites y traduce el resultado de la escritura a HTTP. |
| [RobotRepository](../../src/Switchyard.Api/Data/RobotRepository.cs) | `TrySetPosition` comprueba que la celda está libre y guarda la posición en una sentencia. `GetById` y `GetAll` leen la posición cuando existe. |
| [WarehouseRepository](../../src/Switchyard.Api/Data/WarehouseRepository.cs) | `CreateZone` comprueba en la propia escritura que una estantería no cubra una posición de robot. |
| [Formulario de posición](../../src/Switchyard.Api/wwwroot/robot-card.js) | Recoge coordenadas, guarda por HTTP y solicita la lista actualizada. |
| [Plano](../../src/Switchyard.Api/wwwroot/warehouse-dashboard.js) | Solicita las posiciones una vez por segundo con el plano visible. [Los marcadores](../../src/Switchyard.Api/wwwroot/warehouse-map.js) se sitúan en la cuadrícula y sus coordenadas se leen también en texto. |

Las posiciones se consultan cada segundo con la pestaña visible, al volver a la pestaña y al pulsar **Actualizar**. Si falla su consulta, el plano conserva los últimos marcadores y avisa. La edición de zonas conserva su propia consulta.

## Preguntas para la defensa

- **¿Qué ocurre si dos robots se colocan a la vez en una celda?** SQLite ejecuta las escrituras de una en una. Cada escritura comprueba la ocupación y guarda en la misma sentencia. La segunda ve el resultado de la primera y devuelve conflicto. El mismo criterio se aplica si la otra escritura intenta crear una estantería.
- **¿Para qué sirve la posición inicial?** Es el punto de partida para que el robot pueda [recorrer una tarea](11-movimiento-en-el-plano.md).

## Comprobaciones

Las [pruebas de almacén](../../tests/Switchyard.Tests/WarehouseTests.cs) comprueban límites, celdas ocupadas, concurrencia, separación de almacenes, repetición del guardado y persistencia tras reiniciar. [Chromium](../../tests/browser/warehouse-editor.test.cjs) coloca y recoloca un robot en el panel y comprueba la actualización del plano abierto en otra pestaña.

La interfaz de colocación de esta entrega fue sustituida por el minimapa de cada ficha en la [entrega 22](22-fichas-y-conexion-de-robots.md); el módulo actual es `robot-card.js`.
