# 15 · Nombres de robots, avisos y demostración preparada

Issue: [#41](https://github.com/switchyard-project/switchyard/issues/41).

## Una demo que ejecuta el cliente real

En Desarrollo, `Demo:Enabled=true` prepara un almacén de 12 × 12 m con dos estanterías, recepción, expedición y tres cargadores. Atlas, Boreal y Cometa empiezan colocados en los cargadores. No se crean tareas automáticamente: las elige la persona desde el panel.

`DemoInitializer.Initialize` reutiliza el almacén 1 únicamente si sigue vacío y conserva sus dimensiones originales. Si ya hay datos, crea un almacén separado. Un marcador en `demo_configuration` evita repetir la preparación al reiniciar; `demo_robots` identifica los tres clientes que puede iniciar. No se restablece un plano que el usuario haya editado.

`DemoFleet` espera a que el servidor esté escuchando y lanza tres procesos `dotnet Switchyard.Robot.dll --auto ID URL`. El proyecto API compila y copia el cliente a su salida `robots/`; no hace falta iniciar tres terminales. Las credenciales se pasan por el entorno, no por la línea de comandos. Solo se permite este arranque con una dirección HTTP de bucle local, propio de la demo. Publicar para uso remoto requiere preparar los clientes por separado.

El servicio conserva únicamente los procesos que él ha creado y los detiene al cerrar la API. La vista Actividad informa de cuántos siguen ejecutándose y permite reiniciar los detenidos. Esto no sustituye un supervisor de producción ni ofrece una garantía de disponibilidad.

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
- **¿Qué falta de los retos iniciales?** Reservas temporales, resolución de interbloqueos, reasignación tras fallo y cálculo paralelo explícito de rutas. Varios clientes concurrentes no equivalen a haber implementado esos algoritmos.

La demo de navegador arranca una API temporal con tres procesos hijos, crea una tarea desde el selector y comprueba finalización, aviso e historial. Las pruebas API conservan la cobertura de movimiento, ocupación e idempotencia anterior.
