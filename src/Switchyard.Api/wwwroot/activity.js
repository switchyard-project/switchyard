import { requestJson } from "./http-client.js";
import { loadWarehouseContext } from "./warehouse-context.js";
import { drawPlan } from "./plan-view.js";
const warehouse = await loadWarehouseContext();
let loading = false;
async function refresh() {
    if (!warehouse || loading) return;
    loading = true;
    try {
        const { zones, robots, tasks, routes, parallel } = await requestJson(`/api/warehouses/${warehouse.id}/activity`);
        drawPlan(document.querySelector("#live-map"), warehouse, zones, robots, routes);
        document.querySelector("#activity-summary").textContent = `${robots.length} robots · ${robots.filter(robot => robot.isConnected).length} conectados · ${tasks.filter(t => t.status === "assigned").length} tareas en curso · ${tasks.filter(t => t.status === "pending").length} pendientes`;
        document.querySelector("#activity-robots").replaceChildren(...robots.map(robot => {
            const card = document.createElement("p"); card.className = "zone-entry";
            const task = tasks.find(task => task.robotId === robot.id && task.status === "assigned");
            card.textContent = `${robot.name ?? robot.id} · ${robot.position ? `(${robot.position.row}, ${robot.position.column})` : "Sin posición"} · ${task ? `Tarea #${task.id}` : "Sin tarea asignada"}`;
            return card;
        }));
        const drawnRoutes = routes.filter(route => route.cells.length > 1).length;
        document.querySelector("#connection-message").textContent = drawnRoutes > 0
            ? `${drawnRoutes} ${drawnRoutes === 1 ? "ruta prevista" : "rutas previstas"} · cálculo ${parallel ? "paralelo" : "secuencial"}.`
            : "Vista actualizada.";
        document.querySelector("#list-error").hidden = true;
    } catch (error) {
        const message = document.querySelector("#list-error"); message.hidden = false;
        message.textContent = `${error.message} El plano conserva la última consulta; puede estar desactualizado.`;
    } finally { loading = false; document.querySelector("#loading-state").hidden = true; }
}
document.querySelector("#refresh-button").addEventListener("click", refresh);
setInterval(() => { if (!document.hidden) refresh(); }, 1000);
await refresh();
