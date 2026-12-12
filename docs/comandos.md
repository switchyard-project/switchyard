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

# Comandos de trabajo

Este es el único documento con instrucciones de terminal. Elige el bloque que necesitas; **no ejecutes todo de principio a fin**. Salvo que se indique lo contrario, parte de la raíz del repositorio. Los ejemplos de shell usan Bash/zsh en macOS/Linux; los de PowerShell son para Windows o una instalación de PowerShell 7.

La explicación de los perfiles está en [ejecución](ejecucion.md), la confianza entre dispositivos en [red local](red-local.md), y los permisos en [acceso y roles](acceso-y-roles.md).

[Arranque](#compilar-y-arrancar) · [Primera cuenta](#primer-administrador) · [Robots](#clientes-robot) · [Certificados](#certificados-y-red) · [Pruebas](#comprobaciones) · [Git](#trabajo-con-git)

## Compilar y arrancar

Comprueba que tienes el SDK .NET 10 y compila también el cliente que la API puede lanzar:

```sh
dotnet --info
dotnet restore Switchyard.sln
dotnet build Switchyard.sln --configuration Release --no-restore
```

Prepara el certificado de desarrollo una vez, según [certificados y red](#certificados-y-red). Después elige **uno** de estos arranques; ambos utilizan los mismos puertos:

```sh
# Datos de ejemplo, cuentas de prueba y tres clientes locales.
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Demo
```

```sh
# Datos propios. Prepara antes el primer administrador si la base está vacía.
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Api
```

Abre <http://localhost:5080> en el servidor. Para otro dispositivo usa su dirección HTTPS, con certificado y nombre válidos. Ctrl+C detiene la API y sus hijos locales. No borra los datos. Después de cambiar código, vuelve a compilar antes de usar `--no-build`.

El arranque conjunto y los ejemplos son opciones independientes. Estas alternativas de prueba pasan configuración a la aplicación tras `--`:

```sh
# Mismos ejemplos, sin lanzar sus clientes automáticamente.
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Demo -- --LocalRobots:AutoStart=false
```

```sh
# Base habitual: reanudar los clientes locales que sigan habilitados.
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Api -- --LocalRobots:AutoStart=true
```

Para probar con otra base y puertos sin tocar las habituales:

```sh
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Demo -- --Database:Path=data/ensayo.db --urls="http://localhost:5180;https://0.0.0.0:7180"
```

Los ejemplos preparan esa nueva base una vez. No es un comando para restablecer una base existente.

## Primer administrador

Solo hace falta en una base sin usuarios. El servidor no usa estas variables para cambiar la contraseña de una cuenta existente. Elige una contraseña de 12 a 128 caracteres y tu correo; el ejemplo evita escribir la contraseña literalmente en el historial.

Bash/zsh:

```sh
export Bootstrap__AdminEmail='admin@tuempresa.example'
printf 'Contraseña inicial: '
IFS= read -r -s SWITCHYARD_ADMIN_PASSWORD
printf '\n'
export Bootstrap__AdminPassword="$SWITCHYARD_ADMIN_PASSWORD"
unset SWITCHYARD_ADMIN_PASSWORD
dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Api
# Al detener el servidor:
unset Bootstrap__AdminEmail Bootstrap__AdminPassword
```

PowerShell:

```powershell
$env:Bootstrap__AdminEmail = 'admin@tuempresa.example'
$credential = Get-Credential -UserName $env:Bootstrap__AdminEmail -Message 'Contraseña del primer administrador'
$env:Bootstrap__AdminPassword = $credential.GetNetworkCredential().Password
try {
    dotnet run --project src/Switchyard.Api --configuration Release --no-build --launch-profile Switchyard.Api
} finally {
    Remove-Item Env:Bootstrap__AdminEmail, Env:Bootstrap__AdminPassword
    Remove-Variable credential
}
```

Las variables llegan al proceso como texto; no son una caja fuerte. No las imprimas ni guardes en un perfil compartido. Tras crear la cuenta ya no necesitas suministrarlas. Los demás usuarios se crean desde la web o con la API.

## Crear un usuario mediante la API

Este ejemplo de **PowerShell** reproduce lo que hace el navegador: conserva cookies, obtiene CSRF, inicia sesión y obtiene un nuevo CSRF asociado a esa identidad. Usa una cuenta administradora real. Introduce el ID de un almacén existente al que quieras dar acceso; no asumas que es el 1.

```powershell
$baseUrl = 'http://localhost:5080'
$admin = Get-Credential -Message 'Cuenta administradora de Switchyard'
$csrf = Invoke-RestMethod "$baseUrl/api/auth/csrf" -SessionVariable session
$login = @{ email = $admin.UserName; password = $admin.GetNetworkCredential().Password } | ConvertTo-Json
Invoke-RestMethod "$baseUrl/api/auth/login" -Method Post -WebSession $session -ContentType 'application/json; charset=utf-8' -Headers @{ 'X-CSRF-TOKEN' = $csrf.token } -Body ([System.Text.Encoding]::UTF8.GetBytes($login))
$csrf = Invoke-RestMethod "$baseUrl/api/auth/csrf" -WebSession $session
Invoke-RestMethod "$baseUrl/api/warehouses" -WebSession $session
$warehouseId = [long](Read-Host 'ID del almacén existente')
$newUser = Get-Credential -Message 'Correo y contraseña inicial del empleado'
$name = Read-Host 'Nombre del empleado'
$body = @{
    email = $newUser.UserName
    name = $name
    password = $newUser.GetNetworkCredential().Password
    role = 'employee'
    active = $true
    warehouseIds = @($warehouseId)
} | ConvertTo-Json
try {
    Invoke-RestMethod "$baseUrl/api/users" -Method Post -WebSession $session -ContentType 'application/json; charset=utf-8' -Headers @{ 'X-CSRF-TOKEN' = $csrf.token } -Body ([System.Text.Encoding]::UTF8.GetBytes($body))
} finally {
    Invoke-RestMethod "$baseUrl/api/auth/logout" -Method Post -WebSession $session -Headers @{ 'X-CSRF-TOKEN' = $csrf.token }
    Remove-Variable admin, newUser, login, body, session, csrf
}
```

La contraseña inicial debe cumplir la longitud indicada; los valores de rol son `admin`, `manager` y `employee`. Un correo repetido o almacenes inexistentes producen un conflicto. Salir revoca también otras sesiones de esa cuenta administradora: usa una cuenta de ensayo si tienes trabajo abierto. Para hacerlo sin terminal, sigue el [ejercicio de API](api.md#swagger-y-una-práctica-sin-terminal).

## Clientes robot

Registra el robot en la web, colócalo y emite una credencial externa desde su ficha. Copia el **ID**, no el nombre visible. Cada cliente se ejecuta en su propio proceso; puedes usar otra terminal u otro equipo. No inicies dos clientes con la misma identidad.

Bash/zsh, con URL local; sustituye el ID y, si el servidor está en otro equipo, usa su URL HTTPS:

```sh
SWITCHYARD_ROBOT_ID='PEGA_AQUI_EL_ID'
SWITCHYARD_SERVER_URL='http://localhost:5080'
printf 'Credencial del robot: '
IFS= read -r -s SWITCHYARD_ROBOT_TOKEN
printf '\n'
export SWITCHYARD_ROBOT_TOKEN
dotnet run --project src/Switchyard.Robot --configuration Release --no-build -- --auto "$SWITCHYARD_ROBOT_ID" "$SWITCHYARD_SERVER_URL"
# Al detener el cliente:
unset SWITCHYARD_ROBOT_TOKEN
```

PowerShell, con un nombre de red de ejemplo que debes haber configurado y validado:

```powershell
$robotId = Read-Host 'ID del robot'
$serverUrl = 'https://switchyard.dev.internal:7080'
$credential = Get-Credential -UserName $robotId -Message 'Pega la credencial del robot como contraseña'
$env:SWITCHYARD_ROBOT_TOKEN = $credential.GetNetworkCredential().Password
try {
    dotnet run --project src/Switchyard.Robot --configuration Release --no-build -- --auto $robotId $serverUrl
} finally {
    Remove-Item Env:SWITCHYARD_ROBOT_TOKEN
    Remove-Variable credential
}
```

`--auto` mantiene el bucle de trabajo tanto si la **asignación** del robot es manual como si es automática. En manual espera una tarea elegida por una persona; no significa conducirlo con teclas. Ctrl+C cancela el bucle. Revocar su credencial desde la web también le retira acceso y este cliente termina al recibir 401.

Existe además una variante heredada para una única tarea **de texto, sin coordenadas**, con confirmación por Intro. No sirve para recorrer el mapa y necesita igualmente ID, URL y variable de credencial:

```sh
dotnet run --project src/Switchyard.Robot --configuration Release --no-build -- --work "$SWITCHYARD_ROBOT_ID" "$SWITCHYARD_SERVER_URL"
```

## Certificados y red

Comprueba o prepara la confianza local del certificado de desarrollo:

```sh
dotnet dev-certs https --check --trust
dotnet dev-certs https --trust
```

Para exportar **solo la parte pública** a un directorio ya existente fuera del repositorio, sustituye la ruta absoluta. No añadas opciones de contraseña o clave privada a esta exportación:

```sh
dotnet dev-certs https --export-path /ruta/privada/switchyard-public.pem --format PEM
```

Esa parte pública puede instalarse como confiable en el dispositivo de pruebas siguiendo su sistema operativo. Comprueba los nombres incluidos; .NET 10 no hace válido cualquier nombre o IP. [Referencia oficial de exportación y SAN](https://learn.microsoft.com/en-us/dotnet/core/tools/dotnet-dev-certs).

Si necesitas un certificado propio que incluya el nombre de tu red, obtén un PFX con su clave y guárdalo fuera del repositorio. En Bash/zsh puedes configurar su ruta y contraseña para Desarrollo así:

```sh
dotnet user-secrets set 'Kestrel:Certificates:Default:Path' '/ruta/privada/switchyard.pfx' --project src/Switchyard.Api
printf 'Contraseña del PFX: '
IFS= read -r -s SWITCHYARD_CERT_PASSWORD
printf '\n'
dotnet user-secrets set 'Kestrel:Certificates:Default:Password' "$SWITCHYARD_CERT_PASSWORD" --project src/Switchyard.Api
unset SWITCHYARD_CERT_PASSWORD
```

Los secretos de usuario se guardan fuera del repositorio, pero no cifrados. No compartas el PFX ni su contraseña. Para volver al certificado predeterminado, retira **solo estas claves**:

```sh
dotnet user-secrets remove 'Kestrel:Certificates:Default:Path' --project src/Switchyard.Api
dotnet user-secrets remove 'Kestrel:Certificates:Default:Password' --project src/Switchyard.Api
```

La resolución del nombre, la confianza y el cortafuegos se preparan como explica [red local](red-local.md). No se proporciona una variante que desactive TLS.

## Comprobaciones

Después de compilar en Release con el primer bloque:

```sh
dotnet test Switchyard.sln --configuration Release --no-build
dotnet format Switchyard.sln --verify-no-changes --no-restore
```

Para las pruebas de navegador, instala Node.js 24 y las dependencias fijadas en el lockfile. Estos comandos adicionales no hacen falta para usar la aplicación:

```sh
npm ci --prefix tests/browser
cd tests/browser
npx playwright install chromium
cd ../..
npm test --prefix tests/browser
```

En Linux, si faltan bibliotecas del sistema, la variante usada por CI se ejecuta desde `tests/browser`:

```sh
npx playwright install --with-deps chromium
```

La suite levanta una API y una base temporal propias. Antes de interpretar un fallo, lee [qué comprueba y qué no](../tests/browser/README.md). Para revisar cambios de documentación o código sin modificarlos:

```sh
git diff --check
git status --short
git diff --stat
```

## Trabajo con Git

Primero crea la issue y acuerda el responsable en GitHub. La rama de esta guía corresponde a la [issue #86](https://github.com/switchyard-project/switchyard/issues/86). Para otro cambio, sustituye el número y la descripción por los de su propia issue. Antes de cambiar de rama, revisa y conserva cualquier trabajo pendiente.

```sh
git status --short
git fetch origin
git switch develop
git pull --ff-only origin develop
git switch -c docs/86-visual-project-guide
```

Después de revisar los cambios, selecciona archivos explícitos. El ejemplo de commit describe documentación; adapta tipo, ámbito y mensaje al cambio real:

```sh
git add README.md docs AGENTS.md tests/browser/README.md
git diff --cached --check
git diff --cached --stat
git commit -m "docs(project): guide readers through a simulated delivery [refs #86]"
git push -u origin docs/86-visual-project-guide
```

Crea el PR en GitHub con base **develop**, referencia a la issue en el título, descripción del resultado y comprobaciones, y pide revisión al compañero. No cierres la issue porque exista un commit. Tras integrar y verificar el cambio en develop, cierra la issue. Sigue el acuerdo del equipo para la promoción y la retirada de ramas. El acuerdo completo está en [flujo de trabajo](flujo-de-trabajo.md).

## Recursos visuales

Solo para quien mantenga la identidad gráfica: si tienes `rsvg-convert`, los SVG son el original y los PNG se pueden regenerar. Revisa las imágenes antes de incluirlas en un commit.

```sh
rsvg-convert -w 1024 -h 1024 docs/assets/switchyard-symbol.svg -o docs/assets/switchyard-symbol.png
rsvg-convert -w 1024 -h 1024 docs/assets/switchyard-avatar.svg -o docs/assets/switchyard-avatar.png
```

---

<p align="center">
  <a href="pruebas.md"><img src="assets/nav/tests.svg" alt="Pruebas" height="36"></a>
  <a href="criterios-de-codigo.md"><img src="assets/nav/standards.svg" alt="Criterios" height="36"></a>
  <a href="flujo-de-trabajo.md"><img src="assets/nav/team.svg" alt="Colaboración" height="36"></a>
  <a href="identidad-visual.md"><img src="assets/nav/identity.svg" alt="Identidad" height="36"></a>
</p>

<p align="center">
  <a href="../README.md"><img src="assets/nav/home.svg" alt="Inicio" height="31"></a>
  <a href="README.md"><img src="assets/nav/guide.svg" alt="Guía" height="31"></a>
  <a href="#"><img src="assets/nav/top.svg" alt="Subir" height="31"></a>
</p>
