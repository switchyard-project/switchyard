import { requestJson } from "./http-client.js";
import { setRobotPosition, setRobotControlMode, getRobots } from "./robot-api.js";
import { getZones } from "./warehouse-api.js";
import { drawPlan, isShelf } from "./plan-view.js";
import { zoneContainsCell } from "./warehouse-geometry.js";

export function createRobotCard(initial, warehouse, refresh) {
    const card = document.querySelector("#robot-template").content.firstElementChild.cloneNode(true);
    let robot = initial;
    let busy = false;
    const actions = document.createElement("div"); actions.className = "robot-actions"; actions.dataset.permission = "manage";
    const label = document.createElement("label"); label.textContent = "Asignación de tareas";
    const mode = document.createElement("select"); mode.setAttribute("aria-label", `Modo de ${robot.name ?? robot.id}`);
    mode.append(new Option("Automático", "automatic"), new Option("Manual", "manual")); label.append(mode);
    const place = document.createElement("button"); place.type = "button"; place.className = "secondary-button"; place.textContent = "Colocar en el plano";
    const connect = document.createElement("button"); connect.type = "button"; connect.className = "secondary-button"; connect.textContent = "Conectar robot";
    const message = document.createElement("p"); message.className = "form-message"; message.setAttribute("role", "status");
    const identity = document.createElement("details"); identity.dataset.permission = "manage";
    const summary = document.createElement("summary"); summary.textContent = "Conectar cliente .NET";
    const id = document.createElement("p"); id.textContent = `ID: ${robot.id}`;
    const credential = document.createElement("button"); credential.type = "button"; credential.className = "secondary-button"; credential.textContent = "Generar credencial";
    const output = document.createElement("pre"); output.style.whiteSpace = "pre-wrap";
    identity.append(summary, id, credential, output);
    actions.append(label, place, connect); card.append(actions, message, identity);

    function update(value) {
        robot = value;
        card.querySelector("h3").textContent = robot.name ?? robot.id;
        const time = card.querySelector("time"); time.dateTime = robot.registeredAt;
        time.textContent = new Date(robot.registeredAt).toLocaleDateString("es");
        card.querySelector(".robot-position").textContent = robot.position ? `Fila ${robot.position.row}, columna ${robot.position.column}` : "Sin colocar";
        card.querySelector(".robot-mode").textContent = robot.controlMode === "manual" ? "Asignación manual" : "Asignación automática";
        card.querySelector(".record-label").textContent = robot.isConnected ? "En comunicación" : "Desconectado";
        if (!busy) mode.value = robot.controlMode;
        mode.disabled = credential.disabled = busy;
        place.disabled = busy || robot.isConnected;
        connect.disabled = busy || robot.isConnected;
    }
    async function perform(action) {
        if (busy) return;
        busy = true; update(robot); message.textContent = "Guardando…"; message.dataset.state = "";
        try { message.textContent = await action(); message.dataset.state = "success"; await refresh(); await refresh(); }
        catch (error) { message.textContent = error.message; message.dataset.state = "error"; }
        finally { busy = false; update(robot); }
    }
    mode.addEventListener("change", () => {
        const selected = mode.value;
        perform(async () => { robot = await setRobotControlMode(robot.id, selected); return "Modo guardado. La tarea en curso se conserva."; });
    });
    connect.addEventListener("click", () => perform(async () => {
        const result = await requestJson(`/api/robots/${robot.id}/connection`, { method: "POST" }); return result.message;
    }));
    credential.addEventListener("click", () => {
        if (!confirm("La nueva credencial sustituye a la anterior. ¿Continuar?")) return;
        perform(async () => { const result = await requestJson(`/api/robots/${robot.id}/credential`, { method: "POST" });
            output.textContent = `SWITCHYARD_ROBOT_TOKEN: ${result.token}\n\ndotnet run --project src/Switchyard.Robot -- --auto ${robot.id} ${location.origin}`; return "Credencial creada para un cliente externo. Guárdala ahora."; });
    });
    place.addEventListener("click", async () => {
        const dialog = document.createElement("dialog");
        dialog.innerHTML = '<h2>Colocar robot</h2><p>Elige una celda libre. Para conectarlo necesita una estación de carga.</p><div class="live-map"></div><p role="status"></p><form method="dialog"><button class="secondary-button">Cancelar</button></form>';
        dialog.setAttribute("aria-label", `Colocar ${robot.name ?? robot.id}`);
        document.body.append(dialog);
        dialog.addEventListener("close", () => dialog.remove(), { once: true });
        try {
            const [zones, robots] = await Promise.all([getZones(warehouse.id), getRobots(warehouse.id)]);
            let saving = false;
            drawPlan(dialog.querySelector(".live-map"), warehouse, zones, robots, [], async cell => {
                if (saving) return;
                const status = dialog.querySelector('[role="status"]');
                if (isShelf(cell, zones) || robots.some(other => other.id !== robot.id && other.position?.row === cell.row && other.position?.column === cell.column)) {
                    status.textContent = "Esa celda está ocupada. Elige otra."; return;
                }
                saving = true;
                try {
                    await setRobotPosition(robot.id, cell.row, cell.column);
                    message.textContent = zones.some(zone => zone.kind === "charging" && zoneContainsCell(zone, cell))
                        ? "Robot colocado en carga. Ya puedes conectarlo." : "Robot colocado sin carga inicial. Llévalo a un cargador para conectarlo.";
                    dialog.close(); await refresh(); await refresh();
                } catch (error) { status.textContent = error.message; }
                finally { saving = false; }
            }, robot.position, false);
            dialog.showModal();
        } catch (error) { dialog.remove(); message.textContent = error.message; }
    });
    update(robot);
    return { element: card, update };
}
