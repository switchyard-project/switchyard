<p align="center">
  <img src="assets/headers/system.svg" alt="Switchyard · El sistema" width="100%">
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="36"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="36"></a>
  <a href="ejecucion.md"><img src="assets/nav/start.svg" alt="Primera entrega" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

# Quién decide el siguiente paso

Si cierras la pestaña mientras Atlas lleva una carga, **el robot puede terminar la entrega**. El navegador sirve para dar órdenes y consultar el mapa. El programa que pide cada paso sigue funcionando mientras tenga conexión con el servidor.

## Despliegue

```mermaid
flowchart LR
    W["Panel web"] <-->|"Tareas y consultas"| A["API de Switchyard"]
    R["Robot Atlas"] <-->|"Trabajo y pasos"| A
    B["Robot Boreal"] <-->|"Trabajo y pasos"| A
    A <-->|"Leer y guardar"| D[("SQLite")]
    classDef mint fill:#63E6BE,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef blue fill:#7CB8FF,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef amber fill:#FFBF69,color:#101820,stroke:#38505D,stroke-width:1.5px
    class A mint
    class W,R,B blue
    class D amber
```

Cada robot es un **proceso independiente**. Se comunica por mensajes con la API incluso si ambos se ejecutan en el mismo ordenador. El botón **Conectar robot** inicia el cliente local en el equipo del servidor. También puedes iniciar un cliente externo en [otro equipo](red-local.md).

**Kestrel** es la parte de ASP.NET Core que escucha las peticiones de red. Dentro de la API, `LocalRobotFleet` gestiona los procesos que ha creado y `RobotMonitor` comprueba si dejan de llegar señales. Solo el servidor abre la base de datos.

## Proyectos y responsabilidades

| Carpeta | Qué encontrarás |
| --- | --- |
| [Switchyard.Api](../src/Switchyard.Api) | El servidor recibe peticiones, comprueba los permisos, calcula rutas y guarda cambios. También sirve el panel. |
| [Switchyard.Robot](../src/Switchyard.Robot) | El programa de cada robot pide trabajo, solicita pasos y vuelve a intentarlo ante fallos temporales. |
| [Switchyard.Contracts](../src/Switchyard.Contracts) | Las definiciones en C# de los datos que intercambian el servidor y los robots. |
| [wwwroot](../src/Switchyard.Api/wwwroot) | Las páginas HTML, los estilos CSS y el JavaScript que se ejecuta en cada navegador. |
| [tests](../tests) | Pruebas de las reglas, las comunicaciones y el uso del panel. |

## El viaje de una tarea

```mermaid
sequenceDiagram
    participant P as Panel
    participant A as API
    participant R as Atlas
    P->>A: Crear tarea de Recepción a Expedición
    A-->>P: Tarea guardada
    R->>A: ¿Tengo trabajo?
    A-->>R: Tarea asignada
    R->>A: Solicitar el siguiente paso
    A-->>R: Posición confirmada
    P->>A: Consultar actividad
    A-->>P: Posición y ruta prevista
```

El robot repite la petición de paso hasta llegar a la recogida y después a la entrega. El panel consulta el estado por separado. De ahí que una ficha pueda tardar un instante en reflejar un movimiento que ya se ha guardado.

## Decisiones de diseño

| Elección | Qué aporta y qué limita |
| --- | --- |
| Una API común | Todos consultan la misma posición y las mismas tareas. Si el servidor se detiene, los robots no pueden confirmar nuevos pasos. |
| HTTP y JSON | El navegador y .NET pueden compartir el mismo protocolo. Los mensajes cruzan la red y una respuesta puede perderse. |
| SQLite y consultas SQL directas | Basta un archivo para conservar los datos. Las reglas se ven en las consultas y solo un escritor puede modificar la base a la vez. |
| Un repositorio por área | Separa las peticiones web de las consultas SQL. Las reglas de asignación y movimiento viven junto a los datos que necesitan. |
| JavaScript y consultas periódicas | El panel funciona sin un servidor web adicional. Consultar a intervalos genera tráfico aunque nada cambie. Una conexión permanente exigiría gestionar reconexiones. |
| Ejemplos y arranque de robots independientes | Puedes tener datos de ejemplo sin procesos activos o iniciar clientes locales en un almacén propio. El lanzador solo está disponible en desarrollo. |

Para usar varios servidores habría que decidir quién controla cada proceso y cómo compartir el estado. El bloqueo de la flota solo protege una instancia y la base de datos pertenece a esa instalación.

<details>
<summary><strong>Detalle técnico · Cómo se inicia la API y qué comprueba antes de aceptar una petición</strong></summary>

### Inicio de la API

Abre [Program.cs de la API](../src/Switchyard.Api/Program.cs). El orden tiene consecuencias:

1. `WebApplication.CreateBuilder` reúne configuración, entorno y servicios.
2. `AddAccessControl` prepara autenticación; `AddControllers` registra controladores con `AccessFilter`.
3. `AddSingleton` registra una instancia de cada repositorio y del lanzador. Un repositorio conserva la cadena de conexión; abre conexiones por operación, no una conexión mutable compartida.
4. `AddHostedService` activa el monitor y **la misma instancia** del lanzador registrada antes.
5. Después de `Build`, `DatabaseInitializer.Initialize` prepara el esquema; `BootstrapAdministrator` crea la primera cuenta si procede; `DemoInitializer.Initialize` prepara ejemplos solo si se pidió.
6. Se configuran el tratamiento de errores, seguridad del transporte, archivos estáticos y seguridad de la API.
7. `MapControllers` publica las rutas; `Run` mantiene el servidor escuchando. Un controlador suelto no abre un puerto.

`GetDatabasePath` resuelve la ruta respecto al directorio de contenido del servidor. Los valores habituales y los perfiles están en [puesta en marcha](ejecucion.md).

### Recorrido de una petición

```mermaid
flowchart TD
    HTTP["Petición"] --> T["Transporte seguro"]
    T --> Estatico{"¿Archivo estático?"}
    Estatico -->|"sí"| Archivo["HTML, JS, CSS o imagen"]
    Estatico -->|"ruta API"| Auth["Ruta e identidad"]
    Auth --> Limite["Límite de intentos de login"]
    Limite --> CSRF["Antifalsificación en escrituras humanas"]
    CSRF --> Binding["Lectura y validación del JSON"]
    Binding --> Permiso["AccessFilter: identidad y almacén"]
    Permiso --> Controlador["Acción del controlador"]
    Controlador --> Repo["Repositorio y SQL"]
    classDef mint fill:#63E6BE,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef blue fill:#7CB8FF,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef amber fill:#FFBF69,color:#101820,stroke:#38505D,stroke-width:1.5px
    class Controlador,Repo mint
    class HTTP,T,Archivo,Auth,Limite,CSRF,Binding blue
    class Estatico,Permiso amber
```

Es una vista del recorrido habitual, no una lista completa de todos los filtros internos de ASP.NET Core. Una petición puede terminar antes del controlador: transporte inseguro, sesión ausente, antifalsificación, JSON inválido o permisos. Por eso un punto de interrupción en `Register` no se alcanza necesariamente al recibir un 400 o 403.

El navegador puede descargar los archivos de la interfaz. Para acceder a los datos, `AccessFilter` comprueba los permisos aunque alguien cambie la dirección de la página.

</details>

**Siguiente paso** · [Leer una petición y su respuesta](api.md)

---

<p align="center">
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="datos-y-concurrencia.md"><img src="assets/nav/data.svg" alt="Concurrencia" height="36"></a>
  <a href="recorrido-del-codigo.md"><img src="assets/nav/code.svg" alt="Código" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
