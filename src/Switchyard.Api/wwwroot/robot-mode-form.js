import { setRobotControlMode } from "./robot-api.js";
import { canManageWarehouse } from "./session.js";

export function mountRobotModeForm(warehouseId, refresh) {
    const form = document.querySelector("#mode-form");
    const robotSelect = form.elements.robotId;
    const modeSelect = form.elements.controlMode;
    const button = form.querySelector("button");
    const message = document.querySelector("#mode-message");
    const state = document.querySelector("#mode-current");
    let robots = [];
    let saving = false;
    let dirty = false;
    let optionsSignature = "";

    function updateControls() {
        const robot = robots.find(item => item.id === robotSelect.value);
        const allowed = canManageWarehouse(warehouseId);
        robotSelect.disabled = saving || !allowed || robots.length === 0;
        modeSelect.disabled = button.disabled = saving || !allowed || !robot;
        if (robot && !dirty) modeSelect.value = robot.controlMode;
        state.textContent = robot
            ? `Modo actual: ${robot.controlMode === "manual" ? "manual" : "automático"}. ${robot.isConnected
                ? "Cliente en comunicación con el servidor." : "Sin comunicación reciente. El modo se aplicará cuando el cliente se conecte."}`
            : "Elige un robot para consultar y cambiar su modo.";
    }

    function update(records) {
        robots = records;
        const signature = JSON.stringify(records.map(robot => [robot.id, robot.name]));
        if (signature !== optionsSignature) {
            const selected = robotSelect.value;
            robotSelect.replaceChildren(new Option("Elige un robot", ""),
                ...records.map(robot => new Option(robot.name ?? robot.id, robot.id)));
            if (records.some(robot => robot.id === selected)) robotSelect.value = selected;
            optionsSignature = signature;
        }
        updateControls();
    }

    robotSelect.addEventListener("change", () => { dirty = false; message.textContent = ""; updateControls(); });
    modeSelect.addEventListener("change", () => { dirty = true; });
    document.addEventListener("sessionchange", updateControls);
    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (saving || !canManageWarehouse(warehouseId) || !form.reportValidity()) return;
        const id = robotSelect.value;
        const mode = modeSelect.value;
        saving = true;
        updateControls();
        message.textContent = "Guardando modo…";
        message.dataset.state = "";
        try {
            const robot = await setRobotControlMode(id, mode);
            robots = robots.map(item => item.id === id ? robot : item);
            dirty = false;
            message.textContent = `${robot.name ?? id}: modo ${mode === "manual" ? "manual" : "automático"} guardado. La tarea en curso se conserva.${robot.isConnected ? "" : " Conecta su cliente .NET para ejecutar tareas."}`;
            message.dataset.state = "success";
            await refresh();
            await refresh();
        } catch (error) {
            message.textContent = error.message;
            message.dataset.state = "error";
        } finally {
            saving = false;
            updateControls();
        }
    });
    return { update };
}
