import { setRobotPosition } from "./robot-api.js";

export function mountRobotPositionForm(warehouse, refresh) {
    const form = document.querySelector("#position-form");
    const select = form.elements.robotId;
    const row = form.elements.row;
    const column = form.elements.column;
    const button = form.querySelector("button");
    const message = document.querySelector("#position-message");
    let robots = [];
    let robotIds = "";
    let saving = false;
    row.max = warehouse.rows;
    column.max = warehouse.columns;

    function updateControls() {
        select.disabled = saving || robots.length === 0;
        row.disabled = column.disabled = button.disabled = saving || !select.value;
    }

    function update(records) {
        robots = records;
        const ids = records.map(robot => robot.id).join(",");
        if (ids !== robotIds) {
            const selected = select.value;
            select.replaceChildren(new Option("Elige un robot", ""),
                ...records.map(robot => new Option(robot.name ?? robot.id, robot.id)));
            if (records.some(robot => robot.id === selected)) select.value = selected;
            robotIds = ids;
        }
        updateControls();
    }

    select.addEventListener("change", () => {
        const position = robots.find(robot => robot.id === select.value)?.position;
        row.value = position?.row ?? "";
        column.value = position?.column ?? "";
        message.textContent = "";
        updateControls();
    });

    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (saving || !form.reportValidity()) return;

        const id = select.value;
        saving = true;
        message.textContent = "Guardando posición…";
        message.dataset.state = "";
        updateControls();
        try {
            const position = await setRobotPosition(id, row.valueAsNumber, column.valueAsNumber);
            message.textContent = `${robots.find(robot => robot.id === id)?.name ?? id} colocado en la fila ${position.row}, columna ${position.column}.`;
            message.dataset.state = "success";
            // A list request begun before the write may still return the previous position.
            await refresh();
            await refresh();
        } catch (error) {
            message.textContent = error.message;
            message.dataset.state = "error";
        } finally {
            saving = false;
            updateControls();
        }
    });

    return { update };
}
