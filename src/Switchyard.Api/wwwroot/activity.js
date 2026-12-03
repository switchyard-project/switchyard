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
        document.querySelector("#activity-summary").textContent = `${robots.length} robots · ${tasks.filter(t => t.status === "assigned").length} tareas en curso · ${tasks.filter(t => t.status === "pending").length} pendientes`;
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

if (warehouse) {
    const panel = document.createElement("section"); panel.className = "saved-zones";
    const message = document.createElement("p"); message.setAttribute("role", "status");
    const button = document.createElement("button"); button.className = "secondary-button"; button.type = "button";
    button.textContent = "Reiniciar robots detenidos"; button.dataset.permission = "manage";
    panel.append(message, button);
    async function demoStatus() {
        try {
            const status = await requestJson(`/api/warehouses/${warehouse.id}/demo`);
            panel.hidden = !status.enabled;
            message.textContent = status.error ?? `Demostración: ${status.running} clientes .NET en ejecución. Los robots automáticos reciben trabajo del servidor; los manuales esperan tu asignación desde Tareas.`;
            button.disabled = status.running === 3;
        } catch { message.textContent = "No se pudo consultar la flota de demostración."; }
    }
    button.addEventListener("click", async () => {
        button.disabled = true;
        try { await requestJson(`/api/warehouses/${warehouse.id}/demo`, { method: "POST" }); }
        catch (error) { message.textContent = error.message; }
        await demoStatus();
    });
    panel.hidden = true;
    document.querySelector("#main").append(panel);
    await demoStatus();
    setInterval(() => { if (!document.hidden) demoStatus(); }, 5000);
}
