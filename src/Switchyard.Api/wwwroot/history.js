import { loadWarehouseContext } from "./warehouse-context.js";
import { placeLabel } from "./task-api.js";
import { requestJson } from "./http-client.js";

const warehouse = await loadWarehouseContext();
const dates = new Intl.DateTimeFormat("es", { dateStyle: "medium", timeStyle: "medium" });

let loading = false;

function historyRow(task) {
    const article = document.createElement("article");
    article.className = "task-row";
    const heading = document.createElement("h3");
    heading.textContent = `Tarea #${task.id} · Completada`;
    const details = document.createElement("dl");
    details.className = "history-fields";
    for (const [label, value] of [
        ["Robot", task.robotName], ["Recogida", placeLabel(task.pickup, task.pickupCell)],
        ["Entrega", placeLabel(task.destination, task.destinationCell)],
        ["Finalización", task.completedAt ? dates.format(new Date(task.completedAt)) : "Fecha de finalización no disponible"]
    ]) {
        const field = document.createElement("div");
        const term = document.createElement("dt"); term.textContent = label;
        const description = document.createElement("dd"); description.textContent = value;
        field.append(term, description); details.append(field);
    }
    article.append(heading, details);
    return article;
}

async function refresh() {
    if (!warehouse || loading) return;
    loading = true;
    try {
        const tasks = await requestJson(`/api/warehouses/${warehouse.id}/history`);
        document.querySelector("#history-list").replaceChildren(...tasks.map(historyRow));
        document.querySelector("#empty-state").hidden = tasks.length > 0;
        document.querySelector("#connection-message").textContent = tasks.length ? `${tasks.length} entregas · Hora local` : "";
    } catch (error) { document.querySelector("#connection-message").textContent = error.message; }
    finally { loading = false; document.querySelector("#loading-state").hidden = true; }
}
await refresh();
setInterval(() => { if (!document.hidden) refresh(); }, 5000);
