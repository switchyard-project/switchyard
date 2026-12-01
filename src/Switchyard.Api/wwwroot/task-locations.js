import { getZones } from "./warehouse-api.js";
import { zoneAccessCell } from "./warehouse-geometry.js";

const kinds = { shelf: "estantería", dock: "bahía", charging: "punto de carga" };

export function mountTaskLocations(form, warehouse) {
    const mode = form.elements.locationMode;
    const zoneFields = form.querySelector("#task-zone-fields");
    const manualFields = form.querySelector("#task-manual-fields");
    const note = form.querySelector("#task-location-note");
    const selectors = [form.elements.pickupZone, form.elements.destinationZone];
    let locations = new Map();
    let signature = "";
    let hasUsableZones = false;
    let hasEdited = false;

    function syncMode() {
        mode.options[0].disabled = !hasUsableZones;
        if (!hasUsableZones) mode.value = "manual";
        const useZones = mode.value === "zones";
        zoneFields.hidden = zoneFields.disabled = !useZones;
        manualFields.hidden = manualFields.disabled = useZones;
    }

    async function refresh() {
        let zones;
        try {
            zones = await getZones(warehouse.id);
        } catch {
            note.textContent = "No se pudo actualizar la lista de zonas. Puedes usar la entrada manual.";
            return;
        }

        const nextSignature = JSON.stringify(zones);
        if (signature !== nextSignature) {
            signature = nextSignature;
            locations = new Map(zones.map(zone => [String(zone.id), {
                name: zone.name, kind: kinds[zone.kind], cell: zoneAccessCell(zone, warehouse, zones)
            }]));
            const previouslyUsable = hasUsableZones;
            hasUsableZones = [...locations.values()].some(location => location.cell);
            for (const select of selectors) {
                const previous = select.value;
                const options = [new Option("Elige una zona", "")];
                for (const [id, location] of locations) {
                    const option = new Option(
                        `${location.name} · ${location.kind}${location.cell ? "" : " (sin acceso)"}`, id);
                    option.disabled = !location.cell;
                    options.push(option);
                }
                select.replaceChildren(...options);
                if (locations.get(previous)?.cell) select.value = previous;
            }
            if (!previouslyUsable && hasUsableZones && !hasEdited) mode.value = "zones";
            syncMode();
        }
        note.textContent = hasUsableZones ? "" : "Dibuja una zona accesible en el plano para elegirla aquí.";
    }

    function read(data) {
        if (data.get("locationMode") === "zones") {
            const pickup = locations.get(data.get("pickupZone"));
            const destination = locations.get(data.get("destinationZone"));
            if (!pickup?.cell || !destination?.cell) throw new Error("Elige dos zonas accesibles del plano.");
            return {
                pickup: pickup.name, destination: destination.name,
                route: { pickupCell: pickup.cell, destinationCell: destination.cell }
            };
        }
        return { pickup: data.get("pickup"), destination: data.get("destination"), route: readManualRoute(data) };
    }

    mode.addEventListener("change", syncMode);
    form.addEventListener("input", () => { hasEdited = true; });
    syncMode();
    return { refresh, read, syncMode };
}

function readManualRoute(data) {
    const coordinates = ["pickupRow", "pickupColumn", "destinationRow", "destinationColumn"]
        .map(name => data.get(name));
    if (coordinates.every(value => value === "")) return {};
    if (coordinates.some(value => value === "")) {
        throw new Error("Indica la fila y la columna de la recogida y del destino.");
    }
    const [pickupRow, pickupColumn, destinationRow, destinationColumn] = coordinates.map(Number);
    return {
        pickupCell: { row: pickupRow, column: pickupColumn },
        destinationCell: { row: destinationRow, column: destinationColumn }
    };
}
