<p align="center">
  <img src="assets/headers/system.svg" alt="Switchyard · El sistema" width="100%">
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="36"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="36"></a>
  <a href="ejecucion.md"><img src="assets/nav/start.svg" alt="Primera entrega" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <img src="assets/nav/glossary.svg" alt="Glosario" height="36">
</p>

# Palabras que encontrarás en el proyecto

Los nombres del panel están en español. En el código y en los mensajes entre programas verás también sus equivalentes en inglés.

## Del panel al código

| En el almacén | En el código | Qué representa |
| --- | --- | --- |
| Almacén | `warehouse` | Un plano con sus propios robots, zonas y tareas. |
| Celda | `row`, `column` | Una posición de un metro de lado. La esquina superior izquierda es (1, 1). |
| Estantería | `shelf` | Un obstáculo. Para recoger junto a él se elige un acceso libre. |
| Bahía | `dock` | Una zona transitable como Recepción o Expedición. |
| Punto de carga | `charging` | Un lugar donde iniciar un cliente local y al que puede regresar. |
| Recogida y entrega | `pickupCell`, `destinationCell` | Los dos objetivos de una tarea, en ese orden. |
| Recogida realizada | `pickedUp` | El robot ya puede dirigirse al destino. |
| Paso | `step` | Número que ayuda a reconocer una petición repetida. |
| Señal | `last_seen` | Hora de la comunicación reciente que guarda el servidor. |

## Cuando dos programas se hablan

- Un **proceso** es un programa en ejecución. Puedes cerrar el navegador y dejar funcionando la API y los robots.
- Un **cliente** envía peticiones. El navegador y cada robot son clientes distintos. La **API** es el conjunto de operaciones que ofrece el servidor.
- **HTTP** define cómo se envían las peticiones y se reciben las respuestas. **HTTPS** protege la comunicación. **JSON** es el formato en el que viajan datos como el nombre de un robot y su posición.
- Una **cookie de sesión** permite reconocer a una persona entre peticiones. Un robot envía su propia credencial en la cabecera `Authorization`. El identificador del robot indica quién es, pero por sí solo no da acceso.
- **CSRF** es el riesgo de que otro sitio provoque una acción usando la sesión abierta en tu navegador. El panel incluye un valor adicional en las peticiones que cambian datos.

## Cuando dos clientes quieren lo mismo

Una **transacción** agrupa cambios que se confirman juntos. Si una tarea se crea con un robot manual y la asignación falla, se descarta también el alta. Un **índice único** impide guardar combinaciones repetidas, por ejemplo dos posiciones en la misma celda del mismo almacén.

La **concurrencia** aparece cuando varias operaciones avanzan durante el mismo intervalo. El **paralelismo** permite hacer cálculos a la vez, como dos rutas independientes. Una **espera asíncrona** deja que el programa atienda otro trabajo mientras llega una respuesta.

[Ver un ejemplo de dos peticiones en conflicto](datos-y-concurrencia.md#por-qué-validar-y-escribir-juntos)

## Al leer C# y JavaScript

| Expresión | Cómo leerla |
| --- | --- |
| `record`, `init`, `with` | Definen datos, limitan cuándo se asignan y permiten crear una copia modificada. |
| `RobotPosition?`, `??` | La posición puede faltar. El segundo operador ofrece un valor alternativo. |
| Constructor primario | Indica en la cabecera de la clase qué necesita para funcionar. |
| `Task<T>` y `TransportTaskResponse` | El primero representa una operación asíncrona. El segundo describe una tarea de transporte. |
| `await`, `CancellationToken` | Esperar el resultado y poder pedir que la operación se detenga. |
| `using`, `finally` | Liberar recursos o ejecutar la limpieza aunque haya un error. |
| `ActionResult<T>`, `IActionResult` | Resultado que ASP.NET Core convierte en una respuesta HTTP. |
| `Queue`, `HashSet`, `Dictionary` | En una búsqueda permiten atender celdas por orden, recordar las visitadas y reconstruir el camino. |
| `Where`, `Select`, `Any` | Filtrar, transformar y comprobar si existe una coincidencia. |
| `ExecuteNonQuery`, `ExecuteScalar`, `ExecuteReader` | Obtener las filas afectadas, un valor o un lector de filas de una consulta SQL. |
| `RETURNING`, `ON CONFLICT` | Devolver el dato modificado o indicar qué hacer si se incumple una condición de unicidad. |
| DOM y SVG | La estructura de la página en el navegador y el formato gráfico con el que se dibuja el plano de Actividad. |
| `callback` | Función que otra parte del programa ejecutará, por ejemplo al elegir una celda. |

[Seguir estos términos por el código](recorrido-del-codigo.md)

---

<p align="center">
  <a href="arquitectura.md"><img src="assets/nav/architecture.svg" alt="Arquitectura" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="datos-y-concurrencia.md"><img src="assets/nav/data.svg" alt="Concurrencia" height="36"></a>
  <a href="recorrido-del-codigo.md"><img src="assets/nav/code.svg" alt="Código" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
