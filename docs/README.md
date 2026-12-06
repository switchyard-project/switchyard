# Entender Switchyard

Esta guía describe el sistema que existe hoy. No hace falta recorrer el historial de entregas para entender una funcionalidad. Los documentos antiguos se han consolidado; Git y las issues conservan su evolución.

## Orden de lectura

| Paso | Documento | Al terminar deberías poder… |
| --- | --- | --- |
| 1 | [Dominio y casos de uso](dominio-y-casos-de-uso.md) | Explicar el problema, los actores y las reglas sin hablar todavía de clases C#. |
| 2 | [Arquitectura](arquitectura.md) | Dibujar dónde se ejecuta cada parte y cómo se comunica. |
| 3 | [Recorrido del código](recorrido-del-codigo.md) | Seguir una acción desde la web hasta SQLite y de vuelta, con puntos de interrupción. |
| 4 | [API y mensajes](api.md) | Encontrar una ruta, su contrato y quién puede invocarla. |
| 5 | [Datos, concurrencia y paralelismo](datos-y-concurrencia.md) | Identificar recursos compartidos, transacciones, BFS y trabajo paralelo. |
| 6 | [Clientes y flota](clientes-y-flota.md) | Explicar quién mueve un robot y qué ocurre al desconectar o reiniciar. |
| 7 | [Interfaz web](interfaz.md) | Localizar el editor, los minimapas, el refresco, los avisos y los temas. |
| 8 | [Defensa y ejercicios](defensa.md) | Demostrar una afirmación con código y una prueba, y reconocer los límites. |

Cada recorrido enlaza archivos reales. Los nombres de métodos son mejores puntos de búsqueda que números de línea que cambiarán en la próxima entrega. Cuando un profesor señale un bloque desconocido, aplica el procedimiento de [lectura de código](defensa.md#explicar-un-bloque-que-no-habías-preparado).

## Uso y colaboración

- [Puesta en marcha](ejecucion.md): Visual Studio, perfiles, escenario de exposición y problemas habituales.
- [Acceso y roles](acceso-y-roles.md): permisos, cuentas de ejemplo y funcionamiento de la autenticación.
- [Red local](red-local.md): nombres, certificados y acceso desde otro dispositivo.
- [Comandos](comandos.md): **único documento con instrucciones de terminal**, incluidas compilación, ejecución, pruebas, usuarios y Git.
- [Flujo de trabajo](flujo-de-trabajo.md), [criterios de código](criterios-de-codigo.md) e [identidad visual](identidad-visual.md).

## Cómo usar los modelos

Distinguimos tres cosas: el **dominio** habla de almacenes y tareas; los **casos de uso** describen lo que una persona o cliente consigue; el **diseño** explica qué componentes lo realizan. Una tabla de SQLite no sustituye al modelo del dominio y una lista de botones no sustituye a los casos de uso.

Tomamos esa organización del [temario de Ingeniería del Software](https://github.com/mmasias/idsw1) y del [caso práctico pySigHor/RUP](https://github.com/mmasias/pySigHor/tree/main/RUP). Es una adaptación para explicar Switchyard, no una afirmación de haber seguido todas las fases de RUP ni una aprobación del profesor. Los diagramas son Mermaid, editables en estos mismos documentos y visibles en GitHub.

La base de esta reorganización es `develop` en `50e19e8`, con el ciclo de vida de robots de la issue #64 integrado. Las futuras entregas deben actualizar la guía correspondiente y sus pruebas, en lugar de crear otra explicación paralela de la misma funcionalidad.
