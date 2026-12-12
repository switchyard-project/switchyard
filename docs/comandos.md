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

# Iniciar Switchyard sin Visual Studio

Abre una terminal en la raíz del repositorio con el **SDK de .NET 10** instalado.

## Primer administrador

Si la base de datos aún no tiene usuarios, guarda el correo y la contraseña en **User Secrets**. Sustituye los dos valores de ejemplo. La contraseña debe tener entre 12 y 128 caracteres.

```sh
dotnet user-secrets set "Bootstrap:AdminEmail" "admin@ejemplo.com" --project src/Switchyard.Api
dotnet user-secrets set "Bootstrap:AdminPassword" "TU_CONTRASEÑA" --project src/Switchyard.Api
```

La API crea el administrador al arrancar. Si ya hay usuarios, estos valores no modifican sus cuentas.

## Iniciar la aplicación

**Con tus datos**, inicia el servidor y entra con tu cuenta.

```sh
dotnet run --project src/Switchyard.Api --launch-profile Switchyard.Api
```

**Con el almacén de ejemplo**, usa este perfil y una [cuenta de demostración](acceso-y-roles.md#cuentas-de-demostración).

```sh
dotnet run --project src/Switchyard.Api --launch-profile Switchyard.Demo
```

Abre <http://localhost:5080> en el navegador. Para detener el servidor, pulsa **Ctrl+C**.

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
