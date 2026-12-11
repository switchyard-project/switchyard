import { requestJson } from "./http-client.js";

const robotsUrl = "/api/robots";
const errorMessages = {
    400: "Escribe un nombre entre 1 y 60 caracteres.",
    409: "El identificador ya se ha utilizado o el almacén ha dejado de existir."
};

function isPosition(value) {
    return value && [value.row, value.column].every(coordinate =>
        Number.isInteger(coordinate) && coordinate >= 1 && coordinate <= 50);
}

function isRobot(value) {
    return value !== null && typeof value === "object"
        && typeof value.id === "string" && /^[A-Z0-9][A-Z0-9_-]{0,31}$/.test(value.id)
        && typeof value.registeredAt === "string" && Number.isFinite(Date.parse(value.registeredAt))
        && (value.position == null || isPosition(value.position));
}

export async function getRobots(warehouseId = 1) {
    const robots = await requestJson(`${robotsUrl}?warehouseId=${warehouseId}`, {}, errorMessages);
    if (!Array.isArray(robots) || !robots.every(robot => isRobot(robot) && robot.warehouseId === warehouseId)) {
        throw new Error("La respuesta del servidor no contiene una lista de robots válida.");
    }
    return robots;
}

export async function setRobotPosition(id, row, column) {
    const position = await requestJson(`${robotsUrl}/${encodeURIComponent(id)}/position`, {
        method: "PUT",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ row, column })
    }, {
        400: "Elige una fila y una columna dentro del almacén.",
        404: "No se encontró ese robot. Actualiza la lista.",
        409: "Esa celda está ocupada o el robot está conectado. Solo se recolocan robots desconectados."
    });
    if (!isPosition(position) || position.row !== row || position.column !== column) {
        throw new Error("El servidor no devolvió la posición esperada.");
    }
    return position;
}

export async function registerRobot(name, warehouseId = 1) {
    const robot = await requestJson(robotsUrl, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ name, warehouseId })
    }, errorMessages);
    if (!isRobot(robot) || robot.warehouseId !== warehouseId || robot.name !== name.trim()) {
        throw new Error("El servidor no devolvió el registro esperado.");
    }
    return robot;
}

export async function setRobotControlMode(id, controlMode) {
    return requestJson(`${robotsUrl}/${encodeURIComponent(id)}/control-mode`, {
        method: "PUT", headers: { "Content-Type": "application/json" }, body: JSON.stringify({ controlMode })
    }, { 400: "Elige modo manual o automático.", 404: "No se encontró ese robot. Actualiza la lista." });
}
