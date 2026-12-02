# 18 · Cambiar permisos sin cerrar la sesión

Issue: [#49](https://github.com/switchyard-project/switchyard/issues/49).

El administrador puede cambiar nombre, rol o almacenes de una persona que ya está trabajando. La persona conserva su sesión; cada petición usa los permisos actuales. Si deja de tener acceso al almacén abierto, la web vuelve a la lista.

## Recorrido del código

- `AccountRepository.Save` guarda la cuenta y sus almacenes en una transacción. Incrementa `version` solo al cambiar contraseña o estado activo.
- `UserIdentity.Create` reúne los claims compartidos por el inicio de sesión y su validación.
- `SecuritySetup.OnValidatePrincipal` rechaza cuentas desactivadas o versiones revocadas. Para las demás reconstruye el principal con el rol actual, sin renovar las ocho horas originales de la cookie.
- `AccessFilter` consulta los almacenes autorizados en cada operación. Ocultar un botón no concede ni retira permisos.
- `session.js`, mediante `refreshSession`, consulta `/api/auth/me` cada cinco segundos con la pestaña visible y al recuperar el foco. Actualiza la cabecera y la pestaña Diseño, comunica `sessionchange` y abandona páginas que ya no están autorizadas. Comparte las consultas simultáneas para no duplicarlas.

## Decisiones y preguntas para la exposición

**¿Puede una cookie antigua conservar el rol administrador?** No: su ID y versión identifican una sesión, pero el rol se vuelve a leer de SQLite antes de autorizar cada petición.

**¿Qué sigue cerrando la sesión?** Salir, establecer otra contraseña o cambiar el estado activo. Reactivar la cuenta no recupera cookies anteriores. Salir afecta a todas las sesiones de la cuenta.

**¿Por qué sigue funcionando el formulario tras cambiar el nombre?** El identificador de usuario no cambia. ASP.NET Core lo utiliza para vincular el token antifalsificación, independientemente del nombre mostrado.

**¿Se actualiza la pantalla instantáneamente?** La API aplica los permisos en la siguiente petición; la interfaz tarda hasta cinco segundos mientras está visible. Una petición ya autorizada puede terminar durante el cambio. Si falla la red, se conserva la última vista y se reintenta; el servidor sigue comprobando permisos.

## Comprobaciones

`AccessAndOperationsTests` comprueba la conservación de cookie y token CSRF, la retirada del rol administrador, el cambio de almacenes y la revocación por contraseña, desactivación y salida. La prueba de Chromium mantiene una sesión abierta, cambia su rol y sus almacenes desde otra sesión y verifica la navegación sin volver a iniciar sesión.
