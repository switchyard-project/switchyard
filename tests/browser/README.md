<p align="center">
  <img src="../../docs/assets/headers/project.svg" alt="Switchyard · El proyecto" width="100%">
</p>

<p align="center">
  <a href="../../README.md"><img src="../../docs/assets/nav/home.svg" alt="Inicio" height="36"></a>
  <a href="../../docs/README.md"><img src="../../docs/assets/nav/guide.svg" alt="Guía" height="36"></a>
  <a href="../../docs/pruebas.md"><img src="../../docs/assets/nav/tests.svg" alt="Pruebas" height="36"></a>
  <a href="../../docs/comandos.md"><img src="../../docs/assets/nav/terminal.svg" alt="Comandos" height="36"></a>
</p>

# Pruebas con un navegador real

La suite usa Chromium, Playwright y axe. Prepara una API y bases temporales, inicia clientes .NET para los escenarios que lo requieren y cierra sus procesos al terminar. No debe apuntar a la base de trabajo del equipo.

Los requisitos y comandos de instalación/ejecución están centralizados en [comandos](../../docs/comandos.md#comprobaciones). Node se necesita para estas pruebas de desarrollo, no para servir la aplicación.

[warehouse-editor.test.cjs](warehouse-editor.test.cjs) cubre arrastre en distintas direcciones, cancelación, teclado, foco durante refrescos, pantalla estrecha, temas, contraste, errores de red, conflictos al guardar, navegación, roles, tareas y avisos. Comprueba además el objetivo de las rutas al pasar de recogida a entrega, la ausencia de flechas en rutas bloqueadas, la correspondencia de colores, los nombres largos y el foco redondeado de los minimapas. También utiliza clientes .NET reales para asignación manual, movimiento, retorno a carga, parada/reinicio/reanudación y revocación externa.

También comprueba los diálogos de gestión, el alta con asignación directa mediante un solo POST y la selección por teclado y toque durante el refresco. La prueba del plano mide sus límites en 1366 × 768, 1440 × 900 y 1920 × 1080. Comprueba tanto la Fullscreen API como su alternativa modal y sigue una entrega hasta la fecha guardada en Historial.

La prueba de arranque prepara ejemplos sin procesos, conecta clientes y después reinicia con los ejemplos desactivados. Comprueba que se reanudan los locales habilitados y se respetan un suspendido y un externo. Para contar arranques se usa el registro de la API, ya que en Windows los procesos locales pueden tener una consola independiente. La comunicación se verifica por separado en el panel.

En Windows la suite detiene el árbol de procesos de cada API temporal. Como ese cierre forzado impide guardar la desconexión, la prueba de reinicio espera a que caduque la última señal antes de reutilizar la base. En Linux se solicita el cierre normal de la API. El rechazo de HTTP remoto se comprueba sobre una interfaz real disponible; se omite esa prueba si el equipo no tiene ninguna.

Las pruebas del navegador se ejecutan en Linux en CI; las de .NET también en Windows. El análisis automático no sustituye una auditoría completa de accesibilidad ni una prueba con cada teléfono. Para relacionar pruebas y comportamiento, consulta [la guía de pruebas](../../docs/pruebas.md).

---

<p align="center">
  <a href="../../README.md"><img src="../../docs/assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="../../docs/README.md"><img src="../../docs/assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="../../docs/assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
