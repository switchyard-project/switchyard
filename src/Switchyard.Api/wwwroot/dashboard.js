import { requestJson } from "./http-client.js";
import { loadWarehouseContext } from "./warehouse-context.js";
import { getRobots, registerRobot } from "./robot-api.js";
import { mountCollectionPanel } from "./collection-panel.js";
import { mountRobotModeForm } from "./robot-mode-form.js";
import { mountRobotPositionForm } from "./robot-position-form.js";

const robotList = document.querySelector("#robot-list");
const robotTemplate = document.querySelector("#robot-template");
const dateFormat = new Intl.DateTimeFormat("es", { dateStyle: "medium", timeStyle: "short" });

let previousRobots = "";
function renderRobots(robots) {
    const signature = JSON.stringify(robots);
    if (signature === previousRobots) return;
    previousRobots = signature;
    const rows = document.createDocumentFragment();
    for (const robot of robots) {
        const row = robotTemplate.content.cloneNode(true);
        row.querySelector("h3").textContent = robot.name ?? robot.id;
        const time = row.querySelector("time");
        time.dateTime = robot.registeredAt;
        time.textContent = dateFormat.format(new Date(robot.registeredAt));
        row.querySelector(".robot-position").textContent = robot.position
            ? `Fila ${robot.position.row}, columna ${robot.position.column}`
            : "Sin posición en el plano";
        row.querySelector(".robot-mode").textContent = robot.controlMode === "manual" ? "Asignación manual" : "Asignación automática";
        row.querySelector(".record-label").textContent = robot.isConnected ? "En comunicación" : "Sin comunicación";
        const identity = document.createElement("details");
        const summary = document.createElement("summary"); summary.textContent = "Conectar cliente .NET";
        const id = document.createElement("p"); id.textContent = `ID: ${robot.id}`;
        const button = document.createElement("button"); button.type = "button"; button.className = "secondary-button";
        button.textContent = "Generar credencial";
        const output = document.createElement("pre"); output.style.whiteSpace = "pre-wrap"; output.style.overflowWrap = "anywhere";
        button.addEventListener("click", async () => {
            if (!confirm("La nueva credencial sustituye a la anterior. ¿Continuar?")) return;
            button.disabled = true;
            try {
                const result = await requestJson(`/api/robots/${robot.id}/credential`, { method: "POST" });
                output.textContent = `Guarda esta credencial ahora: ${result.token}\n\nConfigura SWITCHYARD_ROBOT_TOKEN en el entorno del cliente y ejecuta:\ndotnet run --project src/Switchyard.Robot -- --auto ${robot.id} ${location.origin}`;
            } catch (error) { output.textContent = error.message; }
            finally { button.disabled = false; }
        });
        identity.dataset.permission = "manage"; identity.append(summary, id, button, output);
        row.querySelector("article").append(identity);
        rows.append(row);
    }
    robotList.replaceChildren(rows);
    document.querySelector("#robot-count").textContent = robots.length;
}


const warehouse = await loadWarehouseContext();
if (warehouse) {
    const modeForm = mountRobotModeForm(warehouse.id, () => panel.refresh());
    const positionForm = mountRobotPositionForm(warehouse, () => panel.refresh());
    const panel = mountCollectionPanel({
        form: document.querySelector("#register-form"),
        load: () => getRobots(warehouse.id),
        render: robots => {
            renderRobots(robots);
            positionForm.update(robots);
            modeForm.update(robots);
        },
        create: data => registerRobot(data.get("name"), warehouse.id),
        createdMessage: robot => `${robot.name ?? robot.id} registrado. Su alta ya está guardada en el servidor.`,
        uncertaintyMessage: "Si la respuesta no llegó, actualiza la lista antes de repetir el alta."
    });
}
