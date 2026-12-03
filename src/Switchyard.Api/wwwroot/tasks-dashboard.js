import { canManageWarehouse } from "./session.js";
import { requestJson } from "./http-client.js";
import { getRobots } from "./robot-api.js";
import { mountAssignmentForm } from "./task-assignment.js";
import { loadWarehouseContext } from "./warehouse-context.js";
import { getTasks, createTask } from "./task-api.js";
import { mountCollectionPanel } from "./collection-panel.js";
import { mountTaskLocations } from "./task-locations.js";

const taskList = document.querySelector("#task-list");
const taskTemplate = document.querySelector("#task-template");
const statusLabels = { pending: "Pendiente", assigned: "Asignada", completed: "Completada" };

function placeLabel(name, cell) {
    return cell && !name.endsWith(`(${cell.row}, ${cell.column})`) ? `${name} · (${cell.row}, ${cell.column})` : name;
}

function renderTasks(tasks) {
    const rows = document.createDocumentFragment();
    for (const task of tasks) {
        const row = taskTemplate.content.cloneNode(true);
        row.querySelector("h3").textContent = `Tarea #${task.id}`;
        const status = row.querySelector(".task-status");
        status.textContent = statusLabels[task.status];
        status.dataset.state = task.status;
        row.querySelector(".task-pickup").textContent = placeLabel(task.pickup, task.pickupCell);
        row.querySelector(".task-destination").textContent = placeLabel(task.destination, task.destinationCell);
        row.querySelector(".task-robot").textContent = robots.find(robot => robot.id === task.robotId)?.name ?? task.robotId ?? "Sin asignar";
        if (task.status === "pending") {
            const actions = document.createElement("div"); actions.className = "actions";
            for (const [label, action] of [["Editar", () => editTask(task)], ["Borrar", () => deleteTask(task)]]) {
                const button = document.createElement("button"); button.type = "button"; button.textContent = label;
                button.dataset.permission = "manage"; button.addEventListener("click", action); actions.append(button);
            }
            row.querySelector("article").append(actions);
        }
        rows.append(row);
    }
    taskList.replaceChildren(rows);
    assignment.update(tasks, robots);
    document.querySelector("#task-count").textContent = tasks.length;
}

const warehouse = await loadWarehouseContext();
let robots = [];
let assignment;
let locations, panel, editingId = null;
function editTask(task) {
    editingId = task.id; locations.set(task);
    document.querySelector("#task-form").dataset.submitLabel = "Guardar cambios";
    document.querySelector("#create-button").textContent = "Guardar cambios";
    document.querySelector("#cancel-edit").hidden = false;
    document.querySelector("#form-message").textContent = `Editando tarea #${task.id}.`;
    document.querySelector('[data-location="pickup"]').focus();
}
async function deleteTask(task) {
    if (!confirm(`¿Borrar la tarea #${task.id}?`)) return;
    try {
        await requestJson(`/api/tasks/${task.id}`, { method: "DELETE" });
        if (editingId === task.id) document.querySelector("#cancel-edit").click();
        await panel.refresh();
    }
    catch (error) { document.querySelector("#form-message").textContent = error.message; }
}
document.querySelector("#cancel-edit").addEventListener("click", () => {
    editingId = null; delete document.querySelector("#task-form").dataset.submitLabel; locations.syncMode(); document.querySelector("#cancel-edit").hidden = true;
    document.querySelector("#create-button").textContent = "Crear tarea";
    document.querySelector("#form-message").textContent = "Nueva tarea.";
});
document.addEventListener("sessionchange", () => {
    if (editingId && !canManageWarehouse(warehouse?.id)) document.querySelector("#cancel-edit").click();
});
if (warehouse) {
    const form = document.querySelector("#task-form");
    locations = mountTaskLocations(form, warehouse);
    panel = mountCollectionPanel({
        form,
        load: async () => {
            const [tasks, latestRobots] = await Promise.all([
                getTasks(warehouse.id), getRobots(warehouse.id), locations.refresh()
            ]);
            robots = latestRobots;
            return tasks.filter(task => task.status !== "completed");
        },
        render: renderTasks,
        create: data => {
            const { pickup, destination, route } = locations.read(data);
            return editingId ? requestJson(`/api/tasks/${editingId}`, { method: "PUT",
                headers: { "Content-Type": "application/json" }, body: JSON.stringify({ pickup, destination, warehouseId: warehouse.id, ...route })
            }) : createTask(pickup, destination, warehouse.id, route);
        },
        onCreated: () => { editingId = null; delete document.querySelector("#task-form").dataset.submitLabel; locations.syncMode(); document.querySelector("#cancel-edit").hidden = true; },
        createdMessage: task => `Tarea #${task.id} guardada. Pendiente de asignación.`,
        uncertaintyMessage: "Si no recibiste confirmación, actualiza y comprueba la lista antes de crear otra: podría haberse guardado."
    });
    assignment = mountAssignmentForm(warehouse.id, panel.refresh);
}
