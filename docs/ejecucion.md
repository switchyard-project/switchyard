<p align="center">
  <img src="assets/headers/overview.svg" alt="Switchyard · Guía de Switchyard" width="100%">
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="36"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="36"></a>
  <img src="assets/nav/start.svg" alt="Primera entrega" height="36">
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

# Tu primera entrega

Vas a llevar una carga de **Recepción** a **Expedición**. El almacén de ejemplo ya tiene estanterías, tres puntos de carga y tres robots. Puedes seguir el recorrido desde el navegador.

## Abre el almacén

Necesitas el **SDK de .NET 10** y un navegador. La aplicación incluye el panel y la base de datos. Elige cómo arrancarla.

- **Desde la terminal**, sigue [compilar y arrancar](comandos.md#compilar-y-arrancar) y elige el perfil `Switchyard.Demo`.
- **Desde Visual Studio**, abre `Switchyard.sln`, establece `Switchyard.Api` como proyecto de inicio y compila la solución. Elige el perfil `Switchyard.Demo` e inicia con Ctrl+F5. Usa F5 si quieres depurar.

Abre [el panel local](http://localhost:5080), entra con la [cuenta de gestor de ejemplo](acceso-y-roles.md#cuentas-de-demostración) y pulsa **Abrir almacén**. En **Actividad** espera a que aparezcan los tres robots conectados.

> El perfil de ejemplo conserva tus cambios. Si alguien ya ha movido las zonas o desconectado un robot, comprueba el plano antes de seguir. Puedes usar [otra base de datos](comandos.md#compilar-y-arrancar) para empezar de cero sin perder nada.

## Crea una tarea

En **Tareas**, pulsa cada punto para abrir el plano. Las filas se cuentan de arriba abajo y las columnas de izquierda a derecha. Ambas empiezan en 1.

| Punto | Zona | Fila | Columna |
| --- | --- | ---: | ---: |
| Recogida | Recepción | 1 | 6 |
| Entrega | Expedición | 11 | 6 |

<p align="center">
  <img src="assets/transport-order.png" alt="Formulario de Tareas con Recepción (1, 6), Expedición (11, 6) y asignación automática." width="278">
</p>

Deja **Asignación automática** y pulsa **Crear tarea** una sola vez. Si el panel tarda en responder, actualiza la lista antes de volver a crearla.

## Sigue el recorrido

Vuelve a **Actividad**. En un plano recién preparado, Atlas está a cinco pasos de la recogida y Boreal a seis. Si los tres están libres y conectados, Atlas es el más cercano. Puede recibir la tarea aunque otro robot haya preguntado primero por trabajo.

[**Ver el recorrido en el mapa**](README.md) · [Cómo se elige el camino](datos-y-concurrencia.md#bfs-cómo-encuentra-el-camino)

1. Pulsa **Atlas** para ver su posición y su objetivo. La flecha apunta primero a Recepción.
2. Una vez recogida la carga, el objetivo pasa a Expedición. El servidor comprueba cada paso por si cambia el camino.
3. Al completar la entrega, abre **Historial**. Si el robot queda libre, puede volver a un punto de carga.

![Historial de la entrega de Recepción a Expedición con el robot y la hora de finalización.](assets/delivery-history.png)

## Dos perfiles, las mismas funciones

| Perfil | Datos y comportamiento inicial |
| --- | --- |
| Switchyard.Api | Base habitual `data/switchyard.db`, sin ejemplos ni robots lanzados por defecto. Necesita [configurar el primer administrador](comandos.md#primer-administrador) si no hay usuarios. |
| Switchyard.Demo | Base `data/demo.db`, preparación opcional de almacén y cuentas de ejemplo, y arranque local activado expresamente. |

Ambos ofrecen HTTP local en 5080 y HTTPS en todas las interfaces IPv4 en 7080. Para otro dispositivo hay que preparar la [red y confianza del certificado](red-local.md). Para usar ambos perfiles a la vez, asigna puertos distintos a uno de ellos.

La base relativa se resuelve desde el directorio de contenido del servidor; al iniciar el proyecto API de la forma habitual queda bajo `src/Switchyard.Api/data`. Si publicas o ejecutas desde otro contexto, comprueba esa raíz. No confundas una base distinta con pérdida de datos.

## Configuración que conviene conocer

| Clave | Qué decide |
| --- | --- |
| `Database:Path` | Archivo persistente. Cambiarlo elige otra base, no mueve la anterior. |
| `Bootstrap:AdminEmail` / `Bootstrap:AdminPassword` | Primera cuenta, solo si aún no hay usuarios. Una configuración parcial o inválida falla con explicación. |
| `Demo:Enabled` | Preparar ejemplos una vez, solo en Development. |
| `LocalRobots:AutoStart` | Intentar iniciar los locales habilitados al arrancar en Development. Independiente de los ejemplos. |
| `Kestrel:Certificates:Default:Path` / `Password` | Certificado propio, si el entorno necesita uno distinto al de desarrollo. |

Las variables de entorno equivalentes, los secretos de desarrollo y las variantes de arranque están en [comandos](comandos.md). No hay credenciales de empresa en los perfiles compartidos.

## Qué se conserva al actualizar

Almacenes, zonas, robots, tareas, cuentas y eventos permanecen en SQLite. El inicializador migra sin vaciar los datos y la preparación de ejemplos respeta el marcador anterior. Una base antigua puede contener ejemplos aunque el perfil normal ya no los prepare; desactivar la demo no los elimina.

Los registros anteriores a los almacenes se vinculan al almacén de respaldo 1; una base nueva no lo crea implícitamente. Los robots anteriores al tipo de cliente se consideran externos para no apropiarse de procesos de otros equipos. Si quieres gestionarlos localmente, prepáralos desde sus fichas. El arranque conjunto solo toma locales habilitados y no deshace paradas voluntarias.

## Si algo no sale como esperabas

| Síntoma | Qué comprobar |
| --- | --- |
| No abre la página | API iniciada, puerto y dirección correctos, certificado disponible y ausencia de otra instancia ocupando el puerto. |
| No hay almacenes | Puede ser una instalación normal nueva. Entrar como administrador y crear el primero, o elegir la base de ejemplos. |
| No entra una cuenta de demo | Perfil, base, entorno y si la cuenta fue editada o desactivada. Reiniciar no restablece contraseñas. |
| Conectar no está disponible | Permiso, Development, cliente compilado y dirección interna utilizable. Un externo conectado se gestiona primero en su equipo o revocando su acceso. |
| Falta carga inicial | La primera preparación local necesita una zona de carga; las reanudaciones locales conservan su posición. |
| Hay tarea pero no movimiento | Cliente vivo, asignación, modo, posición y camino libre. Una tarea asignada espera a su robot. |
| Sale 401 / 403 | Identidad inválida / falta de permiso. Una credencial revocada no se arregla refrescando el mapa. |
| La depuración parece bloquear todo | Una pausa dentro de una transacción retiene el escritor; otros clientes pueden agotar su espera. |
| Una lista muestra datos viejos | Mensaje de conexión, pestaña visible y respuesta HTTP. La web conserva el último resultado cuando falla una consulta. |
| Falla desde otro dispositivo | Nombre del certificado, confianza del dispositivo, HTTPS, DNS y cortafuegos de la LAN. [Guía de red](red-local.md). |

**Siguiente paso** · [Explora Diseño, Actividad y los minimapas](interfaz.md)

---

<p align="center">
  <a href="interfaz.md"><img src="assets/nav/panel.svg" alt="Panel web" height="36"></a>
  <a href="arquitectura.md"><img src="assets/nav/architecture.svg" alt="Arquitectura" height="36"></a>
  <a href="comandos.md"><img src="assets/nav/terminal.svg" alt="Comandos" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
