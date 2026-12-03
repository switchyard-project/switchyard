# 11 · Recorrer una tarea en el plano

> Documento de una entrega anterior. Para ejecutar la versión actual, consulta [acceso y roles](../acceso-y-roles.md) y [ejecución](../ejecucion.md). La API ahora requiere autenticación; el alta habitual pide un nombre y genera el ID, el cliente automático reclama tareas y la web selecciona celdas exactas. Las entregas terminadas están en Historial. Los ejemplos antiguos de peticiones anónimas o de registro desde consola no describen el arranque actual.


Una tarea puede indicar las celdas de recogida y entrega. Cuando se la asignas a un robot colocado y con su cliente en modo automático, avanza una celda por consulta. El plano consulta las posiciones cada segundo mientras está visible. La tarea queda completada cuando el robot llega a la entrega después de la recogida. [Issue #35](https://github.com/switchyard-project/switchyard/issues/35)

## Demostración

1. Crea un almacén de al menos cinco columnas y tres filas. Dibuja una estantería de una celda en la fila 2, columna 2.
2. En **Robots**, registra `RUTA-01` y colócalo en la fila 2, columna 1.
3. Con la API en marcha, arranca ese cliente en una segunda terminal. En Visual Studio puedes usar el perfil `Robot.Auto` con el mismo identificador y dirección.

   ```powershell
   dotnet run --project src/Switchyard.Robot --configuration Release -- --auto RUTA-01 http://localhost:5080
   ```

4. En **Tareas**, selecciona **Entrada manual** y escribe un nombre para la recogida y otro para el destino. Abre **Recorrido por el plano** e indica recogida en fila 2, columna 3 y entrega en fila 2, columna 5. Crea la tarea y asígnasela al robot.
5. Abre **Plano**. El robot rodea la estantería por la fila 1 y termina en la fila 2, columna 5. Vuelve a **Tareas** para comprobar que figura como completada.

Asigna las tareas con recorrido desde el panel de **Tareas**. También puedes [elegir zonas por nombre](12-tareas-desde-zonas.md) para crear una tarea con coordenadas. Si el robot empieza sin posición, espera a que la guardes en **Robots**. Si otro robot bloquea el paso, espera y vuelve a buscar un camino en la siguiente petición. Las tareas creadas con solo nombres conservan la entrega simulada de la [versión anterior](09-robot-automatico.md).

## Contrato y persistencia

| Petición | Resultado |
| :--- | :--- |
| `POST /api/tasks` | Admite `pickupCell` y `destinationCell`, cada una con `row` y `column`. Las dos se omiten o se incluyen juntas. Devuelve `400` si falta una o sale del almacén y `409` si alguna cae sobre una estantería. |
| `GET /api/robots/{robotId}/tasks/assigned` | Incluye las celdas y el último `step` registrado. El primer paso que pide el cliente es el 1. |
| `PUT /api/robots/{robotId}/tasks/{taskId}/steps/{step}` | Responde con `status`, `position` y `pickedUp`. Los estados son `moving`, `blocked`, `unplaced` y `completed`. Repetir un paso guardado devuelve el estado actual sin volver a mover el robot. Saltarse un paso devuelve `409`. |
| `PUT /api/robots/{robotId}/tasks/{taskId}/completion` | Devuelve `409` si se intenta completar antes de tiempo una tarea con coordenadas. |

SQLite guarda el número de paso y si la carga fue recogida en `transport_tasks`, y la celda en `robot_positions`. La actualización se confirma en una transacción. Tras reiniciar, el cliente lee la asignación y continúa con el siguiente paso. Cuando espera porque el camino está bloqueado, conserva la posición y el número de paso. Si la espera coincide con la recogida, guarda esa recogida para poder continuar hacia la entrega.

## Recorrido del código

| Pieza | Qué hace |
| :--- | :--- |
| [AutomaticWorker](../../src/Switchyard.Robot/AutomaticWorker.cs) | Consulta la tarea cada dos segundos y pide por HTTP el siguiente paso. |
| [TaskMovementController](../../src/Switchyard.Api/Controllers/TaskMovementController.cs) | Recibe el paso y devuelve el resultado del movimiento. |
| [TaskMovementRepository](../../src/Switchyard.Api/Data/TaskMovementRepository.cs) | Dentro de una transacción, lee las estanterías y las posiciones de otros robots del almacén, elige el siguiente objetivo y registra el movimiento y el progreso. |
| [GridPath](../../src/Switchyard.Api/Data/GridPath.cs) | Hace una búsqueda en anchura (BFS). Usa una cola para visitar las celdas por orden de distancia y devuelve la primera celda del camino encontrado. Explora cuatro vecinos por celda, sin diagonales. |
| [Plano](../../src/Switchyard.Api/wwwroot/warehouse-dashboard.js) | Lee la posición de cada robot de la API y mueve su marcador. |

## Preguntas para la defensa

- **¿Por qué usar BFS?** Cada desplazamiento cuesta un paso. La cola explora primero las celdas a menor distancia, así que el primer camino encontrado tiene el menor número de pasos con los obstáculos leídos.
- **¿Qué pasa si dos robots quieren entrar a la vez en la misma celda?** SQLite deja entrar a un escritor a la vez. La API lee los obstáculos y guarda la posición en la misma transacción de escritura. La segunda petición calcula el paso con la posición que dejó la primera. La clave única de la base también impide dos robots por celda.
- **¿Qué pasa si se pierde una respuesta?** El número de paso queda persistido con el movimiento. Repetir un paso aplicado no repite el desplazamiento.
- **¿Pueden dos robots quedarse esperando?** Sí. Por ejemplo, si se encuentran de frente en un pasillo estrecho y no hay salida lateral. En esta versión vuelven a consultar el mapa. La resolución de interbloqueos y las reservas futuras quedan pendientes. Actividad calcula las [rutas previstas en paralelo](23-rutas-en-paralelo.md). La [asignación por distancia](17-asignacion-por-camino.md) se decide al iniciar la tarea.

## Comprobaciones

Las [pruebas de API](../../tests/Switchyard.Tests/TaskMovementTests.cs) cubren el rodeo, las coordenadas inválidas, la recogida, el reinicio, los reintentos y dos peticiones simultáneas a la misma celda. La [prueba de Chromium](../../tests/browser/warehouse-editor.test.cjs) crea y asigna una tarea desde el formulario, arranca un proceso de robot y comprueba su posición durante el recorrido y su llegada.
