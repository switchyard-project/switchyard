# 19 · Asignación manual y automática desde la web

Issue: [#50](https://github.com/switchyard-project/switchyard/issues/50). Esta entrega conserva la [asignación por el camino más corto](17-asignacion-por-camino.md).

> La [entrega 22](22-fichas-y-conexion-de-robots.md) sustituye el formulario global por controles en cada ficha e incorpora conexión local y colocación por minimapa. El comportamiento de asignación descrito aquí se conserva.

## Qué significa cada modo

En **automático**, el servidor reparte trabajo entre los robots automáticos disponibles. En **manual**, un administrador o gestor elige la tarea y el robot desde Tareas. En ambos casos, el cliente .NET ejecuta el recorrido, espera si no puede avanzar y confirma la entrega. Manual no significa conducir cada paso con botones ni confirmar en la terminal.

En Robots, el apartado **Cómo recibe trabajo cada robot** permite elegir un robot y guardar su modo. La ficha muestra el modo actual y si ha comunicado durante los últimos 15 segundos. El cambio se conserva al reiniciar. No cancela ni reasigna la tarea en curso: afecta al siguiente reparto.

Si no hay robots automáticos en comunicación, Tareas explica cómo asignar una entrega manualmente. Un empleado puede crear la tarea, pero el gestor debe asignarla. La lista distingue modo y comunicación; se puede reservar una tarea a un robot desconectado, que la ejecutará al reconectar. No se promete movimiento mientras el cliente esté apagado.

## API y persistencia

```http
PUT /api/robots/ID/control-mode
Content-Type: application/json
X-CSRF-TOKEN: TOKEN_DE_LA_SESION

{"controlMode":"manual"}
```

La respuesta `200` devuelve el robot con `controlMode` e `isConnected`. Solo se aceptan `manual` y `automatic` (`400` para otro valor). Requiere administrador o gestor de ese almacén; empleados, gestores de otros almacenes y credenciales de máquina reciben `403`. Un ID inexistente devuelve `404` para el administrador; el filtro puede responder `403` antes para una cuenta sin acceso al recurso.

`OperationsSchema.Initialize` añade `robots.control_mode` con restricción de valores. El valor inicial es automático, tanto para robots existentes como nuevos, para conservar el comportamiento previo. El modo puede guardarse antes de conectar el cliente. `isConnected` se calcula con `robot_signals`; no se confunde el registro del robot con un proceso en ejecución.

## Recorrido del código

1. `robot-mode-form.js` conserva la selección durante las consultas periódicas, valida el permiso visible y llama a `setRobotControlMode` en `robot-api.js`.
2. `AccessFilter` comprueba el rol y el almacén del robot. `RobotsController.SetControlMode` valida el contrato y llama a `RobotRepository.SetControlMode`.
3. `AutomaticWorker.RunAsync` sigue consultando `ClaimTaskAsync` cada dos segundos. El nombre histórico `--auto` indica ejecución continua del cliente; el modo de asignación se decide ahora desde la web y se aplica en el servidor.
4. `TransportTaskRepository.Claim` primero devuelve la tarea activa. Si no tiene tarea y la petición viene de una máquina manual, devuelve vacío. En automático mantiene la búsqueda de Carlos, excluyendo del conjunto de candidatos a los robots manuales.
5. `task-assignment.js` permite al gestor elegir tarea y robot libre mediante el endpoint de asignación existente. El cliente manual recibe esa tarea en su siguiente consulta y la ejecuta igual que cualquier otra.

La comprobación del modo, selección del candidato y asignación están dentro de la misma transacción de escritura SQLite. Un cambio de modo concurrente se ordena antes o después de esa transacción. Si la asignación ya se ha guardado, se conserva; no se interpreta el cambio como una parada de emergencia.

El endpoint de reclamación con identidad humana mantiene su uso de gestión: pide trabajo para un robot concreto. La distinción manual/automático limita el reparto autónomo de las credenciales de máquina; una persona autorizada puede asignar tareas a cualquiera de los dos modos.

## Cómo demostrarlo

1. Arranca la API de desarrollo y entra como gestor o administrador.
2. En Robots, cambia los tres robots de la demo a manual, uno por uno.
3. Crea una tarea con celdas próximas. Debe permanecer pendiente.
4. En Asignar una tarea, elige esa entrega y un robot libre. En Actividad verás el recorrido; al acabar aparece en Historial.
5. Cambia un robot a automático y crea otra tarea. El servidor podrá asignársela sin elegirlo en el formulario.
6. Entra como empleado: puede consultar modos y crear tareas, pero no cambiarlos ni asignar trabajo.

Los clientes de la demo arrancan con la API local. Un robot propio necesita conectar su cliente .NET una vez siguiendo [acceso y roles](../acceso-y-roles.md); cambiar el modo no lanza un proceso en otro ordenador. El antiguo cliente `--work`, que confirma por terminal, se mantiene para ejercicios, pero no es el modo manual de esta interfaz.

## Pruebas y preguntas

- Las pruebas API verifican permisos por rol/almacén, validación, persistencia tras inicializar la base, comunicación, exclusión del robot manual más próximo, tareas sin coordenadas y continuidad de tareas al cambiar de modo.
- Chromium cambia el modo desde el formulario, conserva una selección sin guardar durante una actualización y recarga para comprobar persistencia. Un proceso .NET real deja la tarea pendiente en manual, recibe la asignación desde la web y completa el recorrido.

**¿Por qué no decide el cliente su modo?** La API conserva una única decisión compartida. Incluso un cliente antiguo que siga solicitando trabajo no puede introducir un robot manual en el reparto automático.

**¿Qué pasa con un manual aparcado en un pasillo?** No es candidato a nuevas asignaciones automáticas y su celda se trata como ocupada para buscar otro robot. Su tarea explícita utiliza la misma coordinación de movimientos que las demás.

**¿Cambiar a manual detiene el robot?** No. Solo cambia quién elige la siguiente tarea. El recorrido activo y el regreso a carga siguen funcionando; una pausa de movimiento sería otra funcionalidad.
