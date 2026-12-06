# Dónde vive cada parte

Switchyard tiene **un servidor coordinador y varios clientes independientes**. Distribuido significa que se comunican mediante mensajes y no comparten la memoria de sus procesos. Podemos ejecutarlos en un solo ordenador para ensayar o repartirlos entre equipos de la red.

## Despliegue

```mermaid
flowchart TB
    subgraph Otro["Dispositivos clientes"]
        Navegador["Navegador · HTML, CSS y JavaScript"]
        Externo["Cliente .NET externo · proceso propio"]
    end
    subgraph Servidor["Equipo donde se inicia Switchyard.Api"]
        subgraph Proceso["Proceso de la API"]
            K["Kestrel · escucha HTTP/HTTPS"]
            Seguridad["Autenticación y permisos"]
            C["Controladores"]
            R["Repositorios y cálculo de rutas"]
            L["LocalRobotFleet · lanzador de Desarrollo"]
            M["RobotMonitor · supervisa señales"]
        end
        Local["Cliente .NET local · otro proceso"]
        Datos[("Archivo SQLite")]
    end
    Navegador <-->|"HTTPS"| K
    Externo <-->|"HTTPS + Bearer"| K
    Local <-->|"HTTP de bucle local o HTTPS"| K
    K --> Seguridad --> C --> R --> Datos
    L -. "inicia y detiene sus hijos" .-> Local
    M --> Datos
```

El navegador puede estar en el servidor o en otro equipo. El botón de conectar inicia el robot **en el servidor**, no en el teléfono. SQLite está junto a la API; los clientes no abren su archivo. El monitor y el lanzador son servicios dentro del proceso API, no servidores independientes.

## Proyectos y responsabilidades

| Proyecto o carpeta | Qué contiene | Qué no hace |
| --- | --- | --- |
| [Switchyard.Api](../src/Switchyard.Api) | Arranque, controladores REST, seguridad, persistencia y coordinación. También sirve archivos web. | No ejecuta el bucle de trabajo del robot dentro del servidor. |
| [Switchyard.Robot](../src/Switchyard.Robot) | Programa de consola, bucle de trabajo y cliente HTTP. | No elige celdas leyendo SQLite. |
| [Switchyard.Contracts](../src/Switchyard.Contracts) | Mensajes C# de peticiones y respuestas, validaciones y constantes compartidas. | No es un proceso ni una base de datos. |
| [wwwroot](../src/Switchyard.Api/wwwroot) | Páginas, estilos y módulos que se ejecutan en el navegador. | No autoriza operaciones por sí misma. |
| [Pruebas .NET](../tests/Switchyard.Tests) y [de navegador](../tests/browser) | Escenarios con bases temporales, HTTP y clientes reales. | No sustituyen la comprensión del programa ni prueban maquinaria física. |

Compartir un record de Contracts no convierte una llamada HTTP en una llamada local. El cliente serializa JSON, el servidor recibe otro objeto y la respuesta vuelve a cruzar la red.

## Qué bloque arranca la API

Abre [Program.cs de la API](../src/Switchyard.Api/Program.cs). El orden tiene consecuencias:

1. `WebApplication.CreateBuilder` reúne configuración, entorno y servicios.
2. `AddAccessControl` prepara autenticación; `AddControllers` registra controladores con `AccessFilter`.
3. `AddSingleton` registra una instancia de cada repositorio y del lanzador. Un repositorio conserva la cadena de conexión; abre conexiones por operación, no una conexión mutable compartida.
4. `AddHostedService` activa el monitor y **la misma instancia** del lanzador registrada antes.
5. Después de `Build`, `DatabaseInitializer.Initialize` prepara el esquema; `BootstrapAdministrator` crea la primera cuenta si procede; `DemoInitializer.Initialize` prepara ejemplos solo si se pidió.
6. Se configuran el tratamiento de errores, seguridad del transporte, archivos estáticos y seguridad de la API.
7. `MapControllers` publica las rutas; `Run` mantiene el servidor escuchando. Un controlador suelto no abre un puerto.

`GetDatabasePath` resuelve la ruta respecto al directorio de contenido del servidor. Los valores habituales y los perfiles están en [puesta en marcha](ejecucion.md).

## Qué atraviesa una petición

```mermaid
flowchart TD
    HTTP["Petición"] --> T["Transporte seguro"]
    T --> Estatico{"¿Archivo estático?"}
    Estatico -->|"sí"| Archivo["HTML, JS, CSS o imagen"]
    Estatico -->|"ruta API"| Auth["Routing y autenticación"]
    Auth --> Limite["Límite de intentos de login"]
    Limite --> CSRF["Antifalsificación en escrituras humanas"]
    CSRF --> Binding["JSON, binding y validación del modelo"]
    Binding --> Permiso["AccessFilter: identidad y almacén"]
    Permiso --> Controlador["Acción del controlador"]
    Controlador --> Repo["Repositorio y SQL"]
```

Es una vista del recorrido habitual, no una lista completa de todos los filtros internos de ASP.NET Core. Una petición puede terminar antes del controlador: transporte inseguro, sesión ausente, antifalsificación, JSON inválido o permisos. Por eso un breakpoint en `Register` no se alcanza necesariamente al recibir un 400 o 403.

Los archivos de la interfaz son públicos. Lo protegido son los datos y las operaciones: `AccessFilter` vuelve a comprobarlos, aunque alguien quite un botón oculto o cambie una URL. No basta con esconder Diseño.

## Decisiones que podemos defender

| Elección | Motivo y coste |
| --- | --- |
| REST y JSON | Contrato legible, utilizable por .NET y navegador. No se implementa SOAP además porque el requisito permite elegir. Hay operaciones de acción, como reclamar trabajo; no presentamos el diseño como un ejercicio de REST estricto sin excepciones. |
| ASP.NET Core y Kestrel | Resuelven HTTP, routing y serialización. Seguimos teniendo sockets por debajo, aunque no los gestionamos a mano. |
| SQLite y SQL directo | Persistencia reproducible sin servidor adicional y reglas visibles. Una sola escritura a la vez limita la escala. |
| Un coordinador | Simplifica la autoridad sobre posiciones y tareas. Es un punto único de fallo; no hay consenso entre réplicas. |
| HTML y módulos JavaScript | Interfaz pequeña y depurable sin framework ni compilación del frontend. Se acepta cierta repetición de estructura HTML. |
| Repositorios concretos | Separan HTTP de SQL sin una capa genérica que solo reenvíe llamadas. La coordinación reside hoy en los repositorios y el lanzador, no en una supuesta capa de dominio inexistente. |
| Ejemplos y lanzador separados | Tener datos preparados no cambia el protocolo ni los permisos. El lanzador ayuda en Desarrollo; no pretende ser un supervisor de producción. |

Para ampliar capacidad, no basta con duplicar la API: su bloqueo de procesos es local y SQLite es un archivo de esta instalación. Haría falta diseñar propiedad del trabajo, almacenamiento y coordinación compartidos, además de volver a probar sus garantías.
