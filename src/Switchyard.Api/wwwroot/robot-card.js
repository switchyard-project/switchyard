import { requestJson } from "./http-client.js";
import { setRobotPosition, setRobotControlMode, getRobots } from "./robot-api.js";
import { getZones } from "./warehouse-api.js";
import { drawPlan, isShelf } from "./plan-view.js";
import { zoneContainsCell } from "./warehouse-geometry.js";

import { manageResource } from "./resource-dialog.js";

export function createRobotCard(initial, warehouse, refresh) {
    const card = document.querySelector("#robot-template").content.firstElementChild.cloneNode(true);
    let robot = initial;
    let busy = false;
    card.id = `robot-${robot.id}`;
    card.tabIndex = -1;
    const action = name => card.querySelector(`[data-action="${name}"]`);
    const place = action("place"), connect = action("connect"), disconnect = action("disconnect");
    const restart = action("restart"), credential = action("credential"), revoke = action("revoke");
    const mode = card.querySelector(".robot-control-mode");
    const message = card.querySelector(".form-message");
    card.querySelector(".machine-id").textContent = `ID: ${robot.id}`;
    for (const [key, remove] of [["edit", false], ["delete", true]]) {
        action(key).addEventListener("click", () => manageResource({ resource: robot, remove, onSaved: async text => {
            document.querySelector("#connections-message").textContent = text;
            await refresh();
        }}));
    }

    function update(value) {
        robot = value;
        card.querySelector("h3").textContent = robot.name ?? robot.id;
        const time = card.querySelector("time"); time.dateTime = robot.registeredAt;
        time.textContent = new Date(robot.registeredAt).toLocaleDateString("es");
        card.querySelector(".robot-position").textContent = robot.position ? `Fila ${robot.position.row}, columna ${robot.position.column}` : "Sin colocar";
        card.querySelector(".robot-mode").textContent = robot.controlMode === "manual" ? "Asignación manual" : "Asignación automática";
        const states = { starting: "Iniciando cliente", online: "En comunicación", offline: "Sin comunicación",
            stopped: "Cliente detenido", failed: "Error del cliente", unresponsive: "Cliente sin respuesta",
            suspended: robot.clientKind === "local" ? "Detenido por un gestor" : "Acceso externo revocado" };
        card.querySelector(".record-label").textContent = states[robot.connectionState] ?? "Sin comunicación";
        mode.setAttribute("aria-label", `Modo de ${robot.name ?? robot.id}`);
        card.querySelector(".robot-task").textContent = robot.assignedTaskId ? `Tarea actual #${robot.assignedTaskId}` : "Sin tarea asignada";
        const external = robot.clientKind === "external";
        card.querySelector(".external").hidden = robot.localProcessRunning;
        revoke.hidden = !external || !robot.hasCredential;
        revoke.disabled = busy;
        disconnect.hidden = external || !robot.connectionEnabled && !robot.localProcessRunning;
        connect.hidden = !robot.localControlAvailable || robot.isConnected || robot.localProcessRunning;
        restart.hidden = !robot.localControlAvailable || !robot.localProcessRunning;
        disconnect.disabled = busy || !robot.connectionEnabled && !robot.localProcessRunning;
        restart.disabled = busy;
        if (!busy) mode.value = robot.controlMode;
        mode.disabled = busy;
        credential.disabled = busy || robot.localProcessRunning;
        place.disabled = busy || robot.isConnected || robot.localProcessRunning;
        connect.disabled = busy || robot.isConnected || robot.localProcessRunning;
    }
    async function perform(action) {
        if (busy) return;
        busy = true; update(robot); message.textContent = "Guardando…"; message.dataset.state = "";
        try { message.textContent = await action(); message.dataset.state = "success"; await refresh(); }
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
    disconnect.addEventListener("click", () => {
        if (!confirm("Se interrumpirá su conexión. La tarea y la posición se conservan. ¿Continuar?")) return;
        perform(async () => (await requestJson(`/api/robots/${robot.id}/connection`, { method: "DELETE" })).message);
    });
    revoke.addEventListener("click", () => {
        if (!confirm(`¿Revocar la credencial de «${robot.name ?? robot.id}»? El cliente externo perderá su autorización para comunicarse con la API. Su programa puede seguir ejecutándose. Se conservarán el robot, su posición y sus tareas. Para recuperar el acceso tendrás que generar una nueva credencial.`)) return;
        perform(async () => (await requestJson(`/api/robots/${robot.id}/credential`, { method: "DELETE" })).message);
    });
    restart.addEventListener("click", () => {
        if (!confirm("Se reiniciará el proceso local y retomará su tarea. ¿Continuar?")) return;
        perform(async () => (await requestJson(`/api/robots/${robot.id}/restart`, { method: "POST" })).message);
    });
    credential.addEventListener("click", () => {
        if (!confirm("La nueva credencial sustituye a la anterior. ¿Continuar?")) return;
        perform(async () => {
            const result = await requestJson(`/api/robots/${robot.id}/credential`, { method: "POST" });
            const dialog = document.createElement("dialog");
            dialog.setAttribute("aria-label", "Nueva credencial");
            dialog.innerHTML = '<h2>Nueva credencial</h2><p>Cópiala ahora. Solo se muestra una vez.</p><pre></pre><form method="dialog"><button class="secondary-button">Cerrar</button></form>';
            dialog.querySelector("pre").textContent = result.token;
            document.body.append(dialog);
            dialog.addEventListener("close", () => dialog.remove(), { once: true });
            dialog.showModal();
            return "Credencial externa generada.";
        });
    });
    place.addEventListener("click", async () => {
        const dialog = document.createElement("dialog");
        dialog.innerHTML = '<h2>Colocar robot</h2><p>Elige una celda libre. La primera conexión local necesita una estación de carga; las reconexiones conservan su posición.</p><div class="live-map"></div><p role="status"></p><form method="dialog"><button class="secondary-button">Cancelar</button></form>';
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
                    message.textContent = robot.clientKind === "local" ? "Posición guardada. Puedes reanudar su cliente local."
                        : zones.some(zone => zone.kind === "charging" && zoneContainsCell(zone, cell))
                        ? "Robot colocado en carga. Ya puedes conectarlo." : "Robot colocado sin carga inicial. Llévalo a un cargador para conectarlo.";
                    dialog.close(); await refresh();
                } catch (error) { status.textContent = error.message; }
                finally { saving = false; }
            }, robot.position, false);
            dialog.showModal();
        } catch (error) { dialog.remove(); message.textContent = error.message; }
    });
    update(robot);
    return { element: card, update };
}
