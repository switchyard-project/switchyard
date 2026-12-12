<p align="center">
  <img src="assets/headers/system.svg" alt="Switchyard · El sistema" width="100%">
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="36"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="36"></a>
  <a href="ejecucion.md"><img src="assets/nav/start.svg" alt="Primera entrega" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

# Qué se guarda y cómo se comparte

El recurso compartido principal es el **estado del almacén en SQLite**. Varias peticiones pueden intentar asignar la misma tarea, colocar robots en la misma celda o cambiar el plano mientras otro cliente pide avanzar. El navegador no puede resolver esos conflictos por su cuenta.

## Dos decisiones distintas

En el plano de ejemplo, Atlas sale de (1, 1) y tiene que recoger en (1, 6). Puede avanzar cinco veces hacia la derecha. Si otro robot ocupa (1, 3), la misma línea recta ya no sirve.

| Pregunta | Qué hace el servidor |
| --- | --- |
| ¿Por dónde podría ir? | Lee el plano en un momento concreto y calcula una previsión para el mapa. |
| ¿Dónde puede colocarse ahora? | Vuelve a consultar las posiciones y confirma un único paso junto con el estado de la tarea. |

La diferencia importa cuando dos robots se acercan al mismo hueco. Los dos pueden verlo libre en una previsión. Solo uno puede ocuparlo en la base de datos.

[Ver el camino más corto](#bfs-cómo-encuentra-el-camino) · [Comparar rutas en paralelo](#asincronía-concurrencia-y-paralelismo) · [Qué pasa si se pierde la respuesta](#repetir-una-petición-tras-perder-la-respuesta)

<details>
<summary><strong>Referencia de SQLite · Tablas, relaciones y restricciones</strong></summary>

## Esquema de persistencia

```mermaid
erDiagram
    direction LR
    warehouses ||--o{ robots : agrupa
    warehouses ||--o{ warehouse_zones : contiene
    warehouses ||--o{ transport_tasks : recibe
    warehouses ||--o{ robot_positions : situa
    robots ||--o| robot_positions : ocupa
    robots o|--o{ transport_tasks : ejecuta
    robots ||--o| robot_credentials : autentica
    robots ||--o| robot_signals : comunica
    users ||--o{ user_warehouses : tiene
    warehouses ||--o{ user_warehouses : autoriza
    warehouses ||--o{ warehouse_events : registra
    robots o|--o{ warehouse_events : protagoniza
```

El esquema recoge las relaciones principales. `warehouse_events.task_id` guarda una referencia informativa sin clave foránea. `demo_configuration` indica si se han preparado los ejemplos.

| Tabla | Información relevante y regla |
| --- | --- |
| `warehouses` | Nombre único y dimensiones enteras de 1 a 50 por lado. |
| `warehouse_zones` | Tipo, nombre y rectángulo; nombre único dentro del almacén. |
| `robots` | ID, nombre, fecha, almacén, modo de asignación, tipo local/externo e intención de conexión. El nombre no es único. |
| `robot_positions` | Cero o una posición por robot y una sola ocupación por celda y almacén. |
| `transport_tasks` | Etiquetas, coordenadas opcionales, robot asignado, recogida, contador de pasos y finalización. Índice único parcial para una tarea sin terminar por robot. |
| `robot_signals` | Última señal y estado comunicado. No es una conexión TCP mantenida permanentemente. |
| `warehouse_events` | Secuencia de hechos; la consulta usa cursor y lotes de hasta 100. |
| `users` / `user_warehouses` | Credenciales humanas, rol, versión y almacenes autorizados. |
| `robot_credentials` | Hash de la credencial actual de cada robot. El token emitido no se almacena en claro. |

Fuentes: [DatabaseInitializer](../src/Switchyard.Api/Data/DatabaseInitializer.cs) y [OperationsSchema](../src/Switchyard.Api/Data/OperationsSchema.cs). Los repositorios habilitan claves foráneas. El inicializador las desactiva en su conexión de migración por compatibilidad con columnas antiguas y ejecuta `foreign_key_check` antes de confirmar. No equivale a desactivarlas durante la operación normal.

</details>

## Estado de una tarea

```mermaid
stateDiagram-v2
    [*] --> Pendiente : crear
    Pendiente --> Pendiente : editar
    Pendiente --> [*] : borrar
    Pendiente --> Asignada : asignar o reclamar
    Asignada --> Asignada : avanzar o esperar
    Asignada --> Completada : entregar tras recoger
    [*] --> Asignada : alta con robot manual
    Completada --> [*] : consultar en historial
```

La última flecha representa el final del recorrido, **no borrar la fila**. `pending`, `assigned` y `completed` se calculan en `ReadTask` a partir de `robot_id` y `completed`; no hay una columna `status`. `picked_up` indica la fase de una tarea asignada. `blocked` describe la respuesta de un paso o la señal del robot, no un cuarto estado persistido de la tarea.

La tarea descriptiva antigua, sin coordenadas, se completa mediante confirmación. La tarea con ruta se completa al confirmar el paso de entrega; la ruta de finalización no permite saltarse ese recorrido.

## Recursos compartidos y su protección

| Recurso | Quién compite | Protección real | Lo que no garantiza |
| --- | --- | --- | --- |
| Asignación y estado de tareas | Gestores y clientes robot | UPDATE condicionado, índice único parcial y transacción de `Claim` | Que exista camino futuro o reparto justo entre todas las tareas. |
| Posiciones y plano | Colocación, edición y pasos de robots | Restricciones de ocupación y validación/escritura juntas; transacción de movimiento | Reservas temporales o ausencia de interbloqueos. |
| Cuentas y autorizaciones | Administrador y peticiones autenticadas | Transacciones de guardado y consulta de permisos en cada petición | Cancelar instantáneamente una operación que ya fue autorizada. |
| Diccionario `_processes` | Inicio, parada, salida y colocación | `lock (_gate)` en `LocalRobotFleet` | Exclusión entre dos servidores API distintos. |
| Resultados de rutas de una consulta | Iteraciones de `Parallel.ForEach` | Entrada de solo lectura, matriz copiada por cálculo, índice de salida propio | Que el paralelismo sea más rápido para cualquier mapa. |
| Borrador y solicitudes de una página | Eventos JS y respuestas que llegan después | Indicadores de petición pendiente, conservación de nodos y orden de refrescos | Sustituir las comprobaciones del servidor. |

Una instancia singleton no hace automáticamente seguros sus métodos. Los repositorios comparten configuración inmutable, pero crean conexión, comando y lector por operación. `using` libera esos recursos, también al retornar antes de completar una operación.

## Por qué validar y escribir juntos

Imagina dos peticiones: ambas consultan que la tarea está libre y luego ambas intentan reservarla. Si separáramos esa comprobación del cambio sin protección, las dos podrían haber decidido con información antigua.

[TransportTaskRepository.Assign](../src/Switchyard.Api/Data/TransportTaskRepository.cs) expresa las condiciones en el propio UPDATE: pendiente o idénticamente asignada, mismo almacén y ningún otro trabajo activo del robot. `RETURNING` permite devolver el estado resultante; cero filas significa que las condiciones no se cumplen. El índice único parcial refuerza la regla en almacenamiento.

`Claim` y [TaskMovementRepository.Advance](../src/Switchyard.Api/Data/TaskMovementRepository.cs) comienzan una transacción de escritura no diferida antes de leer lo necesario para decidir. En SQLite las escrituras se serializan. Otro escritor espera o puede agotar el tiempo de espera; la base solo admite un escritor a la vez.

SQLite usa un registro separado de cambios (WAL). Así los lectores pueden consultar datos mientras un escritor trabaja. `ReadSnapshot` utiliza una transacción de lectura para que zonas, robots y tareas correspondan a una instantánea coherente. No lleva una conexión SQLite a los trabajadores paralelos. La BFS del **movimiento** sí ocurre dentro de la transacción de escritura para decidir y aplicar sobre el mismo estado; esa elección también alarga el tiempo que ocupa el escritor.

## Repetir una petición tras perder la respuesta

| Operación | Qué pasa al repetir |
| --- | --- |
| Alta con nombre y ID generado | Puede crear otro robot; no hay clave de idempotencia. |
| Crear tarea | Puede duplicar el pedido. Consultar antes de repetir. |
| Reclamar trabajo | Devuelve la tarea propia ya asignada, si existe. |
| Asignar el mismo robot a la misma tarea activa | Devuelve esa asignación. |
| Enviar el mismo número de paso | No vuelve a mover; devuelve el estado actual, que puede haber avanzado desde la primera respuesta. |
| Paso que se salta el siguiente | Respuesta de conflicto por fuera de orden. |
| Completar de nuevo una tarea ya completada por su robot | Se admite la repetición. |
| Suspender de nuevo | Mantiene la suspensión sin repetir el evento de cambio. |

Idempotencia significa conservar el efecto al repetir, no necesariamente obtener una respuesta byte por byte idéntica. Una respuesta perdida tampoco prueba que el servidor no haya escrito.

## BFS: cómo encuentra el camino

La búsqueda en anchura (BFS) mira primero las celdas a un paso, después las que están a dos, y así sucesivamente hasta encontrar el objetivo. Si todos los pasos cuestan lo mismo, el primer camino que llega es uno de los más cortos. Si el suelo tuviera costes distintos, habría que reconsiderar el algoritmo, por ejemplo con Dijkstra.

[GridPath.Search](../src/Switchyard.Api/Data/GridPath.cs) usa una **cola** que atiende primero las celdas que entraron antes (FIFO) para explorar por distancia y un `HashSet` para no visitar dos veces una celda. Examina norte, este, sur y oeste; no hay diagonales y todos los pasos cuestan lo mismo. Por eso el primer objetivo alcanzado tiene el menor número de pasos sobre ese mapa.

`FindNext` devuelve el siguiente paso; `FindNearest` busca el objetivo más próximo que satisface una condición; `FindPath` reconstruye el camino mediante un diccionario de predecesores. La complejidad de una búsqueda es O(V + E); en esta cuadrícula de cuatro vecinos equivale a O(filas × columnas), con memoria del mismo orden en el peor caso.

El reparto automático parte de la **recogida** y busca el robot disponible más cercano. Es posible porque los movimientos de esta cuadrícula son simétricos. Bloquea estanterías y robots no candidatos; los candidatos libres se usan como objetivos. No minimiza el coste de todas las entregas del almacén, no considera batería y no decide por distancia en línea recta. Los empates siguen el orden de exploración, no una promesa de equidad.

El movimiento vuelve a calcular su paso con las posiciones actuales de los otros robots como obstáculos, incluso si están desconectados. Su celda no se libera por dejar de responder.

## Asincronía, concurrencia y paralelismo

- **Asincronía:** el cliente espera HTTP con `await` y entre iteraciones con `Task.Delay`. Una espera no ocupa un hilo dedicado durante todo el intervalo.
- **Concurrencia:** varios clientes y personas tienen operaciones en curso que se intercalan. Sus escrituras pueden terminar serializadas en SQLite.
- **Paralelismo:** [WarehouseActivityRepository.Get](../src/Switchyard.Api/Data/WarehouseActivityRepository.cs) puede calcular distintas rutas a la vez con `Parallel.ForEach`.

```mermaid
flowchart TD
    DB[("SQLite")] --> S["Instantánea de lectura"]
    S --> Fin["Cerrar lectura antes de BFS"]
    Fin --> R1["Ruta 1 · obstáculos propios"]
    Fin --> R2["Ruta 2 · obstáculos propios"]
    Fin --> RN["Ruta N · obstáculos propios"]
    R1 --> A["Array: un índice por ruta"]
    R2 --> A
    RN --> A
    A --> JSON["Respuesta para dibujar"]
    classDef mint fill:#63E6BE,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef blue fill:#7CB8FF,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef amber fill:#FFBF69,color:#101820,stroke:#38505D,stroke-width:1.5px
    class A,JSON mint
    class R1,R2,RN blue
    class DB,S,Fin amber
```

No se utiliza paralelismo con cero o una ruta candidata, ni cuando se pide cálculo secuencial. `calculationMilliseconds` mide el bloque de cálculo, no el HTTP completo ni la lectura de la base. Comparar una llamada fría con otra caliente no demuestra una mejora general: repite escenarios equivalentes y comprueba primero que las rutas coinciden. El coste de crear trabajo paralelo puede superar el ahorro en mapas pequeños.

## Fallos y límites

Al desconectar un robot se conserva su tarea y posición. La aplicación puede reanudar **ese mismo trabajo con su cliente**, pero no lo reasigna automáticamente. Dos robots que se impiden el paso pueden seguir esperando: no hay algoritmo de resolución de interbloqueos.

Un cierre ordenado permite guardar señales de salida; una caída brusca depende de nuevas peticiones y del umbral de comunicación. Tampoco hay transacción distribuida entre cliente y servidor: la recuperación se apoya en estado persistente, operaciones repetibles cuando están diseñadas para ello y nuevas consultas.

Puedes comprobar estas reglas en [TaskAssignmentTests](../tests/Switchyard.Tests/TaskAssignmentTests.cs), [TaskMovementTests](../tests/Switchyard.Tests/TaskMovementTests.cs), [ShortestAssignmentTests](../tests/Switchyard.Tests/ShortestAssignmentTests.cs), [ParallelRouteTests](../tests/Switchyard.Tests/ParallelRouteTests.cs) y [RobotLifecycleTests](../tests/Switchyard.Tests/RobotLifecycleTests.cs). Hay que leer qué afirma cada prueba; su éxito no certifica todos los escenarios posibles.

## Cambios de dimensiones y borrados

Al guardar dimensiones, el UPDATE contrasta los bordes de todas las zonas, las posiciones y ambos puntos de todas las tareas, incluidas las completadas. Las escrituras de zonas, posiciones y tareas comprueban también los límites vigentes. Actividad lee las dimensiones junto con los datos del plano en la misma instantánea antes del cálculo de rutas.

El borrado del almacén reserva la escritura y comprueba robots, tareas y eventos antes de retirar zonas y permisos. Para un robot, `LocalRobotFleet.DeleteRobot` comprueba el proceso bajo el bloqueo de la flota. El repositorio comprueba después la señal reciente, las tareas y los eventos dentro de una transacción de escritura. Solo entonces retira credenciales, señal, posición y registro. Una referencia adicional, por ejemplo de una base de demostración antigua, hace que SQLite rechace el borrado y revierta las escrituras.

Las tablas `retired_warehouse_ids` y `retired_robot_ids` guardan únicamente los identificadores retirados. Así una petición atrasada o un enlace antiguo no puede actuar sobre otro recurso que haya recibido el mismo identificador. El índice parcial `warehouse_completed_tasks` permite enlazar las tareas con sus eventos de finalización. Estas tres estructuras se crean de forma aditiva en bases existentes.

## Alta con asignación directa

Con `manualRobotId`, el repositorio comienza una transacción de escritura antes del INSERT. Reutiliza `Assign` para comprobar el almacén, la disponibilidad y el modo manual. El mismo UPDATE activa el trigger de asignación. Si falla, la transacción revierte también el INSERT. Un cliente automático que consulte a la vez encontrará el estado anterior o la tarea ya asignada.

---

<p align="center">
  <a href="arquitectura.md"><img src="assets/nav/architecture.svg" alt="Arquitectura" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="recorrido-del-codigo.md"><img src="assets/nav/code.svg" alt="Código" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
