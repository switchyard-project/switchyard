import { loadWarehouseContext } from "./warehouse-context.js";
import { getRobots, registerRobot } from "./robot-api.js";
import { mountCollectionPanel } from "./collection-panel.js";
import { createRobotCard } from "./robot-card.js";

const warehouse = await loadWarehouseContext();
if (warehouse) {
    const cards = new Map();
    const list = document.querySelector("#robot-list");
    const panel = mountCollectionPanel({
        form: document.querySelector("#register-form"),
        load: () => getRobots(warehouse.id),
        render: robots => {
            for (const robot of robots) {
                if (!cards.has(robot.id)) {
                    const card = createRobotCard(robot, warehouse, () => panel.refresh());
                    cards.set(robot.id, card); list.append(card.element);
                } else cards.get(robot.id).update(robot);
            }
            for (const [id, card] of cards) if (!robots.some(robot => robot.id === id)) { card.element.remove(); cards.delete(id); }
            document.querySelector("#robot-count").textContent = robots.length;
        },
        create: data => registerRobot(data.get("name"), warehouse.id),
        createdMessage: robot => `${robot.name ?? robot.id} registrado. Colócalo en carga y conéctalo desde su ficha.`,
        uncertaintyMessage: "Si la respuesta no llegó, actualiza la lista antes de repetir el alta."
    });
}
