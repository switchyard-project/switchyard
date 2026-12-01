import { loadWarehouseContext } from "./warehouse-context.js";
import { getTasks } from "./task-api.js";
const warehouse = await loadWarehouseContext();
async function refresh() {
    if (!warehouse) return;
    try {
        const tasks = (await getTasks(warehouse.id)).filter(task => task.status === "completed").reverse();
        document.querySelector("#history-list").replaceChildren(...tasks.map(task => {
            const article = document.createElement("article"); article.className = "task-row";
            const heading = document.createElement("h3"); heading.textContent = `Tarea #${task.id} · Completada`;
            const route = document.createElement("p"); route.textContent = `${task.pickup} → ${task.destination}`;
            article.append(heading, route); return article;
        }));
        document.querySelector("#connection-message").textContent = tasks.length ? `${tasks.length} entregas completadas` : "Todavía no hay entregas completadas.";
    } catch (error) { document.querySelector("#connection-message").textContent = error.message; }
    finally { document.querySelector("#loading-state").hidden = true; }
}
await refresh();
setInterval(() => { if (!document.hidden) refresh(); }, 5000);
