<p align="center">
  <img src="docs/assets/switchyard-banner.svg" alt="Switchyard. Cada robot, a su destino. Una flota, en sintonía." width="100%">
</p>

<p align="center">
  <strong>Coordinación distribuida de robots autónomos en un almacén simulado.</strong><br>
  Procesos independientes. Rutas compartidas. Trabajo en equipo.
</p>

<p align="center">
  <a href="#la-idea">La idea</a> ·
  <a href="#cómo-encaja-todo">Cómo funciona</a> ·
  <a href="#la-demo-que-queremos-construir">La demo</a> ·
  <a href="#por-dónde-empezamos">Hoja de ruta</a> ·
  <a href="docs/flujo-de-trabajo.md">Cómo trabajamos</a> ·
  <a href="docs/README.md">Documentación técnica</a>
</p>

> **Ya puedes utilizarlo:** crea tus almacenes, diseña sus zonas y conecta robots desde sus fichas. Cada robot tiene su propio cliente .NET; el mapa muestra sus movimientos y los avisos cuentan qué ocurre. Puedes asignar tareas a mano o dejar que el servidor las reparta. Administradores, gestores y empleados tienen permisos diferentes. Para probarlo sin configurar todo, hay un [perfil opcional con datos de ejemplo](docs/ejecucion.md#primera-demostración).

## La idea

Un robot necesita cruzar un pasillo. Otro viene de frente. Un tercero se ha quedado parado justo en la salida.

Por separado, llevar una caja de un sitio a otro parece sencillo. Cuando varios robots comparten espacio, hacen falta acuerdos: quién pasa primero, dónde espera cada uno y qué hacemos si alguien deja de responder.

**Switchyard es el coordinador de ese almacén.** Cada robot es una aplicación cliente en .NET, ejecutada como un proceso independiente y conectada a un servidor mediante una API REST. El servidor organiza las tareas y los desplazamientos, y una base de datos conserva el estado del sistema.

No necesitaremos robots físicos: veremos su actividad en una simulación. Eso nos permitirá introducir obstáculos, provocar fallos y observar cómo responde el conjunto.

El nombre viene de los patios ferroviarios donde se organizan trenes y desvíos. Aquí cambiamos las vías por pasillos y los trenes por robots, pero la idea es la misma: coordinar muchos movimientos para que cada uno llegue a su destino.

## Qué queremos conseguir

| En el almacén… | Switchyard deberá… |
| :--- | :--- |
| Hay pedidos por mover. | Asignar tareas a los robots disponibles. |
| Varios robots necesitan el mismo pasillo. | Organizar turnos para que no ocupen un espacio incompatible. |
| Aparece un obstáculo. | Buscar una ruta alternativa o esperar si no hay paso. |
| Un robot deja de responder. | Detectar la pérdida de comunicación y gestionar su tarea sin dar por libre su posición. |
| Queremos saber qué ha pasado. | Guardar el estado y los eventos relevantes para poder consultarlos. |

Nace como un proyecto de **Sistemas Distribuidos y Programación en Paralelo**, desarrollado en pareja. Queremos que también tenga sitio en un portfolio: un problema reconocible, decisiones que podamos explicar y una demostración reproducible.

El caso de uso se inspira en la logística real. El resultado será un prototipo educativo; operar maquinaria física exigiría otras garantías y validaciones.

## El panel que ya funciona

![Vista operativa del almacén de demostración con estanterías, bahías, cargadores y robots.](docs/assets/warehouse-activity.png)

*Captura real de la vista **Actividad**. El mapa se ajusta a la pantalla y es de consulta. En **Tareas** eliges las celdas, en **Historial** revisas las entregas y en **Diseño** organizas el espacio. [Prueba el recorrido completo](docs/ejecucion.md).*

## Diseñar el almacén

![Editor del almacén de Switchyard con zonas y ficha de características.](docs/assets/warehouse-editor.png)

Dibuja sobre el plano o introduce las medidas en el formulario. Cada celda representa **1 × 1 metro**. Pulsa una estantería, una bahía o un punto de carga para ver sus características, editarla o borrarla. El trazo se guarda cuando tú lo confirmas. Todas las páginas tienen **modo claro y oscuro**; el selector de la cabecera recuerda tu preferencia.

## Un vistazo al almacén

![Esquema conceptual de un almacén: dos robots siguen rutas separadas entre estanterías, mientras un tercero espera ante una zona reservada.](docs/assets/warehouse-concept.svg)

*Referencia visual del proyecto. El mapa operativo ya existe; las reservas temporales y sus garantías siguen pendientes.*

Nos gustaría que la actividad se entendiera de un vistazo: qué está haciendo cada robot, qué zonas están ocupadas y por qué alguien tiene que esperar. La simulación será también nuestra forma de explicar lo que ocurre por debajo.

## Cómo encaja todo

```mermaid
flowchart LR
    subgraph robots["Clientes independientes · .NET"]
        R1["Robot 01"]
        R2["Robot 02"]
        RN["Robot …"]
    end

    R1 <-->|"API REST"| API["Servidor coordinador"]
    R2 <-->|"API REST"| API
    RN <-->|"API REST"| API
    API <-->|"Guarda y consulta"| DB[("Base de datos")]
    UI["Panel de simulación"] <-->|"Consulta y control"| API

    classDef robot fill:#132B2A,stroke:#63E6BE,color:#F4F7FB
    classDef service fill:#152538,stroke:#7CB8FF,color:#F4F7FB
    classDef storage fill:#302719,stroke:#FFBF69,color:#F4F7FB
    class R1,R2,RN robot
    class API,UI service
    class DB storage
```

- **Los robots** pedirán trabajo, comunicarán su posición y solicitarán permiso para avanzar. Cada uno tendrá su propio proceso y podrá desconectarse de forma independiente.
- **El servidor** mantendrá una visión común del almacén: tareas, rutas y reservas de espacio. Tener una ruta calculada no significará tener permiso para recorrerla sin más.
- **La base de datos** conservará el mapa, las tareas, el último estado conocido de los robots y los eventos necesarios para seguir la actividad. Al reiniciar, habrá que comprobar ese estado antes de reanudar movimientos.
- **El panel** permitirá ver la simulación y preparar escenarios. El cliente .NET exigido por la asignatura será cada robot; el panel web es una interfaz adicional, construida con HTML, CSS y JavaScript.

La primera entrega usa **REST con mensajes JSON**, un servidor **ASP.NET Core sobre .NET 10** y **SQLite**. El panel inicial se sirve desde la misma API, sin instalar otro servidor. Las decisiones y sus motivos están en la [documentación técnica](docs/README.md).

### Dónde entra el trabajo en paralelo

Varios robots se comunican y avanzan de forma concurrente. Cuando el panel abre Actividad, una petición permite al servidor [calcular en paralelo las rutas previstas](docs/funcionalidades/23-rutas-en-paralelo.md) de varios robots.

Después habrá que comprobar que esas rutas pueden convivir. Dos cálculos correctos por separado pueden proponer el mismo pasillo a la vez: coordinar las reservas es lo que convierte las rutas individuales en un plan compartido.

## La demo que queremos construir

La exposición debería contar una historia que se pueda seguir sin leer el código:

1. **Abrimos el almacén.** Cargamos un mapa pequeño con estanterías, puntos de recogida y destinos.
2. **Arrancamos diez robots.** Cada uno se conecta desde su propio proceso .NET. El panel muestra cómo se incorporan.
3. **Les damos trabajo.** Aparecen tareas y vemos cómo se reparten, se mueven y esperan cuando comparten un paso.
4. **Cambiamos el escenario.** Añadimos un obstáculo en una celda libre. Los robots afectados deberán recalcular o esperar.
5. **Desconectamos un robot.** El servidor detecta su ausencia. En el escenario de demostración, una tarea de recogida aún no iniciada podrá pasar a otro robot; su última posición seguirá tratándose con cautela.
6. **Revisamos lo ocurrido.** Consultamos las tareas y los eventos guardados para explicar las decisiones del sistema.

Queremos poder repetir esta demo con un escenario preparado, comprobar el resultado y responder con el código delante: quién decide, qué se guarda y qué ocurre cuando dos peticiones llegan a la vez.

## Por dónde empezamos

El mayor riesgo del proyecto es intentar resolver toda la robótica de un almacén antes de tener una aplicación que funcione. Por eso empezaremos con **un mapa en cuadrícula, movimientos por turnos y un único servidor coordinador**. Los robots serán procesos separados desde el principio.

| Etapa | Qué queremos ver funcionando |
| :--- | :--- |
| **0 · Presentarnos al servidor — disponible** | Un cliente .NET registra un robot; la API permite consultarlo y conserva el alta en SQLite. |
| **0.1 · Un panel para empezar — disponible** | Alta y listado desde el navegador, consultas periódicas y diseño adaptable. |
| **1 · Una entrega completa — disponible** | Creamos la tarea en el panel, un cliente .NET la solicita y confirma su entrega; el panel muestra los cambios guardados. |
| **1.1 · Un espacio propio — disponible** | Creamos almacenes, dibujamos y editamos zonas, y mantenemos separados robots y tareas. |
| **1.2 · Operación y acceso — disponible** | Mapa de actividad, tareas por celdas, historial, avisos y tres roles con permisos por almacén. |
| **1.3 · Ejemplos opcionales — disponible** | Un perfil separado prepara un almacén y tres robots. Usa las mismas funciones que cualquier otro almacén. |
| **1.4 · Red y conexiones — disponible** | Acceso por LAN con HTTPS, desconexión y reinicio local, revocación de clientes externos y reanudación de tareas. |
| **2 · Un almacén compartido** | Varios robots se desplazan con reservas de espacio y esperas visibles. |
| **3 · Rutas en paralelo — disponible** | El servidor calcula las rutas previstas de Actividad y permite comparar tiempos con el cálculo secuencial. |
| **4 · Cuando algo falla** | Introducimos obstáculos y desconexiones, detectamos bloqueos y probamos una recuperación acotada. |
| **5 · Una demo reproducible** | Arrancamos diez procesos, mostramos el panel y documentamos cómo repetir el escenario. |

El registro, el panel, el movimiento por celdas, el acceso por roles y una demo con tres procesos están implementados. Siguen pendientes las reservas temporales, la reasignación tras fallos y ampliar la demostración a diez robots. Para la primera versión quedan fuera los robots físicos, los mapas 3D, el aprendizaje automático y la alta disponibilidad del servidor. Preferimos una simulación pequeña que podamos entender, medir y defender bien.

### El almacén en el bolsillo

El panel se adapta a pantallas pequeñas y ya diferencia los permisos de cada persona. Un empleado puede consultar y crear tareas en sus almacenes desde el navegador. Una app móvil propia sigue siendo opcional. Los perfiles de desarrollo ya escuchan por HTTPS en la red local y mantienen el acceso desde el servidor. Para entrar desde otro dispositivo, prepara una vez su [nombre y certificado de confianza](docs/red-local.md). No se publica el servidor en Internet.

## Estado del repositorio y puesta en marcha

Necesitas el **SDK de .NET 10**. Si utilizas Visual Studio, empieza por [los perfiles y proyectos de inicio](docs/visual-studio.md). Para empezar con tus propios datos, configura el [primer administrador](docs/acceso-y-roles.md#ejecutar-sin-datos-de-demostración). Desde la raíz del repositorio:

```bash
dotnet build Switchyard.sln --configuration Release
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Api
```

Abre [el panel de Switchyard](http://localhost:5080), entra con tu cuenta y crea el primer almacén. El arranque normal no añade ejemplos. También ofrece HTTPS por red en el puerto 7080; la [guía de red local](docs/red-local.md) explica la preparación inicial de los dispositivos.

Si prefieres explorar primero un almacén preparado, detén la API y elige este perfil:

```bash
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Demo
```

Utiliza una base separada (`data/demo.db`) y las [cuentas de ejemplo](docs/acceso-y-roles.md). Puedes cambiar sus zonas, robots y tareas: reiniciar conserva tus cambios. La demostración solo aporta datos; las funciones de la aplicación son las mismas.

En Visual Studio basta con **Switchyard.Api** como proyecto de inicio y el perfil que quieras utilizar. No necesitas Node ni un frontend aparte. Las cuentas públicas y el arranque automático de robots se preparan solo en Desarrollo; no son una configuración de producción.

La [guía de ejecución](docs/ejecucion.md) explica el recorrido, las pruebas y la configuración. Para preparar la exposición, consulta [operación del almacén](docs/funcionalidades/14-operacion-del-almacen.md), [flota y avisos](docs/funcionalidades/15-flota-avisos-y-demostracion.md) y [autenticación y permisos](docs/funcionalidades/16-autenticacion-y-permisos.md).

Por ahora puedes explorar:

```text
switchyard/
├── README.md                 Presentación del proyecto
├── AGENTS.md                 Contexto e instrucciones para asistentes de IA
├── Switchyard.sln            Solución .NET
├── src/                      API, cliente robot y contratos de mensajes
├── tests/                    Pruebas de API, persistencia y cliente
├── .github/                  Plantillas y comprobaciones automáticas
└── docs/
    ├── README.md             Índice de documentación técnica
    ├── ejecucion.md          Arranque, pruebas y demostración
    ├── funcionalidades/      Explicación del código y preguntas para la defensa
    ├── criterios-de-codigo.md Convenciones para desarrollar por partes
    ├── flujo-de-trabajo.md    Acuerdo de colaboración y entrega
    ├── arquitectura.md       Propuesta inicial y decisiones pendientes
    ├── identidad-visual.md   Colores, símbolo y uso de los recursos
    └── assets/               Ilustraciones SVG e isotipo en SVG y PNG
```

## Cómo trabajamos

Cada tarea tendrá una issue con responsable, una rama propia y commits que permitan seguir su historia. Las ramas de tarea salen de `develop` y vuelven mediante un pull request revisado por el compañero. Cuando el conjunto esté validado, otro PR promociona `develop` a `main`, nuestra versión estable. Así podremos saber qué se hizo, por qué y cómo se comprobó.

La [guía de trabajo](docs/flujo-de-trabajo.md) explica el proceso con ejemplos y recoge la excepción de esta primera entrega de documentación. Incluimos plantillas para facilitar las tareas y revisiones, y un [AGENTS.md](AGENTS.md) para que los asistentes de IA compartan el mismo contexto.

## Una identidad para Switchyard

![Paleta de Switchyard: noche #101820, papel #F4F7FB, menta #63E6BE, ámbar #FFBF69 y azul #7CB8FF.](docs/assets/switchyard-palette.svg)

La identidad toma prestado el lenguaje de la señalización: líneas claras, recorridos y puntos de encuentro. El símbolo representa un desvío con tres terminales. La menta acompaña el movimiento, el ámbar señala las esperas y el azul identifica información del sistema. Los estados también llevarán texto o símbolos para que el color no sea la única pista.

Los recursos están incluidos en el repositorio y se pueden editar sin depender de un servicio externo. La [guía de identidad](docs/identidad-visual.md) recoge la paleta y sus usos.

Para usar el símbolo como imagen de perfil, descarga el [isotipo en PNG](docs/assets/switchyard-avatar.png). También está disponible [sin fondo](docs/assets/switchyard-symbol.png) para presentaciones y documentos.

---

**Cada robot, a su destino. Una flota, en sintonía.**
