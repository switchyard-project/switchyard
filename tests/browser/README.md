# Pruebas del editor en un navegador real

Estas pruebas ejecutan Chromium contra una API .NET con SQLite temporal. Nunca utilizan la base de desarrollo ni un servidor que tengas abierto. La API arranca en un puerto libre y se detiene al finalizar; los datos temporales se eliminan.

Desde la raíz, con el SDK .NET 10 y Node 24:

```bash
dotnet build Switchyard.sln --configuration Release
npm ci --prefix tests/browser
```

Instala el navegador desde esta carpeta y ejecuta las pruebas:

```bash
cd tests/browser
npx playwright install chromium
npm test
```

En Linux puede ser necesario `npx playwright install --with-deps chromium`. La CI hace estos pasos en Ubuntu. Windows conserva las pruebas .NET; el recorrido de navegador automatizado se ejecuta en Linux y se ha comprobado también en macOS.

Las pruebas conservan la cobertura del editor (arrastre, confirmación, persistencia, coordenadas, solapamientos, cancelación, fallos de red, foco, táctil y planta de 50 × 50 m). Ahora comprueban también edición/borrado de zonas, selección exacta de celdas, edición/borrado de tareas pendientes y separación de la vista operativa de consulta.

La suite usa **sesiones reales**, cookie y antifalsificación. Comprueba el inicio de sesión del empleado, su única lista de almacenes autorizados, creación de tareas, ocultación de acciones de gestión y salida. Las pruebas API complementan esto intentando operaciones prohibidas directamente: no basta con esconder botones.

Una prueba carga los ejemplos sin iniciar clientes, conecta **tres procesos .NET reales** desde Robots y verifica creación de una tarea, movimiento, aviso de entrega e historial. Después añade un almacén propio, suspende un cliente y registra un externo; al reiniciar sin demo solo se conectan los tres locales habilitados. Otra prueba conserva el regreso a carga de un cliente independiente y comprueba que termina al revocar su acceso. Se prueba además conexión concurrente, reinicio durante una ruta y parada/reanudación fuera de carga, preservando la tarea y la posición. La escucha HTTP utiliza un comodín: las peticiones remotas se rechazan antes de autenticar (la comprobación de interfaz real se omite si no hay ninguna disponible). Las instancias y bases son temporales; al terminar se cierran los procesos propios.

Se comprueban ambos temas en almacenes, actividad, diseño, robots, tareas, historial y usuarios; también navegación, título sobre las pestañas, sincronización entre pestañas, almacenamiento bloqueado y anchos móviles. Se prueba el cambio de permisos con una sesión abierta, la ocultación de Diseño para empleados y la asignación manual a un cliente .NET real cuyo modo se cambia desde la web. Axe revisa reglas WCAG A/AA; no equivale a una auditoría completa ni a una prueba en un teléfono físico. El mapa operativo no tiene barras de desplazamiento; en plantas grandes las celdas se reducen y el editor conserva la entrada numérica como alternativa.

Node, Playwright y axe son herramientas de desarrollo. Para ejecutar la aplicación basta con .NET y un navegador.
