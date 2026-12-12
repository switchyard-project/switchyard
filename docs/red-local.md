<p align="center">
  <img src="assets/headers/operations.svg" alt="Switchyard · El almacén" width="100%">
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="36"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="36"></a>
  <a href="ejecucion.md"><img src="assets/nav/start.svg" alt="Primera entrega" height="36"></a>
  <a href="api.md"><img src="assets/nav/api.svg" alt="API REST" height="36"></a>
  <a href="glosario.md"><img src="assets/nav/glossary.svg" alt="Glosario" height="36"></a>
</p>

# Acceder desde otro dispositivo

Si abres el panel en un teléfono, `localhost` se refiere al propio teléfono. Para llegar a Switchyard necesitas la dirección del equipo que ejecuta la API y un certificado en el que confíe el dispositivo.

| Lugar | Dirección habitual | Condición |
| --- | --- | --- |
| Equipo servidor | `http://localhost:5080` | Solo Desarrollo y conexión/Host de bucle local. |
| Red local | `https://NOMBRE_DEL_SERVIDOR:7080` | Nombre o IP incluido en el certificado, y certificado de confianza para el cliente. |

La escucha `0.0.0.0:7080` incluye las interfaces IPv4; esa dirección no se escribe en el teléfono como destino. El lanzador toma una dirección interna de las escuchas de Kestrel y no depende del Host enviado por el navegador. [Referencia de Kestrel](https://learn.microsoft.com/en-us/aspnet/core/fundamentals/servers/kestrel/endpoints?view=aspnetcore-10.0).

## Preparación inicial

1. Prepara el certificado de desarrollo del servidor con las instrucciones de [comandos](comandos.md#certificados-y-red). Confiar en él en el servidor no lo hace confiable en un teléfono.
2. Elige un nombre/IP estable para la LAN. Si usas un certificado de desarrollo nuevo de .NET 10, revisa los nombres admitidos por el certificado (SAN). El certificado puede cubrir nombres bajo `*.dev.internal`. Comprueba qué nombres admite el tuyo. Configura, por ejemplo, `switchyard.dev.internal` en el DNS de tu red apuntando al servidor. En un segundo ordenador también se puede usar su archivo hosts.
3. Otra opción es un certificado propio que incluya el nombre o IP de LAN. Guárdalo fuera del repositorio y configura su ruta y contraseña de forma local. El almacén de secretos de Desarrollo evita versionarlo, pero no está cifrado como una caja fuerte.
4. Establece la confianza necesaria en cada dispositivo según su sistema. Comparte solo la parte pública del certificado o la autoridad correspondiente; la clave privada se queda en el servidor.
5. Permite el puerto 7080 en el cortafuegos para la red prevista. No hace falta abrir el 5080, reenviar puertos del router ni publicar la aplicación en Internet. El aislamiento de invitados de una Wi-Fi puede impedir la conexión.

Los [nombres de los certificados de desarrollo](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-dev-certs) no cubren cualquier IP por el hecho de usar .NET. Aceptar un nombre incorrecto o desactivar la validación TLS no es una solución. Los comandos para exportar la parte pública o configurar un PFX están en [certificados y red](comandos.md#certificados-y-red).

## Uso diario

Inicia el perfil elegido. En el servidor abre su dirección local; en el otro dispositivo, su nombre HTTPS. Ambas personas acceden a la misma API y a los mismos datos, filtrados por sus permisos. Un cliente .NET externo usa también la URL HTTPS y su credencial.

Pulsar Conectar robot desde el teléfono crea un proceso en **el servidor**. Para ejecutar un robot en otro equipo, hay que iniciar allí su cliente. [Clientes y flota](clientes-y-flota.md).

## Qué protege el código

[UseTransportSecurity](../src/Switchyard.Api/Security/SecuritySetup.cs) rechaza HTTP remoto antes de servir archivos o autenticar. Solo permite HTTP en Development si tanto la conexión observada como el Host son de bucle local. Las cabeceras enviadas por un cliente no convierten una petición en HTTPS ni en local.

El cliente .NET valida certificados y rechaza HTTP remoto y redirecciones automáticas. Un proxy que termine TLS necesitaría configurar proxies de confianza de forma explícita; no existe una excepción genérica que permita falsificar cabeceras.

[TransportSecurityTests](../tests/Switchyard.Tests/TransportSecurityTests.cs) incluye Kestrel real con certificado temporal: un cliente sin confianza falla y otro con confianza de prueba y nombre validado puede autenticarse. No instala confianza global. Las pruebas de navegador también comprueban HTTP remoto si hay una interfaz disponible. Comprueba también la conexión desde el dispositivo que vayas a utilizar, con el nombre y la red de tu instalación.

---

<p align="center">
  <a href="interfaz.md"><img src="assets/nav/panel.svg" alt="Panel web" height="36"></a>
  <a href="dominio-y-casos-de-uso.md"><img src="assets/nav/warehouse.svg" alt="Almacén" height="36"></a>
  <a href="clientes-y-flota.md"><img src="assets/nav/robots.svg" alt="Robots" height="36"></a>
  <a href="acceso-y-roles.md"><img src="assets/nav/access.svg" alt="Permisos" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
