import { loadWarehouseContext } from "./warehouse-context.js";
import { getRobots, registerRobot } from "./robot-api.js";
import { mountCollectionPanel } from "./collection-panel.js";
import { createRobotCard } from "./robot-card.js";
import { requestJson } from "./http-client.js";

const warehouse = await loadWarehouseContext();
if (warehouse) {
    const cards = new Map();
    let target = location.hash.slice(1);
    const list = document.querySelector("#robot-list");
    const panel = mountCollectionPanel({
        form: document.querySelector("#register-form"),
        load: () => getRobots(warehouse.id),
        render: robots => {
            for (const robot of robots) {
                if (!cards.has(robot.id)) {
                    const card = createRobotCard(robot, warehouse, () => panel.refreshAfterWrite());
                    cards.set(robot.id, card); list.append(card.element);
                } else cards.get(robot.id).update(robot);
            }
            for (const [id, card] of cards) if (!robots.some(robot => robot.id === id)) { card.element.remove(); cards.delete(id); }
            if (target) {
                document.getElementById(target)?.focus();
                target = "";
            }
            document.querySelector("#robot-count").textContent = robots.length;
        },
        create: data => registerRobot(data.get("name"), warehouse.id),
        createdMessage: robot => `${robot.name ?? robot.id} registrado. Colócalo en carga y conéctalo desde su ficha.`,
        uncertaintyMessage: "Si la respuesta no llegó, actualiza la lista antes de repetir el alta."
    });
    const connect = document.querySelector("#connect-robots");
    const message = document.querySelector("#connections-message");
    connect.addEventListener("click", async () => {
        connect.disabled = true;
        try {
            const result = await requestJson(`/api/warehouses/${warehouse.id}/connections`, { method: "POST" });
            message.textContent = result.message;
        } catch (error) { message.textContent = error.message; }
        finally { connect.disabled = false; await panel.refresh(); }
    });
    connect.disabled = false;
}
