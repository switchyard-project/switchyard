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

# Cómo trabajamos

Cada cambio empieza con una *issue* que describe el problema. Una rama separa el trabajo en curso y un *pull request* (PR) permite revisar el cambio antes de integrarlo.

```mermaid
flowchart LR
  I["Issue"] --> R["Rama de tarea"] --> P["PR y revisión"] --> D["develop"] -->|Otro PR revisado| M["main"]
    classDef mint fill:#63E6BE,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef blue fill:#7CB8FF,color:#101820,stroke:#38505D,stroke-width:1.5px
    classDef amber fill:#FFBF69,color:#101820,stroke:#38505D,stroke-width:1.5px
    class D,M mint
    class I,R blue
    class P amber
```

El historial sirve para saber qué se hizo y por qué; la documentación explica cómo funciona la versión actual. Los comandos están en [comandos](comandos.md#trabajo-con-git).

## Responsables

| Persona | Cuenta | Acuerdo |
| --- | --- | --- |
| Marcos | [mglezz](https://github.com/mglezz) | Responsable o revisor según la entrega. |
| Carlos | [carlosvaldesbarquin](https://github.com/carlosvaldesbarquin) | Responsable o revisor según la entrega. |

La issue lleva el responsable real. No se asigna trabajo al compañero sin acordarlo y la aprobación del PR corresponde al compañero que revisa el cambio.

## Una entrega revisable

1. Consultar el estado de la copia local y conservar cambios ajenos.
2. Buscar o crear una issue concreta: problema, resultado esperado, alcance y criterios comprobables.
3. Crear una rama desde develop actualizado. Su nombre tiene tipo, issue y descripción breve en inglés, por ejemplo `docs/86-visual-project-guide`.
4. Hacer cambios coherentes, comprobarlos y revisar el diff.
5. Publicar commits y PR hacia develop usando la plantilla del repositorio. Solicitar revisión del compañero y resolver sus observaciones.
6. Integrar solo con revisión humana y autorización. Tras validar en develop, cerrar la issue indicando que aún no está publicada en main.
7. Promocionar a main mediante otro PR revisado; después retirar ramas de tarea que no tengan dependencias.

No se hace force push sobre ramas compartidas ni se borran datos o trabajo ajeno. Las excepciones de las primeras entregas fueron históricas; no autorizan saltarse el flujo actual.

## Títulos y referencias

Usamos Conventional Commits en inglés y referencia real a la issue **en el título**, al final. Las explicaciones del PR van en español. Ejemplo de esta tarea:

> docs(project): guide readers through a simulated delivery [refs #86]

El tipo expresa intención: feat añade capacidad, fix corrige, docs documenta, test prueba, refactor reorganiza sin cambiar comportamiento. El ámbito indica el componente. Los cambios incompatibles usan el marcador de Conventional Commits y explican su migración.

En un PR de tarea hacia develop se usa `Refs: #86` para esta issue; en otras entregas se sustituye por su número. Las palabras de cierre automático se reservan para promociones a la rama predeterminada cuando la issue todavía esté abierta. Publicar una rama no equivale a integrar ni publicar en main.

## Dependencias entre entregas

Si una tarea necesita otra todavía pendiente, puede partir de su rama y abrir el PR hacia ella, explicándolo. Cuando la primera se integre, se incorpora origin/develop mediante merge y se cambia la base del segundo PR a develop. Se revisan de nuevo diff y CI. No se integra una tarea dependiente dentro de la rama del requisito como atajo.

## Qué revisamos

- El comportamiento cumple lo acordado, incluidos errores y concurrencia relevantes.
- Quien revisa puede seguir los cambios y entender las decisiones.
- No hay secretos, archivos generados innecesarios ni trabajo sin relación.
- Las pruebas pertinentes pasan; los resultados no ejecutados se identifican como pendientes.
- La guía afectada describe el comportamiento final y los comandos están centralizados.
- Si cambió comportamiento tras una aprobación, se pide nueva revisión.

El [workflow](../.github/workflows/dotnet.yml) comprueba compilación, tests y formato en Linux/Windows y navegador en Linux. Una guía no activa por sí sola la protección de ramas: hay que comprobar su configuración en GitHub. No damos por existente una protección solo porque la recomendemos.

## Mantener la documentación

Actualizar la guía por tema en [el índice](README.md), no añadir otra crónica numerada que la contradiga. Un cambio relevante debe dejar claro qué hace, cómo seguirlo en código, qué prueba lo comprueba y qué queda fuera. La historia de decisiones anteriores permanece en Git y en las issues.

Para una entrega documental, comprobar enlaces, anclas, diagramas, nombres de métodos, rutas y coherencia de ejemplos. Para código, usar la compilación, formato y pruebas correspondientes. Las instrucciones operativas se encuentran en [comandos](comandos.md#comprobaciones).

---

<p align="center">
  <a href="comandos.md"><img src="assets/nav/terminal.svg" alt="Comandos" height="36"></a>
  <a href="pruebas.md"><img src="assets/nav/tests.svg" alt="Pruebas" height="36"></a>
  <a href="criterios-de-codigo.md"><img src="assets/nav/standards.svg" alt="Criterios" height="36"></a>
  <a href="identidad-visual.md"><img src="assets/nav/identity.svg" alt="Identidad" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
