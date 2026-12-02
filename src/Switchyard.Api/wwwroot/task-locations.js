import { getZones } from "./warehouse-api.js";
import { drawPlan, isShelf } from "./plan-view.js";

export function mountTaskLocations(form, warehouse) {
    let zones = [];
    const selections = { pickup: null, destination: null };
    const dialog = document.createElement("dialog");
    dialog.innerHTML = '<h2 id="cell-dialog-title">Elige una celda</h2><p>Selecciona una celda libre o pulsa una estantería para elegir su acceso. Con teclado, usa las flechas y pulsa Intro.</p><div class="live-map"></div><form method="dialog"><button class="secondary-button">Cancelar</button></form>';
    dialog.setAttribute("aria-labelledby", "cell-dialog-title");
    document.body.append(dialog);
    function syncMode() {
        for (const name of ["pickup", "destination"]) {
            form.querySelector(`[data-location="${name}"]`).textContent = selections[name]?.label
                ?? (name === "pickup" ? "Elegir recogida en el plano" : "Elegir destino en el plano");
        }
    }
    for (const name of ["pickup", "destination"]) {
        const button = form.querySelector(`[data-location="${name}"]`);
        button.disabled = false;
        button.addEventListener("click", async () => {
            try {
                zones = await getZones(warehouse.id);
                dialog.querySelector("h2").textContent = name === "pickup" ? "Punto de recogida" : "Punto de entrega";
                drawPlan(dialog.querySelector(".live-map"), warehouse, zones, [], [], (cell, label) => {
                    selections[name] = { cell, label };
                    syncMode();
                    dialog.close();
                }, selections[name]?.cell);
                dialog.showModal();
            } catch (error) { form.querySelector("#form-message").textContent = error.message; }
        });
    }
    syncMode();
    return {
        refresh: async () => { zones = await getZones(warehouse.id); },
        syncMode: () => { selections.pickup = selections.destination = null; syncMode(); },
        set(task) {
            selections.pickup = task.pickupCell && { cell: task.pickupCell, label: task.pickup };
            selections.destination = task.destinationCell && { cell: task.destinationCell, label: task.destination };
            syncMode();
        },
        read() {
            const { pickup, destination } = selections;
            if (!pickup || !destination) throw new Error("Elige la recogida y el destino en el plano.");
            if (isShelf(pickup.cell, zones) || isShelf(destination.cell, zones)) throw new Error("El plano ha cambiado. Elige dos celdas transitables.");
            return { pickup: pickup.label.slice(0, 60), destination: destination.label.slice(0, 60),
                route: { pickupCell: pickup.cell, destinationCell: destination.cell } };
        }
    };
}
