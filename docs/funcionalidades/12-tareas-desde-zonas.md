# 12 · Elegir zonas al crear una tarea

> Documento de una entrega anterior. Para ejecutar la versión actual, consulta [acceso y roles](../acceso-y-roles.md) y [ejecución](../ejecucion.md). La API ahora requiere autenticación; el alta habitual pide un nombre y genera el ID, el cliente automático reclama tareas y la web selecciona celdas exactas. Las entregas terminadas están en Historial. Los ejemplos antiguos de peticiones anónimas o de registro desde consola no describen el arranque actual.


El plano ya guarda la fila y la columna iniciales de cada estantería, bahía y punto de carga, junto con su tamaño. En **Tareas**, la opción **Zonas del plano** permite elegir recogida y destino por nombre y guardar sus celdas automáticamente. [Issue #37](https://github.com/switchyard-project/switchyard/issues/37)

## Demostración

1. Crea una estantería y una bahía en **Plano**. Deja libre al menos una celda junto a un lado de la estantería.
2. En **Tareas**, elige la estantería como **Zona de recogida** y la bahía como **Zona de destino**. Pulsa **Crear tarea**. La lista muestra los nombres y las celdas calculadas.
3. Si dibujas otra zona en otra pestaña, pulsa **Actualizar** en Tareas para verla enseguida. La actualización periódica también la incorpora.
4. Si necesitas una celda concreta o una tarea con solo nombres, cambia a **Entrada manual**.

## Cómo se obtiene la celda

- En una bahía o un punto de carga se usa la esquina superior izquierda de su rectángulo.
- En una estantería se busca una celda junto a uno de sus cuatro lados, en el orden superior, derecho, inferior e izquierdo. Se descartan las celdas fuera del mapa y las que están dentro de otra estantería. Si no queda ninguna, la opción se muestra como **sin acceso**.
- El acceso se calcula con la geometría del plano. El cliente del robot y la API resuelven durante el recorrido si el robot puede llegar y cómo rodear a los robots que encuentre.

## Recorrido del código

El [panel de tareas](../../src/Switchyard.Api/wwwroot/tasks-dashboard.js) consulta las zonas del almacén. [task-locations.js](../../src/Switchyard.Api/wwwroot/task-locations.js) actualiza las dos listas y prepara nombres y celdas. La función `zoneAccessCell` de [warehouse-geometry.js](../../src/Switchyard.Api/wwwroot/warehouse-geometry.js) escoge la celda según el tipo de zona.

El panel sigue usando `POST /api/tasks` con `pickup`, `destination`, `warehouseId`, `pickupCell` y `destinationCell`. La API comprueba las celdas según el plano vigente y guarda los valores de la tarea en SQLite. El contrato y el esquema ya admitían esos datos.

## Preguntas para la defensa

- **¿Por qué la recogida de una estantería está al lado?** Su rectángulo representa un obstáculo. El robot se detiene en una celda transitable que comparte un lado con él.
- **¿Cada zona tiene que guardar una segunda coordenada?** La celda se deriva del rectángulo y de las estanterías actuales. La tarea persiste la celda elegida para que su recorrido tenga un destino definido.

## Comprobaciones

[Chromium](../../tests/browser/warehouse-editor.test.cjs) crea tareas con los tres tipos de zona, comprueba los datos guardados y verifica que una estantería rodeada aparezca deshabilitada. Otra prueba usa la entrada manual y comprueba el movimiento.
