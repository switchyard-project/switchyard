# 22 · Fichas, colocación visual y conexión de robots

> Evolución posterior: la [entrega 25](25-red-y-ciclo-de-vida.md) añade HTTPS por red, desconexión, reinicio y arranque limitado a clientes locales habilitados. Las reglas vigentes se reflejan a continuación.

Issue: [#58](https://github.com/switchyard-project/switchyard/issues/58).

Cada ficha reúne su modo de asignación, **Colocar en el plano** y **Conectar robot**. El empleado consulta; el administrador y el gestor del almacén utilizan los controles. El nombre sigue separado del ID. Las fichas conservan su identidad DOM al actualizarse: no se pierde el foco ni se cierra una ficha por cada consulta.

![Fichas de robots con su icono, modo, colocación y conexión.](../assets/robot-cards.png)

## Recorrido para probarlo

1. Arranca la API con su perfil de Desarrollo, después de compilar la solución.
2. En Diseño prepara una estación de carga. En Robots registra un nombre.
3. Pulsa Colocar en el plano y elige una celda. Estanterías y celdas ocupadas se rechazan; el servidor vuelve a validar la escritura.
4. Puedes colocarlo en un pasillo, pero Conectar robot responderá que falta carga inicial. Colócalo en el cargador y conecta.
5. La API inicia un cliente .NET independiente. La ficha pasa a En comunicación cuando recibe sus peticiones. Elige Manual o Automático en esa misma ficha; cambiar modo conserva la tarea activa.

El botón evita abrir una terminal para cada robot simulado. No conecta maquinaria física ni inicia aplicaciones en otros ordenadores. La conexión local requiere Development, el ejecutable compilado y una dirección interna HTTP de bucle local o HTTPS válida de la API. Las credenciales y el cliente externo siguen disponibles en el desplegable avanzado.

## Carga inicial y límites

La batería es una **regla de arranque de la simulación local**: preparar por primera vez un registro como cliente local requiere una zona charging. No se simulan porcentajes, consumo, tiempos de recarga ni descarga durante el recorrido. Una vez conectado puede salir a realizar tareas y regresar a carga. Si se detiene fuera de carga, puede reanudarse donde estaba conservando su tarea.

La regla se comprueba en el servidor al solicitar el arranque local; no es una política de autenticación de los clientes externos ya existentes. Un cliente externo usa su credencial de máquina y conserva el protocolo anterior. Ampliar la batería a cualquier dispositivo requeriría modelar y persistir su energía, no deducirla de su posición en cada paso.

No se permite recolocar desde la web un robot con comunicación reciente o con un proceso local vivo. Los procesos locales son propiedad de la instancia API que los inició y terminan al cerrarla. Los robots se conectan con el botón. El arranque automático opcional (`LocalRobots:AutoStart=true`) intenta conectar solo los locales habilitados de todos los almacenes; es independiente de los datos de ejemplo. La ficha permite desconectar y reiniciar clientes locales, y revocar el acceso de externos.

## API y métodos

- `POST /api/robots/{id}/connection`: requiere gestión del almacén; devuelve 200 si se inició el cliente o ya estaba conectado, 409 si falta carga inicial o no se puede arrancar localmente y 404 para un ID inexistente con administrador. El filtro puede responder 403 antes para recursos no autorizados.
- `LocalRobotFleet.StartRobot`: gestiona procesos locales para cualquier robot registrado, sin depender de datos de ejemplo. Serializa arranques con un lock, no duplica un proceso propio vivo y no rota la credencial de un robot que ya está comunicando. El token se transmite por entorno, sin shell ni ejecutables elegidos por el usuario.
- `LocalRobotFleet.TryPlaceRobot`: comparte el bloqueo con el arranque local para evitar recolocar mientras se lanza ese proceso. La validación de ocupación sigue en `RobotRepository.TrySetPosition`. No es una exclusión distribuida entre varias instancias de API.
- La [entrega 24](24-demostracion-complementaria.md) separa estos procesos de los ejemplos y añade conexión conjunta desde Robots. Actividad cuenta los robots en comunicación, también los clientes externos.
- `robot-card.js` concentra los controles de cada ficha y reutiliza `setRobotControlMode`, `setRobotPosition` y `drawPlan`. El selector de colocación desactiva la elección del acceso de estanterías: se selecciona la celda exacta y una estantería se rechaza.
- `dashboard.js` mantiene las fichas por ID. Se eliminan los dos módulos de formularios globales sustituidos.
- `assets/robot.svg` reproduce la referencia visual con formas vectoriales y se comparte entre fichas y plano operativo. El editor utiliza el mismo recurso. El espaciado superior se reduce mediante CSS compartido, en ambos temas.

## Comprobaciones y defensa

Las pruebas API verifican permisos, rechazo sin posición o sin cargador y rechazo de recolocación con comunicación reciente. Chromium prueba colocación por minimapa, persistencia de modos y conexión desde la ficha: la API arranca un proceso real que ejecuta una tarea manual. Las peticiones repetidas de conexión no impiden que el mismo cliente complete el trabajo. Se conserva la prueba de los tres procesos de demo y el resto de recorridos.

**¿El navegador mueve el robot?** Solo pide colocación inicial y gestiona tareas. El proceso .NET realiza las peticiones de movimiento y la API valida cada paso.

**¿Por qué no rechazar todos los movimientos fuera de carga?** Impediría salir del cargador para hacer entregas. La regla corresponde al arranque, no a cada posición durante el trabajo.

**¿Qué protege el lock?** El diccionario de procesos y el orden entre colocación y arranque local. SQLite sigue protegiendo los datos compartidos; el lock no sustituye sus restricciones.
