import { shelfAccessCells, zoneContainsCell, zoneTypes } from "./warehouse-geometry.js";

const ns = "http://www.w3.org/2000/svg";
const cellSize = 36;
function element(name, attributes = {}, text) {
    const node = document.createElementNS(ns, name);
    for (const [key, value] of Object.entries(attributes)) node.setAttribute(key, value);
    if (text !== undefined) node.textContent = text;
    return node;
}
function cellRectangle(cell, className) {
    return element("rect", { x: (cell.column - 1) * cellSize + 2, y: (cell.row - 1) * cellSize + 2,
        width: cellSize - 4, height: cellSize - 4, rx: 7, class: className });
}
const sameCell = (left, right) => left?.row === right?.row && left?.column === right?.column;
export const robotColor = index => ["var(--accent)", "var(--info-text)", "var(--warning-text)"][index % 3];

export const isShelf = (cell, zones) => zones.some(zone => zone.kind === "shelf" && zoneContainsCell(zone, cell));
const cellLabel = (cell, zone) => `${zone?.name ?? "Pasillo"} (${cell.row}, ${cell.column})`;

function closestAccessCell(cell, accessCells) {
    const distance = access => Math.abs(cell.row - access.row) + Math.abs(cell.column - access.column);
    return accessCells.reduce((closest, access) => distance(access) < distance(closest) ? access : closest);
}

const labelMeasure = document.createElement("canvas").getContext("2d");
const labelFont = 13;

function zoneLabelLines(name, width, fontSize = labelFont) {
    labelMeasure.font = `600 ${fontSize}px system-ui`;
    const lines = [];
    let line = "";
    for (const word of name.split(/\s+/)) {
        const next = line ? `${line} ${word}` : word;
        if (labelMeasure.measureText(next).width <= width) { line = next; continue; }
        if (!line || lines.length || labelMeasure.measureText(word).width > width) return null;
        lines.push(line);
        line = word;
    }
    return [...lines, line];
}

// Choose the widest free run of cells so text never covers a robot, route or destination.
function zoneLabelSpace(zone, occupied) {
    let best = null, hasMarker = false;
    for (let row = zone.startRow; row < zone.startRow + zone.rows; row++) {
        let length = 0;
        for (let column = zone.startColumn; column < zone.startColumn + zone.columns; column++) {
            if (occupied.has(`${row},${column}`)) {
                hasMarker = true;
                length = 0;
                continue;
            }
            length++;
            if (!best || length > best.length) {
                best = { row, start: column - length + 1, length };
            }
        }
    }
    return best && { ...best, canRotate: !hasMarker && zone.rows > zone.columns };
}

function updateZoneKey(container, zones) {
    let key = container.nextElementSibling;
    if (!key?.classList.contains("plan-zone-key")) {
        if (!zones.length) return;
        key = document.createElement("details");
        key.className = "plan-zone-key";
        const summary = document.createElement("summary");
        summary.textContent = "Nombres de las zonas";
        key.append(summary, document.createElement("ol"));
        container.after(key);
    }
    key.hidden = zones.length === 0;
    const signature = JSON.stringify(zones);
    if (key.dataset.zones === signature) return;
    key.dataset.zones = signature;
    key.querySelector("ol").replaceChildren(...zones.map(zone => {
        const item = document.createElement("li");
        const name = document.createElement("strong");
        name.textContent = zone.name;
        item.append(name, ` · ${zoneTypes[zone.kind].label} · F${zone.startRow}, C${zone.startColumn}`);
        return item;
    }));
}

export function drawPlan(container, warehouse, zones, robots = [], routes = [], onChoose = null, selected = null, shelfAccess = true, robotSelection = null) {
    const svg = element("svg", { viewBox: `0 0 ${warehouse.columns * cellSize} ${warehouse.rows * cellSize}`,
        role: onChoose || robotSelection ? "group" : "img", "aria-label": `Plano de ${warehouse.name}` });
    const floor = element("g");
    const controls = onChoose ? element("g") : null;
    const shelves = onChoose ? zones.filter(zone => zone.kind === "shelf") : [];
    const accessByShelf = new Map(shelves.map(shelf => [shelf.id, shelfAccessCells(shelf, warehouse, shelves)]));
    let focusCell = null;
    for (let row = 1; row <= warehouse.rows; row++) for (let column = 1; column <= warehouse.columns; column++) {
        const cell = { row, column };
        floor.append(cellRectangle(cell, "floor"));
        if (!controls) continue;

        const zone = zones.find(area => zoneContainsCell(area, cell));
        const access = shelfAccess && zone?.kind === "shelf" ? accessByShelf.get(zone.id) : null;
        if (access?.length === 0) continue;

        const control = element("g", { class: "cell-control" });
        // Keep the full cell clickable, including the gaps around its rounded highlight.
        control.append(element("rect", { x: (column - 1) * cellSize, y: (row - 1) * cellSize,
            width: cellSize, height: cellSize, class: "cell-hit" }), cellRectangle(cell, "cell-highlight"));
        controls.append(control);
        const targetCell = access ? closestAccessCell(cell, access) : cell;
        const label = cellLabel(targetCell, zone);
        control.setAttribute("role", "button");
        control.setAttribute("aria-pressed", String(selected !== null && sameCell(targetCell, selected)));
        control.setAttribute("tabindex", focusCell ? "-1" : "0");
        control.setAttribute("aria-label", access ? `${zone.name}. Fila ${row}, columna ${column}. Acceso ${targetCell.row}, ${targetCell.column}.`
            : `Fila ${row}, columna ${column}. ${label}`);
        control.dataset.row = row;
        control.dataset.column = column;
        focusCell ??= control;

        const choose = () => onChoose(targetCell, label);
        control.addEventListener("click", choose);
        control.addEventListener("keydown", event => {
            if (["Enter", " "].includes(event.key)) {
                event.preventDefault();
                choose();
                return;
            }
            const delta = { ArrowUp: [-1, 0], ArrowDown: [1, 0], ArrowLeft: [0, -1], ArrowRight: [0, 1] }[event.key];
            if (!delta) return;
            event.preventDefault();
            const target = svg.querySelector(`[data-row="${row + delta[0]}"][data-column="${column + delta[1]}"]`);
            if (target) { focusCell.setAttribute("tabindex", "-1"); target.setAttribute("tabindex", "0"); target.focus(); focusCell = target; }
        });
    }
    svg.append(floor);
    const decoration = element("g", { "pointer-events": "none", "aria-hidden": "true" });
    const labels = element("g", { class: "zone-labels" });
    const markedCells = [...robots.map(robot => robot.position), selected,
        ...routes.flatMap(route => [...(route.cells ?? []), route.target])];
    const occupied = new Set(markedCells.filter(Boolean).map(cell => `${cell.row},${cell.column}`));
    for (const [index, zone] of zones.entries()) {
        const x = (zone.startColumn - 1) * cellSize + 3, y = (zone.startRow - 1) * cellSize + 3;
        decoration.append(element("rect", { x, y, width: zone.columns * cellSize - 6, height: zone.rows * cellSize - 6, rx: 8, class: zone.kind }));
        if (zone.kind === "shelf") {
            for (let shelfRow = 0; shelfRow < zone.rows; shelfRow++) {
                decoration.append(element("rect", { x: x + 7, y: y + shelfRow * cellSize + 10,
                    width: Math.max(8, zone.columns * cellSize - 20), height: 12, rx: 3,
                    fill: "var(--shelf-pattern)", stroke: "var(--shelf-line)", "stroke-width": .5 }));
            }
        }
        const space = zoneLabelSpace(zone, occupied);
        if (!space) continue;
        const centerX = (space.start - 1 + space.length / 2) * cellSize;
        let centerY = (space.row - .5) * cellSize;
        const text = element("text", { style: `--label-background: var(--${zone.kind}-fill); font-size: ${labelFont}px` });
        let lines = zoneLabelLines(zone.name, space.length * cellSize - 12);
        if (!lines && space.canRotate) {
            lines = zoneLabelLines(zone.name, zone.rows * cellSize - 12);
            if (lines) {
                centerY = y + (zone.rows * cellSize - 6) / 2;
                text.setAttribute("transform", `rotate(-90 ${centerX} ${centerY})`);
            }
        }
        if (!lines) {
            lines = zoneLabelLines(zone.name, space.length * cellSize - 8, 11.5);
            if (lines) text.style.fontSize = "11.5px";
            else lines = [String(index + 1)];
        }
        const firstY = centerY - (lines.length - 1) * 7 + 4;
        lines.forEach((line, i) => text.append(element("tspan", { x: centerX, y: firstY + i * 14 }, line)));
        labels.append(text);
    }
    let drawnRoutes = 0;
    const paths = element("g", { class: "route-layer" });
    const bodies = element("g", { class: "robot-layer" });
    for (const [index, robot] of robots.entries()) {
        if (!robot.position) continue;
        const color = robotColor(index);
        const route = routes.find(route => route.robotId === robot.id);
        const path = route?.cells;
        const routeGroup = element("g");
        if (robotSelection?.id && robotSelection.id !== robot.id) routeGroup.classList.add("other-route");
        if (robotSelection?.id === robot.id) routeGroup.classList.add("selected-route");
        paths.append(routeGroup);
        if (route?.target) {
            const destination = element("g", { class: "route-destination", style: `--robot-color: ${color}` });
            destination.append(element("title", {}, `${robot.name ?? robot.id} · ${route.targetLabel}`));
            destination.append(cellRectangle(route.target, "route-target"));
            routeGroup.append(destination);
        }
        // Only draw a complete prediction from this robot to its current task target.
        if (path?.length > 1 && sameCell(path[0], robot.position) && sameCell(path.at(-1), route.target)) {
            drawnRoutes++;
            const line = element("polyline", { class: "route", style: `--robot-color: ${color}`,
                points: path.map(cell => `${(cell.column - .5) * cellSize},${(cell.row - .5) * cellSize}`).join(" ") });
            line.append(element("title", {}, `${robot.name ?? robot.id} · ${route.targetLabel}`));
            routeGroup.append(line);
            const end = path.at(-1), previous = path.at(-2);
            const angle = Math.atan2(end.row - previous.row, end.column - previous.column) * 180 / Math.PI;
            routeGroup.append(element("path", { class: "route-arrow", style: `--robot-color: ${color}`,
                d: "M -7 -5 L 1 0 L -7 5", transform: `translate(${(end.column - .5) * cellSize} ${(end.row - .5) * cellSize}) rotate(${angle})` }));
        }
        const x = (robot.position.column - 1) * cellSize, y = (robot.position.row - 1) * cellSize;
        const body = element("g", { style: `--robot-color: ${color}` });
        body.append(element("title", {}, `${robot.name ?? robot.id}: fila ${robot.position.row}, columna ${robot.position.column}`));
        body.append(cellRectangle(robot.position, "robot-outline"));
        body.append(element("image", { href: "/assets/robot.svg", x: x + 6, y: y + 4, width: 24, height: 24 }));
        body.append(element("text", { x: x + 18, y: y + 33, class: "robot-name" }, (robot.name ?? robot.id).slice(0, 10)));
        if (robotSelection) {
            body.dataset.robotId = robot.id;
            body.setAttribute("role", "button");
            body.setAttribute("tabindex", "0");
            body.setAttribute("aria-label", `${robot.name ?? robot.id}, fila ${robot.position.row}, columna ${robot.position.column}`);
            body.setAttribute("aria-pressed", String(robotSelection.id === robot.id));
            body.addEventListener("click", () => robotSelection.select(robot.id));
            body.addEventListener("keydown", event => {
                if (event.key !== "Enter" && event.key !== " ") return;
                event.preventDefault();
                robotSelection.select(robot.id);
            });
        }
        bodies.append(body);
    }
    decoration.append(paths, labels);
    if (selected) decoration.append(cellRectangle(selected, "selection"));
    svg.append(decoration);
    if (robotSelection) svg.append(bodies);
    else decoration.append(bodies);
    if (controls) svg.append(controls);
    container.replaceChildren(svg);
    updateZoneKey(container, zones);
    return drawnRoutes;
}
