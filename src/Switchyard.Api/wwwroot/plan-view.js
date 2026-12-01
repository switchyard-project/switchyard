const ns = "http://www.w3.org/2000/svg";
const cellSize = 36;
function element(name, attributes = {}, text) {
    const node = document.createElementNS(ns, name);
    for (const [key, value] of Object.entries(attributes)) node.setAttribute(key, value);
    if (text !== undefined) node.textContent = text;
    return node;
}
const inside = (cell, zone) => cell.row >= zone.startRow && cell.row < zone.startRow + zone.rows
    && cell.column >= zone.startColumn && cell.column < zone.startColumn + zone.columns;
export const isShelf = (cell, zones) => zones.some(zone => zone.kind === "shelf" && inside(cell, zone));
export const cellLabel = (cell, zones) => `${zones.find(zone => inside(cell, zone))?.name ?? "Pasillo"} (${cell.row}, ${cell.column})`;

// A read-only preview. Movement and collision checks always remain in the API.
function previewPath(start, goal, warehouse, zones, occupied) {
    const key = cell => `${cell.row},${cell.column}`;
    const queue = [start], previous = new Map([[key(start), null]]);
    for (let index = 0; index < queue.length; index++) {
        const cell = queue[index];
        if (key(cell) === key(goal)) {
            const path = [];
            for (let current = cell; current; current = previous.get(key(current))) path.unshift(current);
            return path;
        }
        for (const [dr, dc] of [[-1, 0], [0, 1], [1, 0], [0, -1]]) {
            const next = { row: cell.row + dr, column: cell.column + dc };
            if (next.row < 1 || next.column < 1 || next.row > warehouse.rows || next.column > warehouse.columns
                || previous.has(key(next)) || isShelf(next, zones) || occupied.has(key(next))) continue;
            previous.set(key(next), cell);
            queue.push(next);
        }
    }
    return [];
}

export function drawPlan(container, warehouse, zones, robots = [], tasks = [], onChoose = null, selected = null) {
    const svg = element("svg", { viewBox: `0 0 ${warehouse.columns * cellSize} ${warehouse.rows * cellSize}`,
        role: onChoose ? "group" : "img", "aria-label": `Plano de ${warehouse.name}` });
    const floor = element("g");
    let focusCell = null;
    for (let row = 1; row <= warehouse.rows; row++) for (let column = 1; column <= warehouse.columns; column++) {
        const cell = { row, column };
        const tile = element("rect", { x: (column - 1) * cellSize + 2, y: (row - 1) * cellSize + 2,
            width: cellSize - 4, height: cellSize - 4, rx: 7, class: "floor" });
        if (onChoose && !isShelf(cell, zones)) {
            tile.setAttribute("role", "button");
            tile.setAttribute("tabindex", focusCell ? "-1" : "0");
            tile.setAttribute("aria-label", `Fila ${row}, columna ${column}. ${cellLabel(cell, zones)}`);
            tile.dataset.row = row; tile.dataset.column = column;
            focusCell ??= tile;
            tile.addEventListener("click", () => onChoose(cell));
            tile.addEventListener("keydown", event => {
                if (["Enter", " "].includes(event.key)) { event.preventDefault(); onChoose(cell); }
                const delta = { ArrowUp: [-1, 0], ArrowDown: [1, 0], ArrowLeft: [0, -1], ArrowRight: [0, 1] }[event.key];
                if (!delta) return;
                event.preventDefault();
                const target = svg.querySelector(`[data-row="${row + delta[0]}"][data-column="${column + delta[1]}"]`);
                if (target) { focusCell.setAttribute("tabindex", "-1"); target.setAttribute("tabindex", "0"); target.focus(); focusCell = target; }
            });
        }
        floor.append(tile);
    }
    svg.append(floor);
    const decoration = element("g", { "pointer-events": "none", "aria-hidden": "true" });
    for (const zone of zones) {
        const x = (zone.startColumn - 1) * cellSize + 3, y = (zone.startRow - 1) * cellSize + 3;
        decoration.append(element("rect", { x, y, width: zone.columns * cellSize - 6, height: zone.rows * cellSize - 6, rx: 8, class: zone.kind }));
        if (zone.kind === "shelf") {
            for (let shelfRow = 0; shelfRow < zone.rows; shelfRow++) {
                decoration.append(element("rect", { x: x + 7, y: y + shelfRow * cellSize + 10,
                    width: Math.max(8, zone.columns * cellSize - 20), height: 12, rx: 3,
                    fill: "var(--shelf-pattern)", stroke: "var(--shelf-line)", "stroke-width": .5 }));
            }
        }
        decoration.append(element("text", { x: x + (zone.columns * cellSize - 6) / 2, y: y + 20 },
            zone.kind === "charging" ? "ϟ" : zone.columns > 2 ? zone.name.slice(0, 20) : zone.kind === "shelf" ? "" : "▣"));
    }
    for (const [index, robot] of robots.filter(robot => robot.position).entries()) {
        const task = tasks.find(task => task.robotId === robot.id && task.status === "assigned");
        if (task?.pickupCell) {
            const target = task.pickedUp ? task.destinationCell : task.pickupCell;
            const occupied = new Set(robots.filter(other => other.id !== robot.id && other.position).map(other => `${other.position.row},${other.position.column}`));
            const path = previewPath(robot.position, target, warehouse, zones, occupied);
            decoration.append(element("polyline", { class: "route", style: `stroke: ${["var(--accent)", "var(--info-text)", "var(--warning-text)"][index % 3]}`, points: path.map(cell => `${(cell.column - .5) * cellSize},${(cell.row - .5) * cellSize}`).join(" ") }));
        }
        const x = (robot.position.column - 1) * cellSize, y = (robot.position.row - 1) * cellSize;
        const body = element("g");
        body.append(element("title", {}, `${robot.name ?? robot.id}: fila ${robot.position.row}, columna ${robot.position.column}`));
        body.append(element("rect", { x: x + 7, y: y + 8, width: 22, height: 20, rx: 7, class: "robot-body" }));
        body.append(element("rect", { x: x + 12, y: y + 13, width: 12, height: 5, rx: 2, class: "robot-eye" }));
        decoration.append(body);
        decoration.append(element("text", { x: x + 18, y: y + 34, class: "robot-name" }, (robot.name ?? robot.id).slice(0, 10)));
    }
    if (selected) decoration.append(element("rect", { x: (selected.column - 1) * cellSize + 2,
        y: (selected.row - 1) * cellSize + 2, width: cellSize - 4, height: cellSize - 4, rx: 7, class: "selection" }));
    svg.append(decoration);
    container.replaceChildren(svg);
}
