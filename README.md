<p align="center">
  <img src="docs/assets/switchyard-banner.svg" alt="Switchyard. Cada robot, a su destino. Una flota, en sintonía." width="100%">
</p>

**Switchyard coordina robots independientes en un almacén simulado.** Cada robot es un proceso .NET que pide trabajo y solicita movimientos a una API REST. El servidor decide qué puede hacer y SQLite conserva lo que ocurre.

Es nuestro proyecto de Sistemas Distribuidos y Programación en Paralelo. Lo desarrollamos Marcos y Carlos con una idea sencilla: construir algo que funcione, entenderlo y poder explicar sus decisiones con el código delante.

## Qué puedes hacer

- Crear almacenes y dibujar estanterías, bahías y puntos de carga sobre una cuadrícula de metros.
- Registrar robots con nombre propio, colocarlos y gestionar sus clientes locales o externos.
- Crear tareas eligiendo recogida y entrega en el plano; asignarlas manualmente o dejar el reparto al servidor.
- Ver movimientos, rutas previstas y avisos, y consultar las entregas terminadas.
- Trabajar como administrador, gestor de determinados almacenes o empleado.
- Acceder desde otros dispositivos mediante HTTPS, después de preparar la confianza del certificado.

![Vista operativa del almacén de Switchyard.](docs/assets/warehouse-activity.png)

*Actividad es de consulta. El editor está en Diseño; las entregas terminadas, en Historial. La interfaz tiene modos claro y oscuro.*

## Cómo funciona

```mermaid
flowchart LR
    Persona["Persona · navegador"] <-->|"HTTP local / HTTPS en red"| API["API ASP.NET Core"]
    R1["Cliente robot .NET · proceso 1"] <-->|"REST y JSON"| API
    R2["Cliente robot .NET · proceso 2"] <-->|"REST y JSON"| API
    API <--> DB[("SQLite · estado persistente")]
```

La web muestra y solicita acciones; el movimiento lo pide cada cliente robot. La API calcula un paso y lo confirma junto con el estado de la tarea. Las rutas que dibuja el mapa son previsiones y pueden calcularse en paralelo: **no son reservas de espacio**.

La aplicación usa .NET 10, ASP.NET Core, SQLite y HTML/CSS/JavaScript. No necesita robots físicos ni un servidor aparte para la web.

## Empezar y entender el proyecto

| Quiero… | Empieza aquí |
| --- | --- |
| Abrirlo en Visual Studio o preparar la exposición | [Puesta en marcha](docs/ejecucion.md) |
| Ver y probar los GET, POST, PUT y DELETE con Swagger | [Práctica de API desde el navegador](docs/api.md#swagger-y-una-práctica-sin-terminal) |
| Encontrar los comandos de terminal | [Comandos](docs/comandos.md) |
| Entenderlo desde cero | [Guía del proyecto](docs/README.md) |
| Seguir un registro con puntos de interrupción | [Recorrido del código](docs/recorrido-del-codigo.md#registrar-un-robot) |
| Prepararme para las preguntas del profesor | [Defensa y ejercicios](docs/defensa.md) |
| Conocer las cuentas y permisos | [Acceso y roles](docs/acceso-y-roles.md) |
| Entrar desde un segundo equipo o teléfono | [Red local](docs/red-local.md) |

El perfil **Switchyard.Api** trabaja con tus datos. **Switchyard.Demo** prepara un almacén y tres robots en una base separada. La demostración es opcional: usa las mismas funciones que cualquier otro almacén y no restablece los cambios al reiniciar.

## Alcance real

Ya hay exclusión sobre escrituras y ocupación de celdas, detección de ausencia y reanudación del trabajo del mismo robot. Siguen pendientes las reservas temporales, la resolución de interbloqueos, la reasignación tras fallos y la alta disponibilidad del servidor. Tampoco se modelan existencias de mercancía ni una batería porcentual. Es una simulación funcional, no un controlador certificado de maquinaria.

Cada entrega se desarrolla en una rama con issue, commits referenciados y PR revisado por el compañero. [Así trabajamos](docs/flujo-de-trabajo.md).

La identidad de Switchyard —su desvío, la menta y los planos redondeados— se explica en [identidad visual](docs/identidad-visual.md). Puedes reutilizar el [isotipo](docs/assets/switchyard-avatar.png) en la presentación.
