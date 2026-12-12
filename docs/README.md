<p align="center">
  <img src="assets/headers/overview.svg" alt="Switchyard · Guía del proyecto" width="100%">
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="36"></a>
  <img src="assets/nav/guide.svg" alt="Guía" height="36">
  <a href="ejecucion.md"><img src="assets/nav/start.svg" alt="Primera entrega" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

# Guía de Switchyard

Imagina que acaba de llegar una caja a **Recepción**. Hay que llevarla a **Expedición** y tres robots esperan en sus puntos de carga. ¿Cuál irá a buscarla? ¿Qué hará si encuentra un pasillo ocupado?

![Panel de Actividad con los tres robots del almacén de ejemplo y la ruta de una tarea en curso.](assets/warehouse-activity.png)

La flecha señala el objetivo actual. Primero apunta a la recogida. Cuando el robot llega, cambia a la entrega. Cada vez que el cliente pide avanzar, el servidor comprueba qué celdas siguen libres.

## Para empezar

1. **[Haz una entrega](ejecucion.md)** con el almacén de ejemplo. Solo necesitas .NET 10 y un navegador.
2. **[Explora el panel](interfaz.md)** para distinguir el plano que puedes editar del que muestra el movimiento.
3. **[Organiza el almacén](dominio-y-casos-de-uso.md)** y descubre qué ocurre si dos personas intentan cambiar la misma tarea.

## Para entender una entrega

| Pregunta | Dónde encontrar la respuesta |
| --- | --- |
| ¿Qué puede hacer cada persona? | [Cuentas, roles y permisos](acceso-y-roles.md) |
| ¿Quién pone en marcha al robot y cómo se recupera una tarea? | [Clientes y flota](clientes-y-flota.md) |
| Si cierro la pestaña, ¿qué sigue funcionando? | [Procesos y arquitectura](arquitectura.md) |
| ¿Qué mensajes envían el navegador y el robot? | [API y ejemplos con Swagger](api.md) |
| ¿Cómo se evita que dos robots ocupen la misma celda? | [Datos, rutas y concurrencia](datos-y-concurrencia.md) |
| ¿Qué significan las siglas y los nombres del código? | [Glosario](glosario.md) |

## Para trabajar en el proyecto

- **Instalación.** [Comandos](comandos.md) y [acceso desde otro dispositivo](red-local.md).
- **Desarrollo.** [Sigue una acción por el código](recorrido-del-codigo.md) y [comprueba su resultado](pruebas.md).
- **Colaboración.** [Flujo de trabajo](flujo-de-trabajo.md), [criterios de código](criterios-de-codigo.md) e [identidad visual](identidad-visual.md).

## Hasta dónde llega la simulación

Una celda representa un metro cuadrado. El sistema guarda posiciones, tareas y entregas. No lleva el inventario de las cajas ni calcula el porcentaje de batería. Si dos robots se cierran el paso, pueden quedarse esperando. Las rutas del mapa ayudan a prever el movimiento, pero no reservan los pasillos.

---

<p align="center">
  <a href="interfaz.md"><img src="assets/nav/panel.svg" alt="Panel web" height="36"></a>
  <a href="arquitectura.md"><img src="assets/nav/architecture.svg" alt="Arquitectura" height="36"></a>
  <a href="comandos.md"><img src="assets/nav/terminal.svg" alt="Comandos" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
