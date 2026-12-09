# Preparar la defensa sin aprenderse un guion de memoria

El objetivo es poder demostrar lo que afirmamos. Para cada funcionalidad, los dos deberíamos saber responder: **quién la solicita, dónde entra, qué valida, qué comparte, qué guarda y qué pasa si falla**.

No hay una lista que permita anticipar todas las preguntas. Esta guía ofrece caminos para razonar sobre una pregunta nueva, no respuestas para recitar sin mirar el código.

## Explicar un bloque que no habías preparado

1. Identifica el proceso: ¿navegador, API, robot o prueba? Un archivo del repositorio no implica que se ejecute en el servidor.
2. Localiza quién llama al método y qué recibe. Distingue parámetros HTTP, configuración y dependencias inyectadas.
3. Explica la salida: valor, respuesta HTTP, excepción o modificación de estado.
4. Señala cada efecto externo: red, base, proceso o DOM. ¿Es una lectura o una escritura?
5. Busca la regla que protege y el caso de error. ¿Qué ocurriría si quitases esa condición?
6. Recorre un ejemplo pequeño con valores, sin enseñar secretos. Usa una prueba o un breakpoint para contrastarlo.
7. Si algo no lo sabes, di qué necesitas comprobar y abre su implementación. No inventes una garantía porque exista un `lock` o una prueba verde.

## Preguntas que conviene resolver juntos

| Pregunta | Respuesta razonada y dónde demostrarla |
| --- | --- |
| ¿Dónde se ejecuta la API? | En el proceso Switchyard.Api del equipo que la inicia. Kestrel escucha allí; no se ejecuta en cada navegador. [Arquitectura](arquitectura.md). |
| ¿Qué bloque corresponde a la API? | Program registra servicios y pipeline, MapControllers publica rutas y los atributos de los controladores enlazan HTTP con acciones. La API no es un único método. |
| ¿Qué proyecto ponemos de inicio? | API para servir panel y coordinación. Robot es otro ejecutable; Contracts es biblioteca. [Puesta en marcha](ejecucion.md). |
| ¿Dónde ponemos breakpoints al registrar? | En submit del navegador, registerRobot, requestJson, filtro, Register y TryAdd; después observar 201 y refresco. [Recorrido completo](recorrido-del-codigo.md#registrar-un-robot). |
| ¿Por qué no llega al breakpoint? | Puede haber validación automática, CSRF, transporte o permisos antes de la acción; también puedes estar adjunto al proceso equivocado. Mirar primero la petición y respuesta. |
| ¿El registro inicia al robot? | No. Guarda identidad; colocación y conexión son operaciones separadas. |
| ¿Quién calcula el camino? | La API, mediante GridPath. El cliente pide pasos y la web dibuja resultados. |
| ¿Qué aporta el cliente .NET? | Es un proceso independiente que mantiene trabajo continuo, envía HTTP, trata fallos y vuelve a pedir pasos. No es JavaScript disfrazado de cliente .NET. |
| ¿Sigue siendo distribuido en un solo PC? | Hay procesos independientes comunicados por red local de bucle; para demostrar varias máquinas hay que ejecutar un cliente externo o navegador en otro equipo. Una demo local no demuestra eso por sí sola. |
| ¿Qué son los recursos compartidos? | Datos de tareas, posiciones y permisos; diccionario de hijos dentro de la API; datos usados por cálculos paralelos. Cada uno tiene protección distinta. [Tabla](datos-y-concurrencia.md#recursos-compartidos-y-su-protección). |
| ¿Por qué no basta un lock? | Solo sincroniza hilos de esa instancia. SQLite protege las escrituras persistentes; otro servidor no comparte el objeto `_gate`. |
| ¿Por qué no leer “libre” y después escribir? | Otra petición puede cambiarlo entre ambas acciones. El UPDATE condicionado y las transacciones evitan decidir con esa separación. |
| ¿Tenemos transacciones distribuidas? | No. Una transacción SQLite no abarca la red ni la memoria de otro proceso. |
| ¿Hay paralelismo o solo async? | Hay ambos: await en HTTP y Parallel.ForEach para rutas previstas independientes. Las escrituras siguen serializadas. |
| ¿Qué comparte el cálculo paralelo? | Entrada de solo lectura y array de resultados; cada iteración copia obstáculos y escribe en su índice. No comparte una conexión SQLite. |
| ¿Siempre gana el paralelo? | No. Depende de número/tamaño de rutas y sobrecoste. Medimos solo cálculo y comparamos escenarios equivalentes. |
| ¿Por qué BFS? | Pasos con coste uniforme en cuatro direcciones; encuentra el mínimo número de pasos. Una heurística no es necesaria para justificar este tamaño de plano. |
| ¿Podría usar Dijkstra o A*? | Sí, especialmente con costes distintos o búsquedas mayores, pero sería otra decisión que habría que medir y probar. No afirmar que están implementados. |
| ¿Quién recibe una tarea automática? | Un candidato libre, conectado, colocado y automático del mismo almacén, elegido por camino desde recogida; puede ser otro distinto del que preguntó. |
| ¿Manual quiere decir movimiento manual? | No. La persona elige la asignación; el cliente sigue ejecutando el recorrido. |
| ¿Un timeout significa que no se guardó? | No. Puede haberse escrito y perdido la respuesta. Consultar y distinguir operaciones repetibles de altas que pueden duplicarse. |
| ¿Qué evita ejecutar dos veces un paso? | El contador persistido y la comprobación dentro de Advance; repetir no vuelve a mover. |
| ¿Cómo cambia la tarea al llegar? | Se actualizan posición, paso, recogida y finalización en la misma transacción; un trigger guarda el evento de entrega. |
| ¿Dónde está la tabla de historial? | No existe: la misma tabla contiene completadas y la vista las filtra. |
| ¿Cómo sabemos si un robot está conectado? | Señal reciente más acceso habilitado; para hijos propios también observamos su proceso. No es una promesa de salud física. |
| ¿Qué pasa si desconecto el robot? | Se conserva su celda y tarea. Revocar externo retira acceso, no mata su proceso remoto. [Clientes y flota](clientes-y-flota.md). |
| ¿Hay recuperación automática de cualquier fallo? | No. Puede reanudar el mismo cliente; no hay reasignación ni resolución general de bloqueos. |
| ¿Podéis garantizar cero colisiones? | Se impide ocupar la misma celda en el modelo discreto; no hay garantías temporales de movimiento físico ni reservas de recorridos completos. |
| ¿Ocultar un botón protege la operación? | No. La comprobación autoritativa está en AccessFilter. Se puede mostrar una petición rechazada como empleado. |
| ¿Autenticación y autorización son lo mismo? | Una identifica; la otra decide si esa identidad puede actuar sobre ese almacén y recurso. |
| ¿Qué protege CSRF? | Las escrituras con cookies frente a peticiones que no aportan el token correspondiente. No sustituye a HTTPS ni a los permisos. |
| ¿Guardáis contraseñas o tokens en claro? | Contraseña mediante PasswordHasher; credencial robot aleatoria y hash SHA-256. No son el mismo tratamiento ni el mismo tipo de secreto. |
| ¿Cambiar permisos cierra la sesión? | Los cambios ordinarios se consultan de nuevo; contraseña, estado activo y salida revocan mediante versión. |
| ¿Por qué no guardar la sesión en una variable global? | Cada petición lleva una cookie protegida y se contrasta con almacenamiento. La variable session de JavaScript pertenece a ese navegador, no autentica a toda la API. |
| ¿Qué pasa al reiniciar? | SQLite conserva datos; el arranque prepara/migra sin borrar, y el inicio de procesos depende de intención y configuración. Los borradores del navegador no son datos confirmados. |
| ¿La demo contiene código de coordinación especial? | No. Prepara datos opcionales; se usan los mismos endpoints, permisos y clientes. |
| ¿Cómo se relacionan Swagger y vuestra API? | OpenAPI describe los controladores y Swagger UI permite invocarlos. Mostrar un GET con 200 y un POST con 201, localizar el recurso creado por su ID y explicar la cookie y la cabecera antifalsificación. [Práctica de API](api.md#swagger-y-una-práctica-sin-terminal). |
| ¿Por qué REST y no SOAP? | El requisito permite elegir y JSON/HTTP encaja con ambos clientes. No implementamos dos protocolos por aparentar más complejidad. |
| ¿Por qué SQLite y no otro servidor? | Facilita persistencia y pruebas del alcance actual. Su límite de escritura y el despliegue en un equipo son costes reconocidos. |
| ¿Puede una empresa usarlo tal cual con robots físicos? | No: faltan protocolos y garantías de maquinaria, operación de producción, copias, claves y otros requisitos. El dominio y la separación de procesos representan el problema; no certifican un producto industrial. |

## Leer la sintaxis sin perder el sentido

| Construcción que puede señalar el profesor | Cómo explicarla aquí |
| --- | --- |
| `record`, `init`, `with` | Mensajes y valores con propiedades definidas al construir; with crea una copia con cambios. No guarda nada en SQLite. |
| `RobotPosition?`, `is not { } position`, `??` | Representan y tratan la ausencia de posición; no inventan una coordenada cero. |
| Constructor primario | Declara dependencias en la firma de la clase; no elimina la responsabilidad de entender su duración. |
| `Task<T>` frente a `TransportTaskResponse` | El primero representa una operación asíncrona; el segundo, una tarea de transporte del negocio. |
| `await` / `CancellationToken` | Espera asíncrona y señal de cancelación cooperativa. No implican crear un hilo por robot. |
| `using` / `finally` | Liberación de recursos y limpieza incluso ante errores o retornos. En una transacción no confirmada, salir no la convierte en éxito. |
| `ActionResult<T>` / `IActionResult` | Resultado que ASP.NET Core transforma en HTTP, con código y cuerpo según la rama. |
| `Queue`, `HashSet`, `Dictionary` | Orden de exploración, celdas visitadas y asociación entre claves/valores; justificar cada colección por su uso. |
| LINQ `Where`, `Select`, `Any` | Filtrar, transformar y preguntar por existencia. No todo LINQ aquí consulta SQL: muchas colecciones ya están en memoria. |
| SQL parametrizado | Texto de consulta separado de valores; no concatenar un nombre recibido como código SQL. |
| `ExecuteNonQuery`, `ExecuteScalar`, `ExecuteReader` | Filas afectadas, primer valor o lectura de filas; mostrar un ejemplo real de cada uno. |
| `RETURNING`, `ON CONFLICT`, índice parcial | Recuperar el cambio, resolver un conflicto concreto y restringir solo filas que cumplen una condición. No confundirlos con un try/catch universal. |
| Callback JavaScript | Función que se entrega para ejecutarse al guardar, refrescar o elegir una celda; seguir quién la invoca. |
| DOM, JSON y SVG | Árbol visual del navegador, formato de mensajes y gráfico del mapa; no son tres formas de base de datos. |

## Ensayo por parejas

Intercambiad los papeles de quien pregunta y quien navega por el código. Los dos deberían poder hacer todos estos ejercicios sin instrucciones paso a paso de una IA:

1. **Registro, cinco minutos.** Predecir la petición, poner las paradas, registrar, explicar el ID y mostrar persistencia tras reiniciar. Después probar nombre vacío y explicar por qué no se alcanza la acción.
2. **Una entrega, diez minutos.** Cliente manual, tarea con ruta, asignación y un paso. Mostrar qué variables cambian en SQLite y dónde se confirma la transacción. Seguir la entrega al historial.
3. **Dos operaciones en conflicto.** Leer las pruebas de asignación/ocupación concurrente. Explicar qué resultado sería inválido antes de ejecutarlas. No usar dos clics casuales como única evidencia.
4. **Permisos en dos sesiones.** Crear un gestor para un almacén, intentar otro y después retirarle acceso. Mostrar la decisión del filtro y la actualización de la web.
5. **Interrupción.** Parar durante una tarea, enseñar posición conservada y reanudar. Para un externo, revocar y observar 401; distinguir ambas operaciones.
6. **Paralelismo.** Preparar al menos dos tareas asignadas con coordenadas y robots colocados; consultar cálculo secuencial y paralelo, comparar rutas y explicar por qué el tiempo puede variar.
7. **Frontend.** Dibujar un borrador, cancelarlo, volver a dibujar y guardar. Explicar cuándo se hace red, dónde vive el borrador y qué ocurre si otra sesión ocupa la zona.

## Evidencia y límites de las pruebas

[RobotRegistrationTests](../tests/Switchyard.Tests/RobotRegistrationTests.cs) verifica altas; [TaskAssignmentTests](../tests/Switchyard.Tests/TaskAssignmentTests.cs), conflictos de asignación; [TaskMovementTests](../tests/Switchyard.Tests/TaskMovementTests.cs), pasos y retorno; [ParallelRouteTests](../tests/Switchyard.Tests/ParallelRouteTests.cs), equivalencia y uso del cálculo paralelo; [AccessAndOperationsTests](../tests/Switchyard.Tests/AccessAndOperationsTests.cs), permisos; [StartupTests](../tests/Switchyard.Tests/StartupTests.cs), arranque y migración; [RobotApiClientTests](../tests/Switchyard.Tests/RobotApiClientTests.cs), respuestas y errores HTTP; [TransportSecurityTests](../tests/Switchyard.Tests/TransportSecurityTests.cs), transporte; [RobotLifecycleTests](../tests/Switchyard.Tests/RobotLifecycleTests.cs), suspensión y credenciales. [Chromium](../tests/browser/README.md) añade interacciones y procesos reales.

`TestApiFactory` prepara una API con almacenamiento temporal y cuentas de prueba. Muchas pruebas HTTP usan TestServer en memoria; la prueba HTTPS y las de navegador sí abren sockets reales. No todos los tests prueban la red física, ni una captura móvil demuestra que se haya configurado un teléfono.

## Relación con la asignatura y cambios posibles

El proyecto utiliza cliente-servidor, REST/JSON, persistencia, procesos independientes, asincronía, exclusión y cálculo paralelo. La revisión anterior del equipo tomó como referencia [los ejercicios de clase en este commit](https://github.com/mglezz/SistemasDistribuidos-ProgramacionParalelo/tree/c2cb37f48442dec6fd9bbde332a22948f7c13db3); eso no implica que el profesor haya aprobado cada elección ni que todo reproduzca su estilo literal.

Si pregunta «¿por qué no habéis hecho X?», identificad el requisito que cubriría, la alternativa, el coste y la prueba necesaria. Por ejemplo, WebSockets reduciría ciertas consultas, pero exigiría otra gestión de conexiones; un ORM ocultaría parte del SQL, pero no eliminaría las reglas de concurrencia; un nuevo algoritmo de rutas no resolvería por sí solo el reparto, la energía o los interbloqueos.

Las decisiones deben poder cambiar si aparece una necesidad real. Decir que algo está fuera del alcance es válido cuando se explica el motivo y no se presenta como una funcionalidad ya terminada.
