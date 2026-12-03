# 17 · Asignación por el camino más corto

Cuando un cliente robot pide trabajo, la API busca qué robot puede llegar en menos pasos a la recogida de una tarea con coordenadas. Cuenta como disponible un robot del mismo almacén, con posición, sin tarea activa y con comunicación en los últimos 15 segundos. [Issue #47](https://github.com/switchyard-project/switchyard/issues/47)

## Cómo probarlo

1. Arranca la demo en Desarrollo y espera a que se conecten los tres clientes.
2. En **Tareas**, crea una entrega desde fila 1, columna 2 hasta **Recepción**. Atlas empieza en fila 1, columna 1 y tiene un paso hasta la recogida.
3. Abre **Actividad** o **Tareas** y comprueba la asignación automática. Al terminar puedes comprobar el robot en **Historial**.

## Qué hace la API

- Cada robot sigue consultando `POST /api/robots/{id}/tasks/claim`. Si ya tiene una tarea activa, recibe esa tarea. Si está libre, su consulta puede iniciar una asignación.
- [TransportTaskRepository.Claim](../../src/Switchyard.Api/Data/TransportTaskRepository.cs) recorre las tareas pendientes del almacén de la más antigua a la más reciente. Si alguna recogida queda aislada, la deja pendiente y prueba la siguiente.
- Para una tarea con coordenadas, [GridPath.FindNearest](../../src/Switchyard.Api/Data/GridPath.cs) ejecuta una búsqueda en anchura desde la recogida. Cada movimiento de la cuadrícula cuesta un paso. Los robots no disponibles y las estanterías bloquean el camino. El primer robot disponible que encuentra es el destino de la búsqueda. Si hay empate, gana el primero que encuentra la búsqueda según el orden de sus vecinos. El camino se puede recorrer en sentido inverso hasta la recogida.
- SQLite guarda la decisión en la misma transacción que lee el estado del almacén. La API solo devuelve al solicitante su propia asignación. El robot elegido puede leer la suya en la siguiente consulta.

La asignación manual sigue disponible. Una reclamación hecha con permiso de gestión conserva la elección explícita del robot en la petición. Las tareas anteriores con solo nombres se reclaman por antigüedad. El contrato HTTP y el esquema de datos permiten el cambio sin añadir campos.

## Preguntas para la defensa

- **¿Por qué buscar desde la recogida?** Con una sola búsqueda se comparan todos los robots. La cola procesa las celdas por número de pasos. Cuando llega al primer robot disponible, ya ha probado las rutas más cortas.
- **¿Qué pasa si dos robots piden una tarea a la vez?** La transacción de escritura serializa selección y asignación. La segunda petición ve la tarea ya asignada y al robot ocupado.
- **¿Y si luego cambia el mapa?** El movimiento vuelve a calcular el camino en cada paso con la situación actual. La decisión optimiza la llegada a la recogida en ese momento.

## Comprobaciones

Las [pruebas de API](../../tests/Switchyard.Tests/ShortestAssignmentTests.cs) verifican un rodeo por estanterías, la prioridad de las rutas sobre el orden de consulta, la comunicación reciente, las peticiones simultáneas y las recogidas aisladas.

## Evolución: modos desde la web

La [entrega 19](19-modos-de-robot.md) añade el modo persistido: solo los robots automáticos participan en este reparto. Los manuales siguen ejecutando las tareas que un gestor les asigna explícitamente. La selección por camino más corto se conserva entre los candidatos automáticos.
