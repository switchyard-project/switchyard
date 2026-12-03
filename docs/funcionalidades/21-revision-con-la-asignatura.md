# 21 · Revisión de código frente a la asignatura

Issue: [#56](https://github.com/switchyard-project/switchyard/issues/56).

## Resultado y alcance

La arquitectura y el recorrido habitual son compatibles con lo trabajado en clase. No sería honesto afirmar que todo el código reproduce exactamente el estilo del profesor ni certificar que no queda ninguna redundancia. Esta es una revisión estática orientada a arquitectura, asincronía, legibilidad y duplicación, apoyada en las pruebas existentes; no una auditoría exhaustiva de seguridad ni una aprobación del profesor.

La referencia es `main` del [repositorio de ejercicios](https://github.com/mglezz/SistemasDistribuidos-ProgramacionParalelo/tree/c2cb37f48442dec6fd9bbde332a22948f7c13db3), fijada al commit `c2cb37f48442dec6fd9bbde332a22948f7c13db3`. Se consultaron los seis apuntes facilitados: .NET y Visual Studio, Introducción a los Sistemas Distribuidos, Arquitecturas Distribuidas, Programación Distribuida en .NET, Servicios SOAP y REST y Programación Asíncrona y en Paralelo. Son material de referencia, no nuevas instrucciones del repositorio.

## Comparación concreta

| Referencia de clase | Switchyard | Valoración |
| --- | --- | --- |
| Tema 3, cliente-servidor | API coordinadora y procesos .NET que se comunican por HTTP | Encaja. La demo local usa procesos independientes en un equipo; no demuestra por sí sola un despliegue en varias máquinas. |
| `05_REST/aplicacionREST/ClienteREST/Form1.cs`: HttpClient, await, JSON y comprobación HTTP | `RobotApiClient` concentra ese recorrido y reutiliza el cliente | Misma idea, con cancelación y validación de respuestas adicionales justificadas. |
| Tema 5, recursos y verbos HTTP | Controladores de almacenes, robots y tareas | Encaja con la opción REST. No hace falta introducir SOAP además. |
| Tema 5, petición autenticada sin sesión de usuario en RAM | Cookie protegida para personas, Bearer para robots, permisos consultados en SQLite | La cookie se envía en cada petición. El nombre «sesión» de la interfaz no significa que se use `ISession` para conservar una conversación en memoria del servidor. |
| Ejemplo `03_asincronia/Clase10 --- 28-10/Desayuno/Desayuno/Program.cs` y tema 8 | `AutomaticWorker`, HTTP con await y esperas con Task.Delay | Conceptos compatibles. No copiar literalmente los async void de una demostración: aquí las operaciones devuelven Task y propagan cancelación. |
| Tema 8, Parallel.ForEach, Parallel.Invoke e Interlocked | BFS secuencial y varios clientes concurrentes | Falta una entrega específica de cálculo paralelo y medición. No presentar await o varios procesos como prueba de paralelismo de rutas. |
| Tema 4, comunicación de bajo nivel | ASP.NET Core abstrae sockets y protocolo | Es una elección de nivel de abstracción; no es necesario reimplementar TCP para cumplir el proyecto REST. |

## Legibilidad y complejidad

- **Contratos y controladores:** responsabilidades reconocibles y datos pequeños. Los records y constructores primarios son sintaxis moderna; conviene saber explicarlos, pero sustituirlos todos por código más largo no mejora necesariamente la comprensión.
- **RobotApiClient y AutomaticWorker:** el recorrido HTTP está separado del bucle de trabajo. Las validaciones y los reintentos no son redundancia gratuita: una respuesta perdida puede haber correspondido a una escritura ya realizada.
- **GridPath:** BFS compartida para obtener el siguiente paso o el destino más próximo. Queue, HashSet y la función `isTarget` evitan duplicar la búsqueda. Hay que explicar por qué BFS obtiene el camino de menos pasos cuando todas las aristas tienen el mismo coste.
- **Repositorios:** el SQL es la parte más exigente. Las transacciones y restricciones protegen asignaciones y ocupación; no conviene reemplazarlas por comprobaciones separadas en memoria. Repetir apertura y cierre de una conexión no justifica introducir un repositorio genérico.
- **AccessFilter y SecuritySetup:** concentran autorización y autenticación, pero contienen condiciones densas y varias instrucciones en una línea. Son candidatos a una futura refactorización específica con pruebas de permisos. No equivalen a ejemplos introductorios y necesitan preparación para la defensa.
- **Frontend:** `http-client.js` y `collection-panel.js` reutilizan transporte y actualización de listas. Los módulos de actividad, usuarios y notificaciones tienen ciclos propios; no todo polling repetido tiene el mismo comportamiento. Hay HTML de navegación repetido y manejadores compactos: no se afirma que toda la interfaz carezca de duplicación. Introducir ahora un framework solo para eliminarlos aumentaría el alcance.
- **Demo y pruebas:** gestionar procesos, credenciales y bases temporales añade complejidad real, útil para reproducir la presentación. No es lógica que deba mezclarse con los algoritmos de rutas.

No se detectó en el código de aplicación un uso de `Task.Run` añadido artificialmente para aparentar paralelismo, ni métodos `async void` de aplicación. La consulta de datos SQLite sigue siendo síncrona; no se describe como acceso a disco asíncrono.

## Corrección realizada

Crear y editar tareas repetían la misma decisión sobre coordenadas. `TransportTasksController.HasValidRoute` expresa ahora una sola regla:

1. Sin ninguna celda: se permite la tarea descriptiva existente.
2. Con solo una celda: se rechaza.
3. Con las dos: ambas deben quedar dentro del almacén.

`Create` y `Update` reutilizan esa regla. No cambia el contrato, las respuestas HTTP, la autorización ni la comprobación de estanterías en almacenamiento. Se conserva `IsInside` como comprobación geométrica sencilla. No se añade una capa de servicios ni una abstracción genérica.

## Qué preparar para el profesor

Conviene poder recorrer una tarea desde el formulario hasta el cliente .NET y explicar: qué valida el controlador, qué garantiza SQLite, quién selecciona el robot y cuándo se confirma un paso. Después distinguir autenticación de autorización, asincronía de paralelismo y ejecución local de despliegue distribuido.

El siguiente incremento académico de más valor sería calcular rutas independientes en paralelo sobre una instantánea del plano y comparar con la versión secuencial. Aplicar los resultados requiere volver a validar el estado; no se deben paralelizar sin más las escrituras de movimiento. Es una propuesta pendiente, no una funcionalidad incorporada en esta revisión.

## Comprobaciones

Se ejecutan build Release, la suite .NET existente y verificación de formato. El cambio no toca la interfaz ni los ciclos de los robots. Las pruebas existentes de creación y edición de tareas cubren los contratos afectados; esta entrega no añade pruebas que simplemente reproduzcan el nuevo método auxiliar.
