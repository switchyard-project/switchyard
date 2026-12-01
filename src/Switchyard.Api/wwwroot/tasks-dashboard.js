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
    return cell ? `${name} · (${cell.row}, ${cell.column})` : name;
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
        row.querySelector(".task-robot").textContent = task.robotId ?? "Sin asignar";
        rows.append(row);
    }
    taskList.replaceChildren(rows);
    assignment.update(tasks, robots);
    document.querySelector("#task-count").textContent = tasks.length;
}

const warehouse = await loadWarehouseContext();
let robots = [];
let assignment;
if (warehouse) {
    const form = document.querySelector("#task-form");
    for (const name of ["pickupRow", "destinationRow"]) form.elements[name].max = warehouse.rows;
    for (const name of ["pickupColumn", "destinationColumn"]) form.elements[name].max = warehouse.columns;
    const locations = mountTaskLocations(form, warehouse);
    const panel = mountCollectionPanel({
        form,
        load: async () => {
            const [tasks, latestRobots] = await Promise.all([
                getTasks(warehouse.id), getRobots(warehouse.id), locations.refresh()
            ]);
            robots = latestRobots;
            return tasks;
        },
        render: renderTasks,
        create: data => {
            const { pickup, destination, route } = locations.read(data);
            return createTask(pickup, destination, warehouse.id, route);
        },
        onCreated: locations.syncMode,
        createdMessage: task => `Tarea #${task.id} creada. Ya está pendiente de asignación.`,
        uncertaintyMessage: "Si no recibiste confirmación, actualiza y comprueba la lista antes de crear otra: podría haberse guardado."
    });
    assignment = mountAssignmentForm(warehouse.id, panel.refresh);
}
