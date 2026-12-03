# 23 · Cálculo paralelo de rutas

Actividad muestra las rutas previstas de las tareas en curso. La API lee zonas, posiciones y tareas en una sola instantánea y calcula un camino por robot colocado y con tarea de transporte activa. Esta entrega aplica el ejemplo de `Parallel.ForEach` y `Stopwatch` del tema 8, sección 8.3. [Issue #60](https://github.com/switchyard-project/switchyard/issues/60)

## Cómo funciona

1. [WarehouseActivityRepository](../../src/Switchyard.Api/Data/WarehouseActivityRepository.cs) lee el almacén dentro de una transacción de lectura y cierra la conexión antes de hacer los cálculos.
2. Cada iteración recibe una posición inicial y el siguiente objetivo, la recogida o la entrega. Copia las celdas de estanterías, añade las posiciones de los demás robots y usa la misma [búsqueda en anchura](../../src/Switchyard.Api/Data/GridPath.cs) que utiliza el movimiento.
3. Con dos o más rutas por calcular, `Parallel.ForEach` reparte los índices. Cada iteración tiene su propia cuadrícula, su cola y su registro de celdas visitadas. Escribe su resultado en una posición distinta del array.
4. [Actividad](../../src/Switchyard.Api/wwwroot/activity.js) recibe la instantánea con las rutas calculadas. Utiliza sus celdas para dibujar las líneas discontinuas y muestra el modo de cálculo.

El movimiento sigue pasando por la API, que calcula el siguiente paso con la ocupación actual y lo confirma dentro de una transacción de escritura. Dos rutas previstas pueden cruzarse. Su coordinación sigue dependiendo de la validación de cada paso.

## Demostración y comparación

1. Deja dos robots colocados con dos tareas asignadas y mantén detenidos sus clientes mientras comparas. Así se conservan las posiciones iniciales y la fase de las tareas.
2. En **Actividad**, comprueba que aparecen las dos líneas y el indicador **cálculo paralelo**.
3. Con la sesión del almacén abierta, usa la consola del navegador para comparar el mismo estado varias veces. Cambia `id` por el que aparece en `?warehouse=` de la página.

```javascript
const id = 1;
for (const mode of [false, true]) {
    const times = [];
    for (let run = 0; run < 11; run++) {
        const response = await fetch(`/api/warehouses/${id}/activity?parallel=${mode}`, { cache: "no-store" });
        if (!response.ok) throw new Error(`HTTP ${response.status}`);
        const result = await response.json();
        if (run > 0) times.push(result.calculationMilliseconds);
    }
    times.sort((a, b) => a - b);
    console.log(mode ? "Paralelo" : "Secuencial", times[5], "ms (mediana)");
}
```

`GET /api/warehouses/{id}/activity` devuelve `zones`, `robots`, tareas pendientes o asignadas en `tasks` y `routes` con `robotId` y `cells`. Una ruta vacía significa que el objetivo está bloqueado. `parallel` indica el modo usado y `calculationMilliseconds` mide el cálculo, sin incluir SQLite ni la red. Con menos de dos rutas se usa el bucle secuencial. El parámetro `parallel=false` permite elegirlo también con varias rutas. El acceso sigue los permisos de consulta del almacén.

## Medición local

Se hicieron dos pasadas de calentamiento y 21 mediciones por modo en Windows, con .NET 10 en Release y 18 procesadores lógicos disponibles. Se alternó el orden de los modos. Los robots se mantuvieron en su posición y las rutas coincidieron en todas las peticiones.

| Plano | Rutas | Secuencial, mediana | Paralelo, mediana |
| --- | ---: | ---: | ---: |
| 12 × 12 | 3 | 0,083 ms | 0,150 ms |
| 50 × 50 | 16 | 5,277 ms | 4,154 ms |

Estas cifras describen la medición local. Se pueden repetir en la consola con las mismas casillas, sin los clientes en movimiento.

## Preguntas para la defensa

- **¿Qué se paraleliza?** Las rutas de robots distintos. Dentro de cada ruta, BFS sigue procesando su cola en orden.
- **¿Por qué no hace falta `Interlocked`?** Cada iteración escribe en un índice distinto y el bucle espera a que terminen todas antes de enviar el resultado.
- **¿Por qué puede tardar más con pocos robots?** Repartir el trabajo tiene un coste. Conviene comparar tiempos con varios tamaños de carga y repetir la medición.
- **¿Qué pasa si el mapa cambia después de la lectura?** La línea muestra el camino previsto con la instantánea recibida. El siguiente paso se vuelve a calcular sobre el estado actual.

## Comprobaciones

Las [pruebas de API](../../tests/Switchyard.Tests/ParallelRouteTests.cs) comparan los dos modos, comprueban estanterías y robots como obstáculos, verifican el cambio de objetivo después de recoger y comprueban que consultar las rutas no mueve robots. La [prueba de Chromium](../../tests/browser/warehouse-editor.test.cjs) verifica que Actividad dibuja los caminos recibidos desde la API.
