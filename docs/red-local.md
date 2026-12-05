# Abrir Switchyard desde otro equipo

Los perfiles **Switchyard.Api** y **Switchyard.Demo** comparten estas direcciones:

| Acceso | Dirección | Uso |
| --- | --- | --- |
| En el equipo servidor | `http://localhost:5080` | Navegador y clientes locales durante el desarrollo. |
| Desde la red | `https://NOMBRE_DEL_SERVIDOR:7080` | Navegadores y clientes .NET de otros equipos. El nombre debe estar incluido en el certificado. |

La API escucha HTTPS en todas las interfaces IPv4 (`0.0.0.0:7080`). Esa dirección significa «escuchar», no es una URL que debas escribir en el teléfono. El lanzador obtiene su propia dirección interna y no depende de la dirección que utilice el navegador. [Configuración de Kestrel](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel/endpoints?view=aspnetcore-10.0).

## Preparación una sola vez

En el servidor, prepara el certificado de desarrollo si aún no lo tienes:

```bash
dotnet dev-certs https --trust
```

El sistema puede pedir autorización para confiar en él. Esto prepara la confianza **del equipo servidor**. No instala certificados en los demás dispositivos ni convierte el certificado de localhost en uno válido para cualquier IP.

Para acceder desde la LAN necesitas un nombre o IP estable y un certificado que lo incluya. Hay dos caminos:

1. **Usar el certificado de desarrollo de .NET 10 y un nombre de desarrollo.** Los certificados nuevos incluyen `*.dev.internal`. Configura una vez en el DNS de tu red el nombre `switchyard.dev.internal` apuntando a la IP del servidor, y reserva esa IP en DHCP. Comprueba que tu certificado incluye ese nombre: uno creado con un SDK anterior puede no tenerlo. En un segundo ordenador también puedes usar su archivo hosts; para un teléfono suele resultar más cómodo el DNS de la red.
2. **Usar un certificado para tu nombre o IP de LAN.** Puede emitirlo la autoridad de certificados del entorno. Debe incluir el nombre o IP en sus SAN y ser de confianza en los dispositivos que lo usarán. Es la opción apropiada si quieres abrir directamente `https://192.168.…:7080`.

En ambos casos hay que instalar la confianza necesaria en cada dispositivo según su sistema operativo. No se debe aceptar permanentemente un nombre incorrecto ni desactivar la validación del certificado. La aplicación no puede establecer esa confianza por sí misma. [Certificados de desarrollo y nombres incluidos](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-dev-certs).

Para compartir **solo la parte pública** del certificado de desarrollo con los dispositivos de prueba, expórtala fuera del repositorio:

```bash
dotnet dev-certs https --export-path /RUTA_EXISTENTE/switchyard-public.pem --format PEM
```

Sin `--password` ni `--no-password`, esa exportación no incluye la clave privada. El certificado público sirve para configurar confianza; la clave privada debe quedarse en el servidor. Usa la configuración de certificados del dispositivo para instalar la confianza correspondiente, sin sustituir sus comprobaciones TLS por excepciones globales.

## Guardar un certificado propio sin modificar el repositorio

Si utilizas un PFX propio, el proyecto admite el almacén de secretos de desarrollo de .NET. Sustituye estos ejemplos por una ruta absoluta fuera del repositorio y la contraseña de tu PFX:

```bash
dotnet user-secrets set 'Kestrel:Certificates:Default:Path' '/RUTA_PRIVADA/switchyard.pfx' --project src/Switchyard.Api
dotnet user-secrets set 'Kestrel:Certificates:Default:Password' 'CONTRASEÑA_DEL_PFX' --project src/Switchyard.Api
```

Esos valores se reutilizan en los siguientes arranques de Desarrollo. El almacén de secretos evita incluirlos en Git; no es una caja fuerte cifrada ni la configuración de producción. Protege el archivo y evita dejar contraseñas reales en el historial de la terminal. También puedes definir las mismas claves desde tu gestor de secretos o configuración local del IDE. Para volver al certificado de desarrollo, retira **solo estas dos claves** con `dotnet user-secrets remove`, no todo el almacén.

No se versionan PFX, P12 ni claves privadas. Tampoco se requiere instalar una herramienta adicional en la aplicación para servir HTTPS.

## Cada vez que quieras trabajar

```bash
dotnet run --project src/Switchyard.Api --launch-profile Switchyard.Api
```

En el servidor puedes abrir `http://localhost:5080`. En el otro dispositivo abre, por ejemplo, `https://switchyard.dev.internal:7080`, con la configuración anterior ya preparada. Ambos ven los mismos almacenes, tareas y robots, según sus permisos. El perfil Demo conserva su base separada y sus cuentas públicas de ejemplo.

Permite el puerto 7080 en el cortafuegos **solo para la red de pruebas prevista**. No hace falta abrir el 5080, reenviar puertos del router ni publicar la aplicación en Internet. El aislamiento de invitados de algunas redes Wi-Fi puede impedir la conexión entre dispositivos. No se cambia el cortafuegos automáticamente.

Un cliente externo usa su URL HTTPS y su credencial de robot:

```bash
dotnet run --project src/Switchyard.Robot -- --auto ID_DEL_ROBOT https://switchyard.dev.internal:7080
```

Configura antes `SWITCHYARD_ROBOT_TOKEN` como explica [acceso y roles](acceso-y-roles.md#conectar-un-cliente-externo). El cliente valida el certificado con la confianza de su equipo, rechaza HTTP fuera del bucle local y no sigue redirecciones automáticamente.

## Límites deliberados

La API rechaza HTTP remoto antes de servir el formulario o autenticar. Solo admite HTTP de Desarrollo cuando tanto la conexión como el Host son de bucle local. No confía en cabeceras `X-Forwarded-*` enviadas por un cliente. Un proxy que termine TLS necesitaría una configuración explícita de proxies de confianza; no se ha añadido una excepción genérica para anticiparlo.

El servidor puede iniciar y detener procesos **en su propio equipo**, aunque pulses el botón desde un teléfono. Un cliente de otro equipo se inicia allí; desde Switchyard se puede retirar su acceso, no apagar ese ordenador ni controlar su sistema operativo.

Se comprueban conexiones HTTPS reales por socket, confianza de certificados, llamadas del cliente .NET y rechazo de HTTP remoto en las pruebas. No se ha configurado un teléfono físico ni el DNS, certificados o cortafuegos de tu red desde este repositorio.
