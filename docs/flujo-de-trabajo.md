# Cómo trabajamos en Switchyard

Queremos que cualquiera pueda abrir el repositorio y entender qué estamos haciendo, quién se encarga y por qué se tomó cada decisión. Esta guía es el acuerdo de trabajo del equipo y el punto de partida para nuevos colaboradores y asistentes de IA.

El recorrido habitual será **issue → rama de tarea → PR → revisión → `develop` → PR de promoción → `main`**. También se aplica a documentación, correcciones y configuración del repositorio.

## Un equipo de dos

Cada tarea tendrá una persona responsable y la otra revisará el resultado. No fijamos que uno haga siempre el servidor y el otro la interfaz: ambos debemos entender la aplicación y poder defenderla delante del profesor.

| Integrante | Cuenta de GitHub | Papel en cada tarea |
| :--- | :--- | :--- |
| Marcos | [@mglezz](https://github.com/mglezz) | Responsable o revisor, según la issue. |
| Carlos | [@carlosvaldesbarquin](https://github.com/carlosvaldesbarquin) | Responsable o revisor, según la issue. |

El reparto real vive en las **issues**, no en esta tabla. Usamos el campo **Assignees** para indicar quién responde de la tarea. Ambas cuentas tienen acceso al repositorio. No asignamos trabajo al compañero sin haberlo acordado; la revisión se solicita en el PR.

## 1. Definir la tarea antes de empezar

Antes de cambiar archivos, buscamos si ya existe una issue que cubra el trabajo. Si no existe, la creamos con la plantilla de tarea o de error disponible en GitHub.

Una issue útil cuenta el problema, el resultado esperado, el alcance y cómo sabremos que está terminada. También indica responsable, revisor previsto y dependencias. Por ejemplo, «Registrar un robot a través de la API» es más fácil de implementar y revisar que «Hacer el backend».

Los criterios de aceptación deben poder comprobarse. «La API funciona bien» es demasiado ambiguo; «Un cliente .NET registra su identificador y el servidor lo conserva en la base de datos» describe un resultado concreto.

Para seguir el progreso usamos estas situaciones:

| Situación | Cómo se reconoce |
| :--- | :--- |
| Pendiente | Issue abierta con alcance definido. |
| En curso | Responsable asignado y rama enlazada en la descripción de la issue o mediante un PR en borrador. |
| En revisión | PR listo para revisar y revisión solicitada al compañero. |
| Bloqueada | La descripción de la issue explica el impedimento y qué hace falta para continuar. |
| Integrada | Cambio revisado en `develop`, criterios cumplidos e issue cerrada con enlace al PR. Puede no estar todavía en `main`. |
| Publicada en `main` | Una promoción revisada incorpora el cambio a la versión estable. |

No hace falta un tablero para empezar. Si más adelante usamos GitHub Projects o etiquetas, deberán reflejar estas mismas situaciones.

## 2. Trabajar en una rama por tarea

`develop` reúne las entregas revisadas que estamos preparando. `main` conserva la versión estable de la aplicación. El trabajo nuevo sale de `develop` actualizado, en una rama por tarea, y vuelve mediante PR. No desarrollamos directamente sobre ninguna de las dos ramas compartidas. Este acuerdo sustituye, desde el 27 de noviembre de 2026, al flujo inicial que trabajaba únicamente con `main`.

Nombramos las ramas así:

```text
<tipo>/<numero-de-issue>-<descripcion-breve>
```

Usamos minúsculas, palabras en inglés y guiones, sin espacios ni tildes. Ejemplos **ficticios**, que deben sustituirse por issues reales:

```text
feat/12-register-robots
fix/18-prevent-duplicate-reservations
docs/23-document-demo-setup
```

Con el árbol de trabajo limpio y la issue ya creada, el inicio sería:

```bash
git switch develop
git pull --ff-only origin develop
git switch -c feat/12-register-robots
```

Antes de cambiar de rama, revisamos `git status`. Si hay trabajo pendiente, lo conservamos y aclaramos a qué tarea pertenece; no lo borramos ni lo mezclamos con otra entrega. En una rama compartida, incorporamos los cambios de `origin/develop` mediante merge para evitar reescribir los commits del compañero. No hacemos force push sobre `main` ni sobre ramas compartidas.

## 3. Escribir commits que cuenten el cambio

Usamos [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/) y añadimos una regla propia: **cada commit de trabajo debe referenciar una issue real en el título**, con el sufijo `[refs #numero]`. Así la relación con la tarea se ve directamente en el historial, sin desplegar el mensaje. Una referencia únicamente en el cuerpo no cumple esta regla.

Los mensajes de commit y los títulos de PR van en inglés, con una descripción breve en imperativo. Las issues, las explicaciones de los PR y la documentación van en español. Así mantenemos un historial consistente y una conversación cómoda para el equipo.

```text
feat(api): register robots with persistent identifiers [refs #12]

Store robot registrations so clients can reconnect with the same identity.

```

Si un cambio está relacionado con varias issues, indicamos sus números en el mismo sufijo, por ejemplo `[refs #12, #18]`. Los números de los ejemplos deben sustituirse por issues reales.

| Tipo | Cuándo usarlo |
| :--- | :--- |
| `feat` | Añadir una capacidad nueva. |
| `fix` | Corregir un fallo. |
| `docs` | Cambiar documentación o recursos explicativos. |
| `refactor` | Reorganizar código sin cambiar su comportamiento. |
| `test` | Añadir o ajustar pruebas. |
| `perf` | Mejorar el rendimiento. |
| `build` | Cambiar compilación o dependencias. |
| `ci` | Cambiar automatizaciones de integración. |
| `chore` | Mantenimiento que no encaje en los tipos anteriores. |

El ámbito entre paréntesis identifica la parte afectada, por ejemplo `api`, `robot`, `simulation`, `db` o `repo`. Un cambio incompatible usa `!` y un pie `BREAKING CHANGE:` que explique qué deben adaptar sus consumidores.

Cada commit debe agrupar un cambio que tenga sentido por sí mismo. Evitamos mensajes como `cambios`, `fix stuff` o `final final`, y no mezclamos una funcionalidad con una limpieza ajena a la tarea. Tampoco añadimos contraseñas, tokens, archivos locales de configuración privada ni resultados de compilación.

Antes de confirmar, revisamos lo que vamos a incluir:

```bash
git diff
git add ruta/al/archivo
git diff --cached
git diff --cached --check
git commit -m "feat(api): register robots with persistent identifiers [refs #12]"
```

Las rutas y el número de estos ejemplos son orientativos. Seleccionamos los archivos de nuestra tarea; no incorporamos cambios del compañero por accidente. Conservamos la autoría real configurada en Git y no atribuimos revisiones ni contribuciones a personas que no las hayan realizado.

## 4. Abrir un pull request por entrega

Publicamos la rama y abrimos un PR hacia `develop`. Si la implementación sigue en marcha, lo abrimos en borrador. Cada PR debe cubrir una tarea acotada; si una issue resulta demasiado grande, la dividimos en tareas menores enlazadas.

```bash
git push -u origin feat/12-register-robots
```

El título sigue el formato de los commits, incluido el sufijo `[refs #numero]` con la issue de trabajo. El número de un PR no sustituye a la referencia a su issue. La descripción usa la plantilla del repositorio para explicar qué cambia, cómo se comprobó y qué limitaciones quedan. Los cambios visuales incluyen una captura o ilustración cuando ayude a revisarlos.

En los PR de tareas usamos `Refs: #12` con el número real. Al integrar en `develop`, comprobamos los criterios y cerramos la issue manualmente, enlazando el PR y aclarando que el cambio está en `develop`. No confiamos en `Closes` para ese cierre: GitHub vincula las palabras de cierre a la rama predeterminada, que en este repositorio sigue siendo `main`.

El PR de promoción a `main` enumera las issues y entregas que publica. Puede usar `Closes #numero` para una issue aún abierta que se complete con esa promoción. No cerramos tareas por publicar una rama ni simulamos que integrar en `develop` equivale a publicar en `main`. [Referencia de GitHub](https://docs.github.com/en/issues/tracking-your-work-with-issues/using-issues/linking-a-pull-request-to-an-issue).

### Cuando una entrega depende de otra

Si el requisito está listo pero espera revisión, podemos crear la siguiente rama desde él y abrir el segundo PR hacia esa rama. Así se revisa solo su cambio adicional. Indicamos el PR del que depende en ambas descripciones. La CI comprueba todos los PR, también estos.

No integramos el segundo PR en la rama del primero. Tras integrar el requisito en `develop`, incorporamos `origin/develop` a la rama dependiente mediante merge, cambiamos la base del segundo PR a `develop` y revisamos de nuevo diff y checks. Si la primera rama tiene un PR dependiente abierto, conservamos esa rama hasta cambiar la base. No hace falta reescribir commits publicados.

No dejamos números de ejemplo ni apartados vacíos en un PR listo para revisar. Solicitamos la revisión del compañero y esperamos su aprobación antes de integrar. Una revisión automática o de IA puede ayudar, pero no sustituye esa revisión humana.

## 5. Revisar e integrar

Quien revisa comprueba el comportamiento y sus límites, además de leer el código. Prestará especial atención a solicitudes simultáneas, persistencia y desconexiones cuando el cambio afecte a esos aspectos.

Para considerar una entrega terminada:

- Cumple los criterios de aceptación de la issue.
- Se han ejecutado las comprobaciones apropiadas y se indica su resultado real en el PR.
- La documentación explica los cambios de uso o de arquitectura relevantes.
- No contiene secretos, archivos generados innecesarios ni cambios ajenos.
- El compañero ha aprobado la versión vigente y se han resuelto sus observaciones.
- Los controles automatizados exigidos pasan, cuando existan.

Si se modifica el comportamiento después de una aprobación, se solicita una nueva revisión. Para una rama de tarea independiente, la integración habitual en `develop` será **Squash and merge**: un commit por PR. Si otra rama depende de sus commits, preferimos un merge que conserve esos commits para facilitar la continuación. Antes de confirmar el squash, revisamos que su título conserve `[refs #numero]` con la issue de trabajo. Si se acuerda una integración mediante merge, su commit también debe incluir ese sufijo en el título.

Después de integrar en `develop`, cerramos la issue con el estado y enlace correspondientes, actualizamos nuestra copia local y eliminamos la rama de tarea cuando no tenga PR dependientes. Conservamos `develop` y `main`.

### Promocionar una versión estable

Cuando el conjunto de entregas esté probado, abrimos un PR de `develop` a `main`, con las issues incluidas, los comandos de demo y los resultados reales. Requiere revisión humana y checks correctos sobre la versión que se va a integrar. Usamos un merge que conserve la historia compartida y añadimos las referencias de las issues al título. No promovemos automáticamente cada cambio ni borramos `develop` después de hacerlo.

## Validar sin inventar resultados

Las comprobaciones dependen del cambio. En documentación revisamos enlaces, ejemplos y gráficos. Para el código actual ejecutamos:

```bash
dotnet build Switchyard.sln --configuration Release
dotnet test Switchyard.sln --configuration Release --no-build
dotnet format Switchyard.sln --verify-no-changes --no-restore
```

El [workflow de .NET](../.github/workflows/dotnet.yml) repite compilación, pruebas y formato en Linux y Windows en todos los PR y al actualizar `develop` o `main`. Revisamos sus resultados antes de integrar. Los cambios en API o persistencia necesitan comprobar la integración; los de coordinación, los conflictos entre clientes. La [guía de ejecución](ejecucion.md) permite repetir la demo con procesos independientes.

No escribimos «tests OK» si no se han ejecutado. Si algo no puede verificarse, indicamos qué falta y por qué. Las decisiones importantes de arquitectura se recogen en `docs/`, con su motivo y sus consecuencias, para que no dependan de recordar una conversación.

## Contexto para asistentes de IA

[AGENTS.md](../AGENTS.md) contiene las instrucciones de entrada para trabajar en este repositorio. Una IA debe leer esta guía, revisar el estado local y consultar la issue antes de empezar; respetar el alcance y la autoría; y dejar un resumen de lo cambiado, lo verificado y lo pendiente.

La persona responsable sigue siendo responsable del resultado. Antes de integrar código generado, debemos poder explicar qué hace y por qué está ahí. Si falta contexto, se registra la duda y se evita presentar suposiciones como decisiones del equipo.

## Qué está preparado y qué queda por configurar

El repositorio incluye esta guía, `AGENTS.md`, plantillas de issues y PR, y un workflow de compilación, pruebas y formato. **Estos archivos orientan y comprueban el trabajo; por sí solos no bloquean pushes ni obligan a revisar.**

Queda pendiente verificar o configurar en GitHub la protección de `develop` y `main`: PR obligatorio, al menos una aprobación del compañero, resolución de conversaciones y revisión renovada tras cambios. Los checks de Linux y Windows deben seleccionarse como obligatorios en esa configuración para impedir integrar con fallos. No damos por activada ninguna de estas protecciones solo por incluir el workflow. [Referencia sobre ramas protegidas](https://docs.github.com/en/repositories/configuring-branches-and-merges-in-your-repository/managing-protected-branches/about-protected-branches).

### Excepción de la entrega inicial

El 25 de noviembre de 2026, el propietario autorizó expresamente subir la documentación inicial directamente a `main`, sin PR. El trabajo se sigue en la [issue #1](https://github.com/mglezz/switchyard/issues/1) y sus commits deben referenciarla. Esta excepción solo cubre esa entrega; no autoriza futuros cambios directos en `main`.

### Corrección puntual de los títulos publicados

Ese mismo día, el propietario pidió que las referencias aparecieran en los títulos y que se corrigieran los commits existentes. Se actualizaron los mensajes de las entregas #1 y #2 y del commit de integración del PR #3. Se conservaron los árboles de archivos, la autoría y la estructura de padres, con una copia local del historial anterior y una publicación condicionada a que las ramas remotas no hubieran avanzado.

Cambiar el mensaje cambia el identificador del commit; una firma criptográfica del commit anterior no se puede trasladar al nuevo. Las copias locales basadas en el historial anterior deben sincronizarse con cuidado, conservando antes cualquier trabajo pendiente. Esta excepción no cambia la regla habitual de evitar reescrituras en `main` o ramas compartidas. La actualización de esta guía se sigue en la [issue #4](https://github.com/switchyard-project/switchyard/issues/4).
