<p align="center">
  <img src="assets/headers/project.svg" alt="Switchyard · El proyecto" width="100%">
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="36"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="36"></a>
  <a href="ejecucion.md"><img src="assets/nav/start.svg" alt="Primera entrega" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

# Cómo comprobar que todo encaja

Una entrega terminada deja tres pistas. El robot ha pasado por la recogida, ha llegado al destino y la tarea aparece en Historial. Hay otras reglas que cuesta ver en pantalla, como qué ocurre si dos robots intentan entrar en la misma celda a la vez. Para eso sirven las pruebas de concurrencia.

## Cuatro recorridos en el panel

Usa la [base de ejemplo](ejecucion.md) y una cuenta con permisos para cada operación. Si el plano ya ha cambiado, elige celdas que sigan libres.

| Prueba | Qué hacer | Qué observar |
| --- | --- | --- |
| Guardar un robot | Registra un nombre y vuelve a abrir el almacén. | La ficha conserva el identificador. Todavía tienes que colocar y conectar el robot. |
| Interrumpir una entrega | Asigna un trayecto largo a un cliente local, desconéctalo a mitad y vuelve a conectarlo. | Conserva su tarea y su última posición confirmada. La entrega aparece una vez en Historial. |
| Cambiar permisos | Abre dos sesiones, una de administrador y otra de gestor. Retira al gestor el acceso a un almacén. | La API comprueba el nuevo permiso en la siguiente petición. El panel actualiza las opciones al consultar la sesión. |
| Editar a la vez | Dibuja una zona sin guardar. Desde otra sesión guarda una zona que ocupe parte de ese espacio. Intenta guardar el primer dibujo. | El servidor rechaza el solapamiento y el editor conserva el borrador para corregirlo. |

## Cuando dos robots quieren entrar a la vez

Imagina que Atlas y Boreal están a ambos lados de un hueco. Los dos mapas pueden mostrar un camino que pase por él. El resultado importante es **cuántos robots quedan en la celda** después de confirmar los movimientos.

```mermaid
flowchart TD
    A["Atlas pide avanzar"] --> C{"¿Sigue libre la celda?"}
    B["Boreal pide avanzar"] --> C
    C -->|Sí| D["Guardar la nueva posición"]
    C -->|No| E["Buscar otro paso o esperar"]
    classDef mint fill:#63E6BE,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef blue fill:#7CB8FF,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef amber fill:#FFBF69,color:#101820,stroke:#38505D,stroke-width:1.5px
    class D mint
    class A,B blue
    class C,E amber
```

En [TaskMovementTests](../tests/Switchyard.Tests/TaskMovementTests.cs), `ConcurrentMovesCannotEnterTheSameCell` cubre esa situación. La [transacción de movimiento](datos-y-concurrencia.md#por-qué-validar-y-escribir-juntos) permite que la segunda decisión tenga en cuenta la primera. El orden de llegada puede variar.

## Comparar dos formas de calcular rutas

1. Prepara dos robots colocados con tareas asignadas y coordenadas. Para comparar el mismo plano, mantén los clientes detenidos durante las lecturas.
2. En [Swagger](api.md#swagger-y-una-práctica-sin-terminal), abre la consulta de actividad del almacén. Haz una lectura con `parallel=false` y otra con `parallel=true`.
3. Compara los objetivos, las celdas de cada ruta y las posiciones. Las dos consultas deben devolver los mismos recorridos sin mover a los robots.
4. Comprueba el campo `parallel` antes de comparar `calculationMilliseconds`. Con una sola ruta candidata se usa el cálculo secuencial aunque solicites el paralelo.

El tiempo mide el cálculo de las rutas. Quedan fuera la consulta de datos y el viaje por la red. Con mapas pequeños, organizar el trabajo entre varios hilos puede llevar más tiempo del que se ahorra.

## Qué comprueba cada grupo de pruebas

| Si cambia… | Empieza por… |
| --- | --- |
| El registro o la eliminación de recursos | [RobotRegistrationTests](../tests/Switchyard.Tests/RobotRegistrationTests.cs) y [ResourceManagementTests](../tests/Switchyard.Tests/ResourceManagementTests.cs) |
| Las zonas y las órdenes | [WarehouseTests](../tests/Switchyard.Tests/WarehouseTests.cs) y [TransportTaskTests](../tests/Switchyard.Tests/TransportTaskTests.cs) |
| El reparto de tareas | [TaskAssignmentTests](../tests/Switchyard.Tests/TaskAssignmentTests.cs) y [ShortestAssignmentTests](../tests/Switchyard.Tests/ShortestAssignmentTests.cs) |
| Las previsiones de Actividad | [ParallelRouteTests](../tests/Switchyard.Tests/ParallelRouteTests.cs) |
| La comunicación con el robot | [RobotApiClientTests](../tests/Switchyard.Tests/RobotApiClientTests.cs) y [RobotLifecycleTests](../tests/Switchyard.Tests/RobotLifecycleTests.cs) |
| La parada y el reinicio de un proceso local | [LocalRobotProcessTests](../tests/Switchyard.Tests/LocalRobotProcessTests.cs) comprueba también el registro posterior de otro robot. |
| El acceso y la conexión segura | [AccessAndOperationsTests](../tests/Switchyard.Tests/AccessAndOperationsTests.cs) y [TransportSecurityTests](../tests/Switchyard.Tests/TransportSecurityTests.cs) |
| El arranque, las migraciones o el catálogo de rutas | [StartupTests](../tests/Switchyard.Tests/StartupTests.cs) |
| El panel, el teclado y los tamaños de pantalla | [WebDashboardTests](../tests/Switchyard.Tests/WebDashboardTests.cs) y [pruebas de navegador](../tests/browser/README.md) |

## Qué queda fuera

[TestApiFactory](../tests/Switchyard.Tests/TestApiFactory.cs) prepara un servidor de prueba y datos temporales. Muchas peticiones se resuelven en memoria. Las pruebas de HTTPS, de procesos locales y de Chromium también abren conexiones reales. Para confirmar que un teléfono llega al servidor por tu red, hay que [probar ese dispositivo](red-local.md).

[Cómo ejecutar las comprobaciones](comandos.md#comprobaciones) · [Cómo leer un fallo en el código](recorrido-del-codigo.md)

---

<p align="center">
  <a href="comandos.md"><img src="assets/nav/terminal.svg" alt="Comandos" height="36"></a>
  <a href="criterios-de-codigo.md"><img src="assets/nav/standards.svg" alt="Criterios" height="36"></a>
  <a href="flujo-de-trabajo.md"><img src="assets/nav/team.svg" alt="Colaboración" height="36"></a>
  <a href="identidad-visual.md"><img src="assets/nav/identity.svg" alt="Identidad" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
