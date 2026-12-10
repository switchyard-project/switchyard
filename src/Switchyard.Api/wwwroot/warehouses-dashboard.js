import { getWarehouses, createWarehouse } from "./warehouse-api.js";
import { mountCollectionPanel } from "./collection-panel.js";
import { manageResource } from "./resource-dialog.js";

const warehouseList = document.querySelector("#warehouse-list");

let currentWarehouses;
const sections = [
    { label: "Abrir almacén", path: "/warehouse.html" }
];

function renderWarehouses(warehouses) {
    if (JSON.stringify(warehouses) === JSON.stringify(currentWarehouses)) return;
    currentWarehouses = warehouses;
    const focusedLink = warehouseList.contains(document.activeElement) ? document.activeElement.href : null;
    const cards = warehouses.map(warehouse => {
        const card = document.createElement("article");
        card.className = "warehouse-card";

        const title = document.createElement("h3");
        title.id = `warehouse-${warehouse.id}`;
        title.textContent = warehouse.name;
        const detail = document.createElement("p");
        detail.textContent = `${warehouse.columns} m de ancho × ${warehouse.rows} m de largo · ${warehouse.robotCount} robots registrados`;

        const links = document.createElement("nav");
        links.className = "warehouse-links";
        links.setAttribute("aria-labelledby", title.id);
        for (const { label, path } of sections) {
            const link = document.createElement("a");
            link.href = `${path}?warehouse=${warehouse.id}`;
            link.textContent = label;
            links.append(link);
        }

        const actions = document.createElement("div");
        actions.className = "actions warehouse-actions";
        actions.dataset.permission = "admin";
        for (const remove of [false, true]) {
            const button = document.createElement("button");
            button.type = "button";
            button.textContent = remove ? "Eliminar almacén" : "Editar almacén";
            button.className = remove ? "danger-button" : "secondary-button";
            button.addEventListener("click", () => manageResource({
                resource: warehouse, warehouse: true, remove,
                validateName: name => currentWarehouses.some(item => item.id !== warehouse.id && item.name === name),
                onSaved: async message => {
                    document.querySelector("#warehouse-message").textContent = message;
                    await panel.refreshAfterWrite();
                }
            }));
            actions.append(button);
        }
        card.append(title, detail, links, actions);
        return card;
    });
    warehouseList.replaceChildren(...cards);

    if (focusedLink) {
        const link = [...warehouseList.querySelectorAll("a")].find(candidate => candidate.href === focusedLink);
        link?.focus({ preventScroll: true });
    }
}

const panel = mountCollectionPanel({
    form: document.querySelector("#warehouse-form"), load: getWarehouses, render: renderWarehouses,
    create: data => {
        const name = data.get("name").trim();
        if (currentWarehouses?.some(warehouse => warehouse.name === name)) throw new Error("Ya existe un almacén con ese nombre.");
        return createWarehouse({ name, rows: Number(data.get("rows")), columns: Number(data.get("columns")) });
    },
    createdMessage: warehouse => `${warehouse.name} creado. Ábrelo para añadir sus zonas.`,
    uncertaintyMessage: "Actualiza la lista antes de repetir; el almacén podría haberse guardado."
});
