# Entrar en Switchyard y trabajar con cada rol

Al abrir Switchyard aparece el inicio de sesión. Cada persona ve los almacenes que le corresponden. Cambiar la dirección del navegador no concede permisos: la API vuelve a comprobarlos en cada operación.

## Probar los tres roles

Compila la solución e inicia el proyecto **Switchyard.Api** con el perfil opcional **Switchyard.Demo**. Usa `data/demo.db`, separada de la base habitual. La primera ejecución prepara un almacén con estanterías, bahías, cargadores y tres robots. Los clientes .NET arrancan como procesos independientes cuando la API está escuchando.

| Rol | Correo de demostración | Contraseña de demostración |
| --- | --- | --- |
| Administrador informático | `admin@switchyard.local` | `Demo.Admin-2026!` |
| Gestor de almacén | `gestor@switchyard.local` | `Demo.Gestor-2026!` |
| Empleado | `empleado@switchyard.local` | `Demo.Empleado-2026!` |

Estas cuentas son **datos públicos de la demo local**, no credenciales para un despliegue. Solo se crean con entorno `Development` y `Demo:Enabled=true`. Sus contraseñas no se sobrescriben al reiniciar. El gestor y el empleado quedan asignados al almacén de demostración; el administrador ve todos.

Entra con una cuenta, prueba sus opciones y pulsa **Salir** antes de cambiar de persona. Salir invalida todas las sesiones abiertas de esa cuenta, no solo la pestaña actual.

## Qué puede hacer cada persona

| Acción | Administrador | Gestor | Empleado |
| --- | --- | --- | --- |
| Consultar mapa, robots, tareas, historial y avisos | Todos los almacenes | Sus almacenes | Sus almacenes |
| Crear tareas | Sí | Sus almacenes | Sus almacenes |
| Editar o borrar una tarea todavía pendiente | Sí | Sus almacenes | No |
| Asignar tareas a robots | Sí | Sus almacenes | No |
| Cambiar modo manual/automático | Sí | Sus almacenes | No |
| Registrar/colocar robots y emitir sus credenciales | Sí | Sus almacenes | No |
| Conectar, desconectar, reiniciar locales o revocar acceso externo | Sí | Sus almacenes | No |
| Dibujar, editar o borrar zonas | Sí | Sus almacenes | No |
| Crear almacenes | Sí | No | No |
| Crear cuentas, cambiar permisos y desactivar usuarios | Sí | No | No |

Una tarea deja de ser editable al asignarse. Aunque el robot aún no haya dado su primer paso, ya puede haber recibido la orden. Las tareas completadas se consultan en **Historial**.

No añadimos un rol de «revisor»: la consulta ya está incluida en los roles existentes. Un robot tiene una credencial de máquina; no es un cuarto rol humano.

## Dar acceso a un compañero

1. Entra como administrador y abre **Usuarios**, en la cabecera.
2. Escribe nombre, correo y contraseña inicial de al menos 12 caracteres.
3. Elige el rol y marca uno o varios almacenes. Un gestor o empleado sin almacenes asignados no puede consultar ninguno. Un administrador tiene acceso global.
4. Guarda la cuenta. Usa **Editar permisos** para cambiar los almacenes o desactivarla; deja la contraseña vacía si quieres conservarla.

Cambiar el nombre, el rol o los almacenes conserva la sesión abierta. La API aplica los permisos en la siguiente petición y la web actualiza las opciones cada cinco segundos mientras está visible. Si se retira el acceso al almacén abierto, vuelve a la lista de almacenes. Cambiar la contraseña o desactivar la cuenta sí invalida las sesiones anteriores. No hay registro público, recuperación de contraseñas por correo ni invitaciones automáticas en esta entrega; el administrador puede establecer una contraseña nueva.

## Elegir cómo recibe trabajo un robot

En la ficha de cada robot, el administrador o gestor elige **manual** o **automático**; el cambio se guarda al seleccionarlo. En manual asigna una tarea desde **Tareas → Asignar una tarea**; en automático decide el servidor. El recorrido lo ejecuta el cliente .NET en ambos casos. Cambiar de modo conserva la tarea en curso y no requiere reiniciar el cliente.

El aviso de Tareas indica si no hay robots automáticos en comunicación. Puedes reservar una tarea a un manual desconectado, pero no se moverá hasta que su cliente vuelva a conectarse. El empleado consulta los modos y crea tareas; no puede cambiarlos ni asignar entregas. [Explicación técnica y demostración](funcionalidades/19-modos-de-robot.md).

## Conectar robots simulados desde la web

En Desarrollo, pulsa **Colocar en el plano** en la ficha, selecciona una estación de carga y pulsa **Conectar robot**. La API arranca su proceso .NET. **Conectar clientes locales** intenta iniciar los ya preparados como locales y habilitados; las fichas muestran cuáles comunican. Si alguno falla, los demás pueden haberse iniciado. Ambas opciones requieren ser administrador o gestor del almacén. Un robot colocado fuera del cargador no tiene carga inicial para este arranque. Una vez conectado puede salir a trabajar; no hay consumo porcentual simulado. Desde la misma ficha puedes **Desconectar robot** o **Reiniciar cliente**: se conservan posición y tarea, también fuera de carga. El arranque conjunto respeta las desconexiones voluntarias. Los registros antiguos se conservan como externos hasta que prepares individualmente su ejecución local. [Recorrido y límites](funcionalidades/25-red-y-ciclo-de-vida.md).

## Conectar un cliente externo

Puedes ejecutar el cliente en otra terminal o máquina, tanto para robots propios como para los de ejemplo:

1. Regístralo con un nombre, por ejemplo «Reparto norte», en **Robots**. El servidor genera su ID.
2. Colócalo en una celda libre.
3. Abre **Conectar cliente .NET → Generar credencial** en su ficha. Copia el ID y la credencial. Emitir otra invalida la anterior. Si hay un proceso local vivo, desconéctalo antes.
4. Configura la variable de entorno y arranca el cliente, sustituyendo los ejemplos por los valores de la ficha.

macOS/Linux:

```bash
export SWITCHYARD_ROBOT_TOKEN='CREDENCIAL_DE_LA_FICHA'
dotnet run --project src/Switchyard.Robot --configuration Release --no-build -- --auto ID_DEL_ROBOT http://localhost:5080
```

PowerShell:

```powershell
$env:SWITCHYARD_ROBOT_TOKEN = 'CREDENCIAL_DE_LA_FICHA'
dotnet run --project src/Switchyard.Robot --configuration Release --no-build -- --auto ID_DEL_ROBOT http://localhost:5080
```

Los comandos anteriores son para el equipo servidor. Desde otro equipo utiliza una URL HTTPS válida, por ejemplo `https://switchyard.dev.internal:7080`, con la [preparación de red y certificados](red-local.md). El cliente rechaza HTTP remoto.

**Revocar acceso externo** invalida su credencial. No apaga el ordenador remoto: el cliente .NET termina al recibir 401. Para reconectarlo, emite una nueva credencial e inicia el proceso en su equipo. El servidor no lo adoptará en el arranque automático.

El argumento histórico `--auto` mantiene el cliente ejecutándose: tanto la asignación manual como la automática se eligen desde la web. No hace falta modificar ese comando para cambiar el modo.

La credencial permite a ese cliente trabajar solo como su robot. No permite crear usuarios, editar el plano ni controlar otro robot. No la guardes en Git ni en un perfil de ejecución compartido.

## Ejecutar sin datos de demostración

El perfil **Switchyard.Api** empieza sin ejemplos y usa `data/switchyard.db`. Funciona también en Desarrollo con tus propios datos; no necesitas activar la demo para conectar robots locales. Antes del primer arranque, configura `Bootstrap:AdminEmail` y `Bootstrap:AdminPassword` mediante variables de entorno o el almacén de secretos del entorno. Se crea el primer administrador solo cuando aún no hay usuarios; se valida el correo y la contraseña inicial debe tener entre 12 y 128 caracteres. Si la configuración está incompleta o es inválida, el arranque falla con un mensaje explicativo. Los nombres de variables son `Bootstrap__AdminEmail`, `Bootstrap__AdminPassword` y `Database__Path`. No incluyas sus valores reales en el repositorio.

Por ejemplo, define el correo en `Bootstrap__AdminEmail` y una contraseña propia en `Bootstrap__AdminPassword` en la terminal o en la configuración local del IDE; después inicia el perfil normal. Crea el primer almacén desde la web. El administrador inicial no depende de la demo y no se modifica al reiniciar. Puedes retirar esas variables después de crear la cuenta.

Una instalación sin administrador inicial no ofrece registro anónimo. Para un despliegue usa HTTPS y `Production`. No reutilices una base de demostración en producción: contiene cuentas de contraseña pública. La preparación de la demo no se ejecuta en Production, pero tampoco borra cuentas existentes.

Para un entorno de empresa siguen pendientes el despliegue y operación con HTTPS, copias de seguridad, gestión de claves de protección de datos, recuperación de cuentas y revisión de seguridad. Esta entrega es una simulación funcional, no un sistema para conducir maquinaria real.
