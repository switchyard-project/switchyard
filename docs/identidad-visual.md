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

# Identidad visual

Switchyard toma su nombre de un patio ferroviario: un lugar donde se organizan recorridos, cambios de vía y esperas. La identidad traslada esa idea a un almacén de robots.

![Switchyard · Cada robot, a su destino.](assets/switchyard-banner.svg)

## Símbolo y estilo

El símbolo es un desvío con tres terminales, dibujado con líneas redondeadas. Los gráficos utilizan cuadrículas, recorridos y etiquetas breves, como un plano de circulación.

La voz del proyecto debe ser directa y cercana. Explicaremos primero qué sucede en el almacén y después cómo lo resuelve el código. Las capacidades previstas siempre se distinguirán de las implementadas.

## Navegación de la guía

La portada utiliza el mismo símbolo, el nombre en minúsculas y el lema breve que aparecen en la barra superior del panel. En las páginas interiores, la ruta y el símbolo de Switchyard se mantienen en la cabecera. El color del icono identifica la sección. El texto de cada enlace indica adónde lleva.

| Sección | Color | Ejemplo |
| --- | --- | --- |
| El almacén | Menta | [![Robots](assets/nav/robots.svg)](clientes-y-flota.md) |
| El sistema | Azul | [![Arquitectura](assets/nav/architecture.svg)](arquitectura.md) |
| El proyecto | Ámbar | [![Pruebas](assets/nav/tests.svg)](pruebas.md) |

Para añadir una guía, elige una [cabecera](assets/headers) y un [botón de navegación](assets/nav). Los iconos se dibujan en una cuadrícula de 24 × 24 con trazos de puntas redondeadas. Cada botón incluye el texto dentro del SVG y repite su nombre en el atributo `alt` de la imagen. Así se puede identificar el destino aunque no se cargue la imagen.

## Isotipo listo para usar

<p align="center">
  <img src="assets/switchyard-avatar.png" alt="Isotipo de Switchyard: un desvío de tres terminales en color noche sobre fondo menta." width="240">
</p>

El isotipo es el símbolo de la marca sin el nombre. Mantiene el desvío de la cabecera, con proporciones adaptadas para que se reconozca como imagen pequeña. Los tres terminales representan distintos destinos conectados por una ruta común.

| Archivo | Para qué usarlo |
| :--- | :--- |
| [Avatar en PNG](assets/switchyard-avatar.png) | Imagen de perfil o icono. Cuadrado de 1024 × 1024 píxeles con fondo menta. |
| [Símbolo transparente en PNG](assets/switchyard-symbol.png) | Documentos con fondo claro. 1024 × 1024 píxeles. |
| [Avatar en SVG](assets/switchyard-avatar.svg) | Original vectorial con fondo, escalable y editable. |
| [Símbolo transparente en SVG](assets/switchyard-symbol.svg) | Original vectorial sin fondo, escalable y editable. |

El avatar tiene margen suficiente para que una plataforma lo recorte en círculo sin cortar el símbolo. Mantén la proporción cuadrada, no lo estires ni añadas texto dentro del icono. La versión transparente usa color noche: colócala sobre superficies claras.

La regeneración opcional de PNG se explica en [comandos](comandos.md#recursos-visuales). Los originales SVG se conservan.

## Paleta

![Paleta de colores de Switchyard](assets/switchyard-palette.svg)

| Color | Hexadecimal | Uso |
| :--- | :--- | :--- |
| Noche | `#101820` | Fondo principal y texto sobre superficies claras. |
| Papel | `#F4F7FB` | Texto principal sobre oscuro y superficies claras. |
| Menta | `#63E6BE` | Identidad, rutas previstas y actividad. |
| Ámbar | `#FFBF69` | Esperas y situaciones que requieren atención. |
| Azul | `#7CB8FF` | Información del sistema y rutas secundarias. |

Para etiquetas sobre menta, ámbar o azul, usaremos texto noche. Los estados deben incluir también palabras o símbolos: una espera tiene que entenderse aunque no se distingan los colores. El panel aplica esta paleta y se ha revisado visualmente y con comprobaciones de contraste mediante axe; el [documento de interfaz](interfaz.md) recoge el alcance de esa revisión. Los componentes nuevos necesitarán sus propias comprobaciones.

Los SVG usan una pila de fuentes de sistema (`Segoe UI`, Arial y sans-serif), sin descargas externas. Las cifras y códigos usan monospace.

## Recursos incluidos

- [Cabecera](assets/switchyard-banner.svg): presentación de la marca y símbolo.
- [Almacén conceptual](assets/warehouse-concept.svg): ejemplo ilustrado de rutas y una espera; no es una captura ni una validación de algoritmos.
- [Paleta](assets/switchyard-palette.svg): colores con sus nombres y valores.

Los originales son gráficos vectoriales editables; el isotipo incluye además las exportaciones PNG descritas arriba. Mantendremos los textos alternativos al insertarlos en documentos y evitaremos añadir dependencias externas para mostrar la identidad.

## Modos de color del panel

Las páginas usan una paleta semántica compartida en `theme.css`. El modo claro combina superficies blancas con texto oscuro; el oscuro usa fondos azul noche y texto claro. Los controles, las fichas, el plano y los mensajes consumen las mismas variables por función. Los tipos de zona mantienen azul, ámbar y menta con nombre y símbolo, sin depender solo del color. La [guía de interfaz](interfaz.md#temas-y-accesibilidad) explica la preferencia y sus pruebas.

---

<p align="center">
  <a href="comandos.md"><img src="assets/nav/terminal.svg" alt="Comandos" height="36"></a>
  <a href="pruebas.md"><img src="assets/nav/tests.svg" alt="Pruebas" height="36"></a>
  <a href="criterios-de-codigo.md"><img src="assets/nav/standards.svg" alt="Criterios" height="36"></a>
  <a href="flujo-de-trabajo.md"><img src="assets/nav/team.svg" alt="Colaboración" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
