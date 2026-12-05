# 15 · Nombres de robots, avisos y demostración preparada

Issue: [#41](https://github.com/switchyard-project/switchyard/issues/41).

## Una demo que ejecuta el cliente real

En Desarrollo, `Demo:Enabled=true` prepara un almacén de 12 × 12 m con dos estanterías, recepción, expedición y tres cargadores. Atlas, Boreal y Cometa empiezan colocados en los cargadores. No se crean tareas automáticamente: las elige la persona desde el panel.

La [entrega 24](24-demostracion-complementaria.md) separa la preparación de datos y el arranque de procesos. `DemoInitializer.Initialize` conserva un marcador en `demo_configuration` para no repetir la carga. No restablece un plano que el usuario haya editado y ya no mantiene un registro de robots especiales.

`LocalRobotFleet` conecta clientes de cualquier almacén desde Robots, o al arrancar si se configura `LocalRobots:AutoStart=true`. Cada uno ejecuta `dotnet Switchyard.Robot.dll --auto ID URL` con una credencial propia transmitida por el entorno. El perfil opcional Switchyard.Demo activa tanto los datos como el arranque local, pero ninguna de las dos funciones necesita la otra.

La [entrega 25](25-red-y-ciclo-de-vida.md) limita el arranque conjunto a clientes locales habilitados y añade desconexión, reinicio y revocación externa. El servicio conserva únicamente los procesos que él ha creado y los detiene al cerrar la API. Actividad informa de los robots con comunicación reciente, incluidos los externos. La conexión local requiere Development y una dirección interna HTTP de bucle local o HTTPS válida; no sustituye un supervisor de producción.

## Identidad y compatibilidad

`POST /api/robots` acepta `{ "name": "Águila norte", "warehouseId": 1 }`. El servidor genera un GUID de 32 caracteres como ID y devuelve `name` junto con los campos existentes. Los nombres admiten hasta 60 caracteres, espacios y tildes; pueden repetirse, los IDs no. No se pide que el usuario gestione secuencias.

La migración añade `robots.name` y toma el ID como nombre inicial de los registros anteriores. Se conserva la variante antigua del contrato con `id` para clientes existentes, pero también requiere permisos de gestión. El cliente de consola antiguo de registro no puede darse de alta con una credencial de máquina; el flujo habitual es registrar desde la web y después conectar el proceso con su ID.

## Trabajo automático y avisos

`AutomaticWorker.RunAsync` consulta `ClaimTaskAsync` cada dos segundos. `TransportTaskRepository.Claim` retoma su tarea vigente o intenta asignar la pendiente más antigua a la que pueda llegar un robot disponible. En las tareas con coordenadas, el servidor elige al robot con el [camino más corto hasta la recogida](17-asignacion-por-camino.md). La selección y la escritura comparten una transacción. La asignación manual sigue disponible para las tareas pendientes.

`TaskMovementRepository.Advance` sigue siendo quien calcula y confirma el paso. La tarea se completa después de recoger y llegar a la entrega. Cuando no hay trabajo, se conserva el regreso al cargador de la entrega anterior.

| Pieza | Qué hace |
| --- | --- |
| `OperationsSchema.Initialize` | Migra tablas y crea disparadores para asignación y finalización. Los eventos se guardan en la misma transacción que el cambio de tarea. |
| `EventRepository.Signal` | Guarda cambios de señal: comunicación, bloqueo o falta de posición. No repite el aviso mientras el estado siga igual. |
| `EventRepository.Touch` | Renueva la última comunicación cuando el robot consulta trabajo. |
| `RobotMonitor` | Cada cinco segundos marca sin comunicación a quien no responde desde hace más de quince. |
| `EventsController.Get` | `GET /api/warehouses/{id}/events?after=ID`, hasta 100 eventos en orden ascendente. La primera consulta trae los 100 más recientes. |
| `notifications.js` | Consulta cada dos segundos, muestra avisos con almacén, robot y tarea, y permite cerrarlos. La carga inicial no reproduce una ráfaga de avisos antiguos. |

Los eventos permanecen en SQLite; Actividad muestra los últimos recibidos. Los pop-ups se limitan a tres visibles y se retiran tras quince segundos. El cursor en `sessionStorage` evita repetirlos al navegar; no se guarda ninguna credencial allí.

## Preguntas para la exposición

- **¿Los robots son animaciones del navegador?** No: cada uno tiene un proceso .NET y una credencial. El navegador consulta sus posiciones confirmadas.
- **¿Qué pasa si se cierra uno?** Deja de renovar su comunicación. Aparece un aviso pasado el umbral. Su tarea y posición permanecen; no se reasignan automáticamente ni se da su celda por libre.
- **¿Un robot sin comunicación ha fallado seguro?** No. Puede ser un problema de red o una pausa. Es una sospecha basada en tiempo, no una prueba de avería.
- **¿Se puede repetir una finalización?** El cambio `completed: 0 → 1` genera un solo evento; repetir la petición no duplica el aviso de entrega.
- **¿Todos los avisos son atómicos con el movimiento?** Los de asignación y finalización sí. Las señales de problema se guardan después de la operación: una caída entre ambas escrituras puede retrasar ese aviso hasta la siguiente consulta.
- **¿Qué falta de los retos iniciales?** Reservas temporales, resolución de interbloqueos, reasignación tras fallo. El cálculo paralelo de rutas previstas está disponible desde la entrega 23. Varios clientes concurrentes no equivalen a haber implementado esos algoritmos.

La demo de navegador arranca una API temporal con tres procesos hijos, crea una tarea desde el selector y comprueba finalización, aviso e historial. Las pruebas API conservan la cobertura de movimiento, ocupación e idempotencia anterior.
