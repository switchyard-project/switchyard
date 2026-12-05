# Arrancar Switchyard en Visual Studio

**Establece `Switchyard.Api` como proyecto de inicio.** Ese proyecto sirve la web. El perfil **Switchyard.Api** trabaja con tus datos; **Switchyard.Demo** prepara ejemplos en una base separada y activa el arranque de clientes locales.

## Primera ejecución

1. Abre `Switchyard.sln` con Visual Studio para Windows compatible con el SDK .NET 10 instalado y la carga de trabajo de ASP.NET/web.
2. Compila la solución.
3. Pulsa con el botón derecho en **Switchyard.Api → Establecer como proyecto de inicio**.
4. Para explorar los ejemplos, selecciona el perfil **Switchyard.Demo** y pulsa F5 o Ctrl+F5. Para tus propios almacenes, usa **Switchyard.Api** y configura antes el [primer administrador](acceso-y-roles.md#ejecutar-sin-datos-de-demostración).
5. Abre <http://localhost:5080> si el IDE no abre el navegador.
6. Entra con una [cuenta de demostración](acceso-y-roles.md), abre el almacén y crea una tarea escogiendo recogida y destino en el mapa.

Ambos perfiles mantienen HTTP local en 5080 y escuchan HTTPS por red en 7080. Prepara una vez el certificado de desarrollo y, para otro dispositivo, su confianza y nombre siguiendo [red local](red-local.md). Visual Studio puede solicitar confianza para el certificado local.

No tienes que iniciar Contracts ni Tests. Los tres robots preparados ya son procesos .NET independientes, aunque el servidor los haya lanzado para facilitar la exposición.

## Depurar un robot propio

Registra otro robot desde la web, colócalo en el plano y genera su credencial desde la ficha. En la configuración **local** de depuración de Switchyard.Robot:

- Usa `--auto ID_DEL_ROBOT http://localhost:5080` como argumentos.
- Define `SWITCHYARD_ROBOT_TOKEN` con la credencial emitida.
- Mantén la API abierta e inicia una nueva instancia de Switchyard.Robot, o ejecuta el cliente desde la terminal.

No publiques la credencial en `launchSettings.json`. Los perfiles compartidos contienen IDs de ejemplo que debes sustituir en tu configuración local. No arranques un segundo proceso con la identidad de un robot que ya está conectado.

En PowerShell, desde la raíz:

```powershell
$env:SWITCHYARD_ROBOT_TOKEN = 'CREDENCIAL_DE_LA_FICHA'
dotnet run --project src/Switchyard.Robot -- --auto ID_DEL_ROBOT http://localhost:5080
```

`--auto` reclama tareas y avanza por celdas. `--work` se conserva para una entrega de texto confirmada con Intro; las tareas con coordenadas necesitan `--auto`. El alta habitual se hace desde la web con permisos de gestión.

## Qué está comprobado

Los comandos y procesos se comprueban con .NET en macOS y mediante pruebas automatizadas. La interfaz de Visual Studio de Windows no se ha ejecutado en este equipo: Carlos debe comprobar los clics del IDE durante la revisión.

Referencias: [compatibilidad de .NET en Windows](https://learn.microsoft.com/en-us/dotnet/core/install/windows), [perfiles de depuración](https://learn.microsoft.com/en-us/visualstudio/debugger/project-settings-for-csharp-debug-configurations-dotnetcore) y [dotnet run](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-run).
