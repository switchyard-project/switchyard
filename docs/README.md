# Documentación de Switchyard

El [README principal](../README.md) presenta la aplicación. Aquí guardaremos las explicaciones necesarias para construirla, mantenerla y defender sus decisiones durante la exposición.

## Documentos disponibles

| Documento | Qué encontrarás |
| :--- | :--- |
| [Arranque en Visual Studio](visual-studio.md) | Proyecto de inicio, perfiles de API y robot, y pasos para la primera entrega. |
| [Ejecución y primera demo](ejecucion.md) | Requisitos, comandos, configuración, persistencia y resolución de problemas. |
| [01 · Registro de robots](funcionalidades/01-registro-de-robots.md) | Contrato HTTP, recorrido del código, métodos, decisiones, pruebas y preguntas para la exposición. |
| [02 · Panel web](funcionalidades/02-panel-web.md) | Interfaz adaptable, consultas periódicas, estados de error y decisiones para el futuro acceso móvil. |
| [03 · Tareas de transporte](funcionalidades/03-tareas-de-transporte.md) | Creación, asignación, finalización y persistencia. Demo de consola y preguntas para la defensa. |
| [04 · Panel de tareas](funcionalidades/04-panel-de-tareas.md) | Crear tareas, consultar todos los estados y demostrar cambios desde el cliente .NET; módulos compartidos y límites de la interfaz. |
| [05 · Almacenes y zonas](funcionalidades/05-almacenes-y-zonas.md) | Planos configurables, separación de trabajo, migración y preguntas para la defensa. |
| [06 · Asignación desde la web](funcionalidades/06-asignacion-desde-la-web.md) | Elección de robot, concurrencia con la consola y defensa de las decisiones. |
| [07 · Editor visual](funcionalidades/07-editor-visual-del-almacen.md) | Dibujo por arrastre, fichas, escala en metros y pruebas del navegador. |
| [08 · Modos claro y oscuro](funcionalidades/08-modos-claro-y-oscuro.md) | Preferencia del navegador, paleta compartida y consistencia de las cuatro páginas. |
| [09 · Robot automático](funcionalidades/09-robot-automatico.md) | Espera de asignaciones, confirmaciones automáticas y reintentos del cliente .NET. Consulta también el [regreso a carga](funcionalidades/13-regreso-a-carga.md). |
| [10 · Posiciones de robots](funcionalidades/10-posiciones-de-robots.md) | Colocación en el plano, ocupación de celdas y persistencia. |
| [11 · Movimiento en el plano](funcionalidades/11-movimiento-en-el-plano.md) | Recogida y entrega por coordenadas, búsqueda de camino y actualización del plano. |
| [12 · Elegir zonas al crear una tarea](funcionalidades/12-tareas-desde-zonas.md) | Entrega anterior: selección por nombre, sustituida en la web por el selector exacto de celdas de la entrega 14. |
| [13 · Regreso a carga](funcionalidades/13-regreso-a-carga.md) | Retorno a un cargador disponible después de entregar. |
| [14 · Operación del almacén](funcionalidades/14-operacion-del-almacen.md) | Mapa operativo, edición de zonas y tareas, selector de celdas e historial. |
| [15 · Flota y demostración](funcionalidades/15-flota-avisos-y-demostracion.md) | Identidad de robots, procesos .NET, eventos persistentes y avisos. |
| [16 · Autenticación y permisos](funcionalidades/16-autenticacion-y-permisos.md) | Cookies, credenciales de máquina, permisos por almacén y pruebas. |
| [17 · Asignación por el camino más corto](funcionalidades/17-asignacion-por-camino.md) | Elección del robot libre con menos pasos hasta la recogida. |
| [18 · Permisos durante la sesión](funcionalidades/18-permisos-en-sesion.md) | Actualización de permisos sin cerrar sesión y revocación de credenciales. |
| [19 · Modos de robot](funcionalidades/19-modos-de-robot.md) | Elección del modo desde la web, asignación manual y convivencia con el reparto automático. |
| [20 · Navegación y estilo](funcionalidades/20-navegacion-y-estilo.md) | Jerarquía del almacén, visibilidad por permisos y controles compartidos en ambos temas. |
| [21 · Revisión frente a la asignatura](funcionalidades/21-revision-con-la-asignatura.md) | Comparación con los ejercicios, complejidad, duplicación y preparación de la defensa. |
| [22 · Fichas y conexión de robots](funcionalidades/22-fichas-y-conexion-de-robots.md) | Controles por robot, minimapa y arranque local con carga inicial. |
| [23 · Cálculo paralelo de rutas](funcionalidades/23-rutas-en-paralelo.md) | Instantánea del plano, Parallel.ForEach y comparación con el cálculo secuencial. |
| [24 · Demostración complementaria](funcionalidades/24-demostracion-complementaria.md) | Datos de ejemplo opcionales, arranque normal, procesos locales y compatibilidad. |
| [25 · Red y ciclo de vida](funcionalidades/25-red-y-ciclo-de-vida.md) | HTTPS por LAN, procesos locales y externos, suspensión, reinicio, concurrencia y revisión de arquitectura. |
| [Red local](red-local.md) | Preparación inicial de certificados y acceso desde otro ordenador o teléfono. |
| [Acceso y roles](acceso-y-roles.md) | Cuentas de demo, permisos, gestión de usuarios y conexión de robots. |
| [Criterios de código](criterios-de-codigo.md) | Cómo mantener el código sencillo, legible y verificable en las siguientes entregas. |
| [Cómo trabajamos](flujo-de-trabajo.md) | Responsables, issues, ramas, commits, pull requests y criterios de revisión. Punto de entrada para colaboradores. |
| [Arquitectura del proyecto](arquitectura.md) | Qué componentes existen y qué sigue propuesto para la coordinación de robots. |
| [Identidad visual](identidad-visual.md) | Paleta, símbolo y recursos gráficos del proyecto. |

## Lo que iremos documentando

Cada funcionalidad tendrá su documento en `funcionalidades/`, con el comportamiento, los métodos que lo implementan, las decisiones y sus comprobaciones. El primer documento cubre el registro y el de movimiento explica la búsqueda inicial de rutas.

Cada documento deberá dejar claro qué está implementado, cómo se comprueba y qué limitaciones tiene. Los comandos de instalación y arranque se escribirán y verificarán con el código real.

Los asistentes de IA también deben consultar [AGENTS.md](../AGENTS.md) antes de trabajar en el repositorio.
