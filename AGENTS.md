# Instrucciones para trabajar en Switchyard

## Contexto y lecturas

Switchyard es un proyecto de Sistemas Distribuidos y Programación en Paralelo para coordinar robots en un almacén simulado. Cada robot debe ser un cliente .NET independiente; el sistema debe comunicarse mediante una API y conservar su estado. La propuesta actual usa REST con JSON.

Antes de trabajar, lee:

1. [README.md](README.md): propósito, alcance y estado público del proyecto.
2. [Flujo de trabajo](docs/flujo-de-trabajo.md): acuerdo de colaboración y entrega.
3. [Índice técnico](docs/README.md) y los documentos relevantes para la tarea.
4. [Criterios de código](docs/criterios-de-codigo.md): legibilidad, alcance incremental, pruebas y documentación de cada funcionalidad.

La entrada web permite crear/elegir almacenes y añadir zonas rectangulares. Los paneles robots.html y tasks.html conservan el contexto con ?warehouse=ID. DatabaseInitializer migra los datos anteriores al almacén 1 sin borrarlos; los clientes que omiten warehouseId mantienen ese valor. El editor permite dibujar por arrastre, consultar zonas y usar el formulario; cada celda representa 1 × 1 metro y las medidas son enteras en planta. Las páginas comparten modos claro/oscuro mediante theme.js y las variables semánticas de theme.css; conserva esa paleta al añadir componentes. En las tareas con coordenadas, la API calcula cada paso con búsqueda en anchura y el plano consulta el resultado. El registro de robots está implementado con .NET 10, ASP.NET Core y SQLite. El panel web en `src/Switchyard.Api/wwwroot` usa HTML, CSS y módulos JavaScript, se sirve desde la API y permite registrar robots, crear tareas y consultar ambas listas cada cinco segundos con la pestaña visible. `http-client.js` y `collection-panel.js` comparten transporte y ciclo de consulta entre las páginas. Las tareas de transporte ya se crean, asignan y completan desde la API y la consola; el panel también asigna una tarea pendiente a un robot libre del mismo almacén; el cliente automático avanza por celdas, espera si no hay camino y completa las tareas con coordenadas al llegar a la entrega. La issue #41 incorpora autenticación: administrador global, gestor y empleado limitados a almacenes asignados; el empleado consulta y crea tareas. Lee docs/acceso-y-roles.md y funcionalidades/14–16 para la versión vigente. La API usa cookies con antifalsificación para personas y credenciales Bearer individuales para robots; AccessFilter aplica permisos en todos los controladores. No añadas rutas que omitan esas comprobaciones. warehouse.html es la vista operativa de consulta; design.html contiene el editor, y history.html separa las tareas completadas. Solo se editan/borran tareas sin asignar. Los robots nuevos tienen nombre libre e ID generado; los registros anteriores se conservan. En Development con Demo:Enabled, la API solo prepara datos de ejemplo; nunca borres datos para restablecerlos. El perfil Switchyard.Demo usa data/demo.db y activa aparte LocalRobots:AutoStart. El perfil normal no crea ejemplos ni almacenes vacíos; Bootstrap crea el primer administrador sin depender de la demo. El cliente automático reclama tareas con coordenadas si está colocado. El acceso desde un teléfono requiere configurar red y HTTPS; no hay app móvil nativa. No des por elegidas tecnologías pendientes ni presentes funciones previstas como implementadas.

Los permisos ordinarios se actualizan sin cerrar la sesión; contraseña, estado activo y salida revocan las sesiones anteriores. Cada robot tiene `controlMode` persistido: en manual recibe una asignación humana y ejecuta el recorrido con su cliente .NET; en automático participa en el reparto por camino más corto. `--auto` mantiene el cliente continuo en ambos modos. Cambiar de modo conserva la tarea activa y no lanza un proceso remoto. La navegación del almacén sitúa su nombre por encima de las pestañas; Diseño y las acciones de gestión dependen de la sesión actual. Consulta las entregas 18, 19 y 20 del índice técnico.

Los controles de modo y colocación están en cada ficha. La colocación utiliza un minimapa y Conectar robot inicia un proceso .NET local en Development, con carga inicial obligatoria en una zona charging. No se recolocan procesos locales vivos ni robots con comunicación reciente. La carga se exige en la primera preparación local; una reanudación conserva posición y tarea fuera del cargador. No hay porcentaje de batería ni una política de energía para clientes externos. Consulta las entregas 22, 24 y 25. LocalRobotFleet gestiona procesos de cualquier almacén, sin listas de robots especiales. La conexión conjunta está en POST /api/warehouses/{id}/connections y respeta los mismos permisos que la conexión individual. Actividad utiliza isConnected, sin consultar endpoints de demo.

Los perfiles escuchan en HTTP localhost:5080 y HTTPS 0.0.0.0:7080. Lee docs/red-local.md: la confianza y el nombre del certificado se preparan una vez por entorno; nunca desactives TLS. HTTP solo admite conexión y Host de bucle local en Development, sin confiar en cabeceras proxy. El lanzador toma la dirección de Kestrel, no de la petición. Cada robot conserva client_kind y connection_enabled; los anteriores migran como externos. El arranque conjunto/automático solo inicia locales habilitados. Desconectar revoca acceso y detiene únicamente procesos propios; reiniciar confirma su salida antes de reanudar. Los externos conservan su ejecución independiente y se reautorizan emitiendo otra credencial. El lanzador sigue limitado a Development, separado de Demo:Enabled. Las pruebas usan HTTPS en TestServer y Kestrel real con un certificado temporal para comprobar la red.

## Flujo esperado

- Revisa `git status`, la rama actual y los cambios existentes antes de editar. Conserva el trabajo del usuario o de otros colaboradores.
- Consulta la issue de la tarea. Si no existe y el encargo incluye implementarla en el repositorio, crea una issue acotada antes de empezar. Usa responsables acordados y cuentas verificadas; no inventes el usuario de Carlos.
- Trabaja en una rama `<tipo>/<issue>-<descripcion-en-ingles>` creada desde `develop` actualizado; el PR de tarea apunta a `develop`. `main` recibe promociones revisadas desde `develop`. No mezcles tareas sin relación.
- Usa Conventional Commits, con título en inglés y referencia real a la issue al final del título: `tipo(ambito): descripcion [refs #numero]`. Una referencia únicamente en el cuerpo no cumple esta regla. La documentación y las explicaciones al equipo van en español.
- Completa las comprobaciones pertinentes, revisa el diff y publica la rama y el PR cuando formen parte del encargo. Usa la plantilla de PR y explica resultados y limitaciones reales.
- Usa `Refs: #numero` en los PR de tareas hacia `develop`. Tras su integración y validación, cierra la issue indicando que está integrada en `develop`, todavía no publicada en `main`. Las promociones hacia `main` enlazan las issues incluidas; `Closes #numero` solo se usa allí para una issue aún abierta que se complete con la promoción.
- Si una entrega depende de otra pendiente de revisión, puede partir de esa rama y abrir un PR hacia ella, indicando la dependencia. No lo integres en la rama de tarea: espera a que se integre el requisito, incorpora `origin/develop` mediante merge, cambia la base del PR a `develop` y revisa el diff y la CI antes de integrar.
- La integración requiere revisión humana del compañero. No la simules ni integres automáticamente un PR sin ella y sin autorización para integrar.
- No hagas force push a `main` o ramas compartidas, no borres trabajo ajeno y no incluyas secretos ni archivos generados innecesarios.

## Calidad y continuidad

- Mantén el README comprensible para una persona que no conoce el código. Las explicaciones técnicas van en `docs/`.
- Documenta las decisiones relevantes y sus motivos. Diferencia acuerdos, propuestas y asuntos pendientes.
- Comprueba lo que cambies con herramientas adecuadas. Para documentación, revisa enlaces y gráficos; cuando exista código, usa sus comandos reales de compilación y pruebas.
- No inventes comandos, métricas, resultados de tests ni garantías sobre colisiones, bloqueos o recuperación.
- Mantén alineados los contratos y ejemplos cuando cambie una API o el modelo de datos.
- Trabaja por funcionalidades pequeñas. Documenta cada una en `docs/funcionalidades/`, incluyendo el recorrido del código, los métodos, las decisiones, las comprobaciones y preguntas que puedan surgir en la exposición.
- Comprobaciones del código actual: `dotnet build Switchyard.sln --configuration Release`, `dotnet test Switchyard.sln --configuration Release --no-build` y `dotnet format Switchyard.sln --verify-no-changes --no-restore`.
- Al terminar, resume los archivos o comportamientos modificados, las verificaciones, la issue y el PR o commit resultante, y cualquier impedimento pendiente.

## Excepción histórica y límites

La documentación inicial asociada a la issue #1 tiene autorización expresa para commit y push directo a `main` sin PR. La excepción termina al publicar esa primera entrega y no se extiende a trabajos posteriores.

El 25 de noviembre de 2026, el usuario pidió trasladar las referencias a los títulos de los commits ya publicados. Se corrigieron los mensajes de las entregas #1 y #2 y su integración, conservando los archivos y la autoría. Esta corrección puntual del historial no autoriza futuras reescrituras de `main`; la nueva convención se recoge en la issue #4.

Respeta las instrucciones expresas del usuario para la tarea actual. Si autoriza otra excepción al flujo, documenta su alcance; no conviertas una excepción puntual en una regla permanente. Las protecciones de ramas y la CI no deben darse por activas solo porque esta guía las describa.

Las interacciones del editor se prueban en `tests/browser` con Chromium y una API temporal. Consulta su README; Node solo se requiere para estas pruebas de desarrollo.
