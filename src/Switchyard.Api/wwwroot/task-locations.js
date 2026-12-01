import { getZones } from "./warehouse-api.js";
import { drawPlan, cellLabel, isShelf } from "./plan-view.js";

export function mountTaskLocations(form, warehouse) {
    let zones = [];
    const cells = { pickup: null, destination: null };
    const dialog = document.createElement("dialog");
    dialog.innerHTML = '<h2 id="cell-dialog-title">Elige una celda</h2><p>Selecciona una celda libre. Con teclado, usa las flechas y pulsa Intro. Las estanterías no son transitables.</p><div class="live-map"></div><form method="dialog"><button class="secondary-button">Cancelar</button></form>';
    dialog.setAttribute("aria-labelledby", "cell-dialog-title");
    document.body.append(dialog);
    function syncMode() {
        for (const name of ["pickup", "destination"]) {
            form.querySelector(`[data-location="${name}"]`).textContent = cells[name] ? cellLabel(cells[name], zones)
                : name === "pickup" ? "Elegir recogida en el plano" : "Elegir destino en el plano";
        }
    }
    for (const name of ["pickup", "destination"]) {
        const button = form.querySelector(`[data-location="${name}"]`);
        button.disabled = false;
        button.addEventListener("click", async () => {
            try {
                zones = await getZones(warehouse.id);
                dialog.querySelector("h2").textContent = name === "pickup" ? "Punto de recogida" : "Punto de entrega";
                drawPlan(dialog.querySelector(".live-map"), warehouse, zones, [], [], cell => {
                    cells[name] = cell; syncMode(); dialog.close();
                }, cells[name]);
                dialog.showModal();
            } catch (error) { form.querySelector("#form-message").textContent = error.message; }
        });
    }
    syncMode();
    return {
        refresh: async () => { zones = await getZones(warehouse.id); },
        syncMode: () => { cells.pickup = cells.destination = null; syncMode(); },
        set(task) { cells.pickup = task.pickupCell; cells.destination = task.destinationCell; syncMode(); },
        read() {
            if (!cells.pickup || !cells.destination) throw new Error("Elige la recogida y el destino en el plano.");
            if (isShelf(cells.pickup, zones) || isShelf(cells.destination, zones)) throw new Error("El plano ha cambiado. Elige dos celdas transitables.");
            return { pickup: cellLabel(cells.pickup, zones).slice(0, 60), destination: cellLabel(cells.destination, zones).slice(0, 60),
                route: { pickupCell: cells.pickup, destinationCell: cells.destination } };
        }
    };
}
