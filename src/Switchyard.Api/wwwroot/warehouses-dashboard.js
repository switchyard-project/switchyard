import { getWarehouses, createWarehouse } from "./warehouse-api.js";
import { mountCollectionPanel } from "./collection-panel.js";

const warehouseList = document.querySelector("#warehouse-list");
const sections = [
    { label: "Plano", path: "/warehouse.html" },
    { label: "Robots", path: "/robots.html" },
    { label: "Tareas", path: "/tasks.html" }
];

function renderWarehouses(warehouses) {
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

        card.append(title, detail, links);
        return card;
    });
    warehouseList.replaceChildren(...cards);

    if (focusedLink) {
        const link = [...warehouseList.querySelectorAll("a")].find(candidate => candidate.href === focusedLink);
        link?.focus({ preventScroll: true });
    }
}

mountCollectionPanel({
    form: document.querySelector("#warehouse-form"), load: getWarehouses, render: renderWarehouses,
    create: data => createWarehouse({ name: data.get("name"), rows: Number(data.get("rows")), columns: Number(data.get("columns")) }),
    createdMessage: warehouse => `${warehouse.name} creado. Ábrelo para añadir sus zonas.`,
    uncertaintyMessage: "Actualiza la lista antes de repetir; el almacén podría haberse guardado."
});
