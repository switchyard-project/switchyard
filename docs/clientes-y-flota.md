<p align="center">
  <img src="assets/headers/operations.svg" alt="Switchyard · El almacén" width="100%">
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="36"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="36"></a>
  <a href="ejecucion.md"><img src="assets/nav/start.svg" alt="Primera entrega" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

# Cómo trabaja un robot

En **Robots**, cada ficha reúne tres datos que conviene distinguir. El registro identifica al robot, la posición indica qué celda ocupa y el estado de comunicación indica si el servidor ha recibido señales recientes.

![Ficha de Cometa en la fila 12, columna 12, conectado y disponible para recibir trabajo.](assets/robot-card.png)

Para añadir un robot, regístralo con su nombre, colócalo en un punto de carga libre y pulsa **Conectar robot**. Si los tres cargadores del ejemplo están ocupados, puedes dibujar otro en **Diseño**. La primera conexión local requiere carga. Después podrás reanudar el recorrido donde se detuvo.

## Asignación, proceso y acceso

| Decisión | Opciones | Consecuencia |
| --- | --- | --- |
| Cómo recibe tareas: `controlMode` | `manual` / `automatic` | Una persona elige su tarea o participa en el reparto automático. En ambos casos el cliente recorre el plano. |
| Quién gestiona su proceso: `clientKind` | `local` / `external` | La API puede gestionar su hijo local, o el proceso se inicia en otro equipo/terminal. |
| Si se autoriza el acceso: `connectionEnabled` | Habilitado / suspendido | Una parada deliberada persiste y no se anula con el arranque conjunto. |

En modo manual eliges quién se ocupa de la tarea. El cliente sigue pidiendo cada paso al servidor, incluso cuando ambos programas se ejecutan en el mismo ordenador.

## Qué hace el ejecutable

Mientras está en marcha, cada cliente pide su tarea, intenta dar un paso y espera dos segundos antes de volver a consultar. El tiempo de red se suma a esa espera. Si pierde la conexión, conserva el trabajo que el servidor ya confirmó.

<details>
<summary><strong>Detalle técnico · El cliente HTTP y sus reintentos</strong></summary>

[Program.cs del robot](../src/Switchyard.Robot/Program.cs) valida el modo, ID, URL y credencial del entorno; crea un `HttpClient` reutilizable con diez segundos de espera y sin redirecciones automáticas. Rechaza HTTP fuera del bucle local. Los argumentos concretos están únicamente en [comandos](comandos.md#clientes-robot).

[RobotApiClient.cs](../src/Switchyard.Robot/RobotApiClient.cs) concentra la serialización JSON, rutas, HTTP y validación de respuestas. `EnsureSuccessStatusCode` comprueba el estado HTTP; después se comprueba que el contenido corresponde al robot, tarea o paso esperado. Las respuestas HTTP se liberan con `using`.

[AutomaticWorker.RunAsync](../src/Switchyard.Robot/AutomaticWorker.cs) mantiene el trabajo continuo:

```mermaid
flowchart TD
    Inicio["Pedir trabajo propio"] --> T{"¿Hay tarea?"}
    T -->|"con coordenadas"| Paso["Solicitar el siguiente paso"]
    T -->|"solo texto"| Texto["Simular transporte y confirmar"]
    T -->|"no"| Carga["Intentar regreso a carga"]
    Paso --> Espera["Esperar 2 segundos con cancelación"]
    Texto --> Espera
    Carga --> Espera
    Espera --> Inicio
    classDef mint fill:#63E6BE,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef blue fill:#7CB8FF,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef amber fill:#FFBF69,color:#101820,stroke:#38505D,stroke-width:1.5px
    class Paso,Texto,Carga mint
    class Inicio blue
    class T,Espera amber
```

Si se asignó manualmente, `Claim` devuelve primero esa tarea aunque el modo sea manual. Si no tiene trabajo y es automático, puede participar en el reparto. La solicitud puede asignar una tarea a **otro** robot mejor situado y responder sin tarea al solicitante.

Los fallos de red, tiempos de espera y respuestas 5xx se reintentan; no todos los errores lo hacen. Una credencial revocada provoca 401 y termina el programa con un mensaje. Un conflicto de protocolo no se oculta como si fuera una espera normal. La cancelación del usuario se propaga mediante `CancellationToken` y el manejador se retira en `finally`.

Existe además un modo antiguo de confirmación por Intro para tareas de texto. No mueve por coordenadas ni sustituye la asignación manual del panel. `RobotApiClient.RegisterAsync` se conserva y se prueba como contrato histórico, pero el programa actual exige el alta desde una cuenta humana: una credencial robot no puede registrarse a sí misma.

</details>

## Regreso a carga

Después de entregar y quedar sin tarea, el cliente consulta su posición y pide un paso de retorno. [AdvanceTowardsCharging](../src/Switchyard.Api/Data/TaskMovementRepository.cs) comprueba dentro de su transacción que la posición esperada sigue vigente, que existe una entrega previa y que no apareció una nueva tarea asignada.

Busca un cargador alcanzable, excluye celdas usadas como recogida o entrega de tareas sin terminar y trata otros robots como obstáculos. Si ya está en carga, no hay cargador o no encuentra camino, no mueve. Una nueva tarea tiene prioridad. No se persiste un porcentaje de batería.

## Procesos locales

<details>
<summary><strong>Dentro del servidor · Inicio, parada y sincronización de procesos</strong></summary>

[LocalRobotFleet](../src/Switchyard.Api/LocalRobotFleet.cs) es un servicio de la API. Su diccionario conserva solamente procesos creados por esa instancia.

| Método | Responsabilidad |
| --- | --- |
| `GetClientAddress` | Derivar un destino utilizable de las escuchas de Kestrel; preferir HTTP local o usar HTTPS. No toma el destino del Host del navegador. |
| `StartRobot` | Validar estado y entorno, preparar credencial e iniciar el ejecutable fijo como proceso independiente. |
| `TryPlaceRobot` | Serializar colocación con el arranque; rechazar proceso vivo o comunicación reciente. |
| `StopRobot` / `StopProcess` | Suspender acceso y detener el hijo propio; esperar hasta tres segundos para confirmar salida y liberar su handle. |
| `RestartRobot` | Comprobar disponibilidad, confirmar parada e iniciar otro proceso con el mismo trabajo. |
| `CreateExternalCredential` | Emitir credencial externa; rechazarlo mientras exista un proceso local activo. |
| `RecordExit` | Marcar la salida conocida solo si el proceso sigue siendo el registrado para ese robot. |
| `Describe` | Combinar intención, comunicación y proceso observable para la ficha. |
| `StartWarehouse` / `ExecuteAsync` | Iniciar locales habilitados y gestionar arranque/cierre del servicio. |

La primera preparación local exige estar colocado en carga. Después se puede reanudar donde se detuvo, incluso fuera del cargador. El token se pasa mediante el entorno del hijo; no se ejecutan comandos de usuario ni un shell. Los procesos locales siguen haciendo peticiones REST.

El lanzador está disponible en **Development**. En **Production**, cada cliente se inicia y supervisa desde su propio equipo.

### Por qué se encola la notificación de salida

Al desconectar o reiniciar, `StopProcess` mantiene el bloqueo de la flota (`_gate`) mientras espera a que termine el proceso. En Windows, `Process` puede notificar `Exited` mientras mantiene un bloqueo interno. Si el manejador intenta adquirir `_gate` directamente, cada hilo puede quedar esperando el bloqueo del otro. El límite de tres segundos de `WaitForExit` no limita la espera para adquirir un bloqueo.

El efecto también se ve al registrar otro robot. Después del INSERT, `Register` llama a `Describe` para preparar la respuesta. Si la flota está bloqueada, el alta puede quedar guardada aunque el navegador agote sus diez segundos. Conviene comprobar la lista antes de repetirla.

El manejador de `Exited` encola `RecordExit` en el grupo de hilos y retorna. Cuando se ejecuta ese trabajo, comprueba bajo `_gate` que sigue siendo el mismo proceso. Así, una salida tardía no marca como desconectado al sustituto. [LocalRobotProcessTests](../tests/Switchyard.Tests/LocalRobotProcessTests.cs) comprueba el reinicio, la desconexión y el alta posterior con un cliente real y una base temporal.

</details>

## Estados que muestra la ficha

| Estado | Qué sabemos |
| --- | --- |
| `offline` | No hay comunicación reciente ni otra observación local más concreta. |
| `starting` | Proceso propio vivo, todavía sin señal y dentro del margen inicial. |
| `online` | Acceso habilitado y comunicación reciente. |
| `unresponsive` | Proceso propio vivo, pero ha pasado el margen sin señal válida. |
| `stopped` / `failed` | Proceso propio terminado con código cero / distinto de cero. |
| `suspended` | Un gestor ha retirado el acceso. No demuestra por sí solo que un proceso externo haya terminado. |

```mermaid
stateDiagram-v2
    [*] --> SinComunicacion
    SinComunicacion --> Iniciando : conectar local
    Iniciando --> EnComunicacion : recibir señal
    Iniciando --> SinRespuesta : agotar margen con proceso vivo
    EnComunicacion --> SinRespuesta : perder señales del hijo vivo
    SinRespuesta --> EnComunicacion : recibir señal
    Iniciando --> Terminado : observar salida
    EnComunicacion --> Terminado : observar salida
    SinRespuesta --> Terminado : observar salida
    Terminado --> Iniciando : reintentar conexión
    EnComunicacion --> Suspendido : desconectar
    SinRespuesta --> Suspendido : desconectar
    Suspendido --> Iniciando : reanudar local
```

`Describe` calcula el estado que muestra la ficha de un **cliente local** a partir del proceso, el acceso y la última señal. Los externos no tienen estados de proceso observables desde esta API: su ausencia se deduce de señales.

[RobotMonitor](../src/Switchyard.Api/Data/RobotMonitor.cs) revisa cada cinco segundos y [EventRepository](../src/Switchyard.Api/Data/EventRepository.cs) utiliza una ventana de quince. El aviso puede tardar algo más de quince segundos porque también depende de la revisión del monitor y de la actualización del navegador. Suspender impide que una señal tardía reactive la conexión.

## Arranque, migración y demostración

`LocalRobots:AutoStart` hace un intento por cada **local habilitado** cuando la API ya escucha. No adopta externos ni anula desconexiones voluntarias. Un cierre normal detiene los hijos sin suspender su intención; así pueden volver a iniciarse si la opción sigue activa. Un cierre brusco no da esas garantías.

Los robots anteriores a esta distinción migran como externos, conservando IDs, tareas y credenciales. Para gestionarlos localmente, prepáralos individualmente desde su ficha. Los ejemplos nuevos describen sus robots como locales, pero no hay una lista especial de procesos de demo. `DemoInitializer` solo prepara datos y respeta su marcador; no restablece cambios.

En **Conexión externa**, un gestor puede generar o revocar una credencial. La revocación impide las siguientes peticiones autenticadas y conserva el robot, su posición y sus tareas. El proceso sigue bajo el control del otro equipo. Para recuperar acceso se emite una nueva credencial y se configura el cliente con ella. Renombrar el robot conserva su credencial y su conexión. El [recorrido de depuración](recorrido-del-codigo.md#conectar-o-desconectar-desde-una-ficha) describe los puntos de observación.

---

<p align="center">
  <a href="interfaz.md"><img src="assets/nav/panel.svg" alt="Panel web" height="36"></a>
  <a href="dominio-y-casos-de-uso.md"><img src="assets/nav/warehouse.svg" alt="Almacén" height="36"></a>
  <a href="acceso-y-roles.md"><img src="assets/nav/access.svg" alt="Permisos" height="36"></a>
  <a href="red-local.md"><img src="assets/nav/network.svg" alt="Red local" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
