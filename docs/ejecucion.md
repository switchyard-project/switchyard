# Ejecutar Switchyard

Necesitas el **SDK de .NET 10** y un navegador. Funciona por terminal en macOS, Windows y Linux; el panel se sirve desde la API y SQLite guarda el estado sin instalar otro servidor. Node solo se utiliza en las pruebas de desarrollo del navegador.

## Primera demostración

Desde la raíz del repositorio:

```bash
dotnet build Switchyard.sln --configuration Release
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Api
```

Abre <http://localhost:5080> e inicia sesión con una de las [cuentas de demostración](acceso-y-roles.md). Por ejemplo: `admin@switchyard.local`, contraseña `Demo.Admin-2026!`.

1. Abre el almacén de demostración. Verás estanterías, bahías, cargadores y tres robots.
2. En **Actividad**, comprueba que aparecen tres clientes .NET en ejecución.
3. En **Tareas**, pulsa la recogida y el destino para elegir sus celdas. Para una prueba corta, usa fila 2, columna 1 y fila 2, columna 2.
4. Crea la tarea. Un robot libre la recogerá automáticamente; también puedes asignarla desde el panel antes de que la recoja.
5. Vuelve a **Actividad** para seguirlo. Al entregar aparecerá un aviso y la tarea pasará a **Historial**. Después buscará un cargador disponible.
6. Detén la API con Ctrl+C. Se detienen también los procesos de la demo. Al volver a arrancar con la misma base se conservan zonas, robots, tareas, cuentas y eventos.

La preparación se activa mediante `appsettings.Development.json` y solo en el entorno Development del perfil local. Si el almacén inicial ya tenía datos, se crea otro para la demostración, sin vaciar el anterior. Reiniciar no restablece las zonas que hayas editado.

Si algún proceso de demostración se detiene, **Reiniciar robots detenidos** en Actividad permite recuperarlo. Se conservará su tarea asignada. La detección de falta de comunicación tarda más de quince segundos, con comprobación cada cinco; la tarea no se reasigna automáticamente.

## Trabajar con otro almacén

El administrador crea el almacén y asigna sus gestores/empleados desde Usuarios. En Diseño se dibujan las zonas; en Robots se registran nombres y se colocan los clientes. Para ejecutar sus robots hay que iniciar procesos .NET con las [credenciales de cada robot](acceso-y-roles.md#conectar-un-robot-propio). La flota automática de demostración solo inicia sus tres robots, no todos los registros que añadas.

Un robot registrado no demuestra que su proceso esté ejecutándose. Una tarea asignada tampoco garantiza que haya camino libre: puede esperar ante un bloqueo.

## Base de datos y configuración

La ruta predeterminada es `src/Switchyard.Api/data/switchyard.db` cuando se usa el comando anterior. Las rutas relativas se resuelven desde el directorio de contenido del servidor. SQLite puede crear archivos `-wal` y `-shm`; están excluidos de Git.

Para una prueba independiente, sin borrar datos:

```bash
dotnet run --project src/Switchyard.Api --configuration Release --no-build -- --Database:Path data/otra-demo.db --urls http://localhost:5081
```

Abre ahora <http://localhost:5081>. La flota de demostración toma la dirección HTTP local donde escucha la API. `--no-build` reutiliza la compilación anterior: recompila cuando cambies C#.

Para ejecutar sin flota preparada en Desarrollo, añade `--Demo:Enabled false`. En una base nueva necesitarás configurar el administrador inicial; consulta [acceso y roles](acceso-y-roles.md#ejecutar-sin-datos-de-demostración). En Production se exige HTTPS para la sesión y nunca se preparan cuentas ni procesos de demo. Usa una base distinta de la demostración.

## Contratos y clientes

La API requiere autenticación. Las personas usan una cookie y un token antifalsificación para escrituras. Los robots usan su credencial Bearer y únicamente pueden ejecutar su propio trabajo. Las peticiones anónimas de ejemplos anteriores ya no son válidas.

`GET /api/tasks?warehouseId=ID` conserva todos los estados. La web muestra pendientes/asignadas en Tareas y completadas en Historial. Los IDs antiguos de robot siguen siendo válidos, pero el alta desde la web ya genera el ID y pide un nombre.

## Comprobar el proyecto

```bash
dotnet build Switchyard.sln --configuration Release
dotnet test Switchyard.sln --configuration Release --no-build
dotnet format Switchyard.sln --verify-no-changes --no-restore
```

La suite usa bases temporales y sesiones reales. Las instrucciones para Chromium, recorrido de demo y accesibilidad están en [tests/browser/README.md](../tests/browser/README.md).

## Si algo no arranca

- **No aparece la web:** revisa la dirección que imprime la API y si el puerto está ocupado.
- **La demo no inicia clientes:** compila la solución; verifica que `dotnet` esté en PATH y que el perfil use una dirección HTTP local. La página muestra el error y permite reintentar.
- **No puedes entrar con una cuenta de demo:** comprueba Development, `Demo:Enabled`, la base configurada y si cambiaste o desactivaste esa cuenta. Reiniciar no restablece contraseñas.
- **El robot recibe 401:** falta su credencial, se ha rotado o está utilizando la de otra instalación. Genera otra desde su ficha.
- **403:** la identidad no tiene permiso sobre esa operación o almacén.
- **La tarea espera:** comprueba que existe un cliente automático libre, colocado en ese almacén, y que la ruta no está bloqueada. Las tareas asignadas esperan a su propio robot.
- **No sabes si se guardó una tarea:** actualiza antes de repetir. La creación aún no tiene una clave de idempotencia; repetirla puede crear otra tarea.

No se ha probado la interfaz de Visual Studio en este Mac. Carlos puede verificar el recorrido del IDE durante la revisión; las instrucciones están en [Visual Studio](visual-studio.md).
