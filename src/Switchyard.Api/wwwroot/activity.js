import { requestJson } from "./http-client.js";
import { loadWarehouseContext } from "./warehouse-context.js";
import { placeLabel } from "./task-api.js";
import { drawPlan, robotColor } from "./plan-view.js";

const context = await loadWarehouseContext();
const map = document.querySelector("#live-map");
const frame = document.querySelector("#map-frame");
const list = document.querySelector("#activity-robots");
const detail = document.querySelector("#selected-robot");
const expand = document.querySelector("#expand-map");
const fallback = document.querySelector("#expanded-map");
let snapshot, selectedId, loading = false;
const cellText = cell => cell ? `(${cell.row}, ${cell.column})` : "";

function selectRobot(id) {
    selectedId = id;
    render();
}

function render() {
    const { warehouse, zones, robots, tasks, routes, parallel } = snapshot;
    document.body.style.setProperty("--plan-ratio", warehouse.columns / warehouse.rows);
    const assignments = new Map(tasks.filter(task => task.status === "assigned").map(task => [task.robotId, task]));
    const selected = robots.find(robot => robot.id === selectedId);
    if (!selected) selectedId = null;
    const focused = document.activeElement;
    const focusArea = map.contains(focused) ? map : list.contains(focused) ? list : null;
    const taskRoutes = routes.map(route => {
        const task = assignments.get(route.robotId);
        return { ...route, target: task?.pickedUp ? task.destinationCell : task?.pickupCell,
            targetLabel: task?.pickedUp ? `Entrega: ${task.destination}` : `Recogida: ${task?.pickup ?? ""}` };
    });
    const drawnRoutes = drawPlan(map, warehouse, zones, robots, taskRoutes, null, null, true, { id: selectedId, select: selectRobot });
    document.querySelector("#warehouse-name").textContent = warehouse.name;
    document.querySelector("#activity-summary").textContent = `${robots.length} robots · ${robots.filter(robot => robot.isConnected).length} conectados · ${assignments.size} tareas en curso · ${tasks.filter(task => task.status === "pending").length} pendientes`;
    list.replaceChildren(...robots.map((robot, index) => {
        const card = document.createElement("button");
        card.type = "button"; card.className = "activity-robot"; card.dataset.robotId = robot.id;
        card.style.setProperty("--robot-color", robotColor(index));
        card.setAttribute("aria-pressed", String(robot.id === selectedId));
        const name = document.createElement("strong"); name.textContent = robot.name ?? robot.id;
        const task = assignments.get(robot.id);
        const info = document.createElement("span");
        info.textContent = `${cellText(robot.position) || "Sin posición"} · ${task ? `Tarea #${task.id}` : "Sin tarea asignada"}`;
        card.append(name, info);
        card.addEventListener("click", () => selectRobot(robot.id));
        return card;
    }));
    if (!robots.length) list.textContent = "Todavía no hay robots registrados.";
    detail.hidden = !selected;
    if (selected) {
        detail.style.setProperty("--robot-color", robotColor(robots.indexOf(selected)));
        detail.querySelector("h3").textContent = selected.name ?? selected.id;
        const state = !selected.connectionEnabled ? "Conexión suspendida" : selected.isConnected ? "En comunicación" : "Sin comunicación";
        const mode = selected.controlMode === "manual" ? "Asignación manual" : "Asignación automática";
        detail.querySelector(".selected-status").textContent = `${state} · ${mode} · ${cellText(selected.position) || "Sin posición"}`;
        const task = assignments.get(selected.id);
        detail.querySelector(".selected-task").textContent = task
            ? `Tarea #${task.id} · Recogida: ${placeLabel(task.pickup, task.pickupCell)} · Entrega: ${placeLabel(task.destination, task.destinationCell)} · Objetivo: ${task.pickedUp ? "entrega" : "recogida"}`
            : "Sin tarea asignada";
        detail.querySelector("a").href = `/robots.html?warehouse=${warehouse.id}#robot-${encodeURIComponent(selected.id)}`;
    }
    if (focusArea && focused.dataset.robotId) {
        const id = CSS.escape(focused.dataset.robotId);
        focusArea.querySelector(`[data-robot-id="${id}"]`)?.focus({ preventScroll: true });
    }
    document.querySelector("#connection-message").textContent = drawnRoutes > 0
        ? `${drawnRoutes} ${drawnRoutes === 1 ? "ruta prevista" : "rutas previstas"} · cálculo ${parallel ? "paralelo" : "secuencial"}.`
        : "Vista actualizada.";
}

async function refresh() {
    if (!context || loading) return;
    loading = true;
    try {
        snapshot = await requestJson(`/api/warehouses/${context.id}/activity`);
        render();
        document.querySelector("#list-error").hidden = true;
    } catch (error) {
        const message = document.querySelector("#list-error"); message.hidden = false;
        message.textContent = `${error.message} El plano puede estar desactualizado.`;
    } finally { loading = false; document.querySelector("#loading-state").hidden = true; }
}

function updateExpanded() {
    const expanded = document.fullscreenElement === frame || fallback.open;
    expand.textContent = expanded ? "Salir de la vista ampliada" : "Ampliar plano";
    expand.setAttribute("aria-pressed", String(expanded));
}
expand.addEventListener("click", async () => {
    if (fallback.open) { fallback.close(); return; }
    if (document.fullscreenElement === frame) { await document.exitFullscreen(); return; }
    try {
        await frame.requestFullscreen();
    } catch {
        fallback.append(frame);
        fallback.showModal();
        expand.focus();
    }
    updateExpanded();
});
fallback.addEventListener("close", () => {
    document.querySelector(".activity-layout").prepend(frame); updateExpanded(); expand.focus();
});
document.addEventListener("fullscreenchange", updateExpanded);

// Measure the actual header and navigation, including wrapping and font-size changes.
function fitMap() {
    if (!fallback.open && document.fullscreenElement !== frame)
        frame.parentElement.style.setProperty("--map-top", `${map.getBoundingClientRect().top + scrollY}px`);
}
const observer = new ResizeObserver(fitMap);
for (const node of document.querySelectorAll(".topbar, .page-heading, .section-nav, #activity-summary, .plan-heading")) observer.observe(node);
document.querySelector("#refresh-button").addEventListener("click", refresh);
setInterval(() => { if (!document.hidden) refresh(); }, 1000);
await refresh();
