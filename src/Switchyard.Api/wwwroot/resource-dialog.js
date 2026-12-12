import { requestJson } from "./http-client.js";
import { session, canManageWarehouse } from "./session.js";

// All user-provided names are assigned as text or input values.
export function manageResource({ resource, warehouse = false, remove = false, validateName, onSaved }) {
    const noun = warehouse ? "almacén" : "robot";
    const title = `${remove ? "Eliminar" : "Editar"} ${noun}`;
    const dialog = document.createElement("dialog");
    dialog.className = "resource-dialog";
    dialog.setAttribute("aria-label", title);
    dialog.innerHTML = `<form><h2></h2><p class="resource-description"></p>
        <div class="resource-fields"><label>Nombre<input name="name" required maxlength="60" pattern=".*\\S.*"></label></div>
        <p class="form-message" role="status"></p><div class="actions">
        <button class="secondary-button" type="button">Cancelar</button>
        <button type="submit"></button></div></form>`;
    const form = dialog.querySelector("form");
    const fields = form.querySelector(".resource-fields");
    const name = form.elements.namedItem("name");
    const cancel = form.querySelector('[type="button"]');
    const submit = form.querySelector('[type="submit"]');
    const status = form.querySelector('[role="status"]');
    form.querySelector("h2").textContent = title;
    const label = resource.name ?? resource.id;
    form.querySelector(".resource-description").textContent = remove
        ? `¿Eliminar «${label}» (ID ${resource.id})? ${warehouse ? "Se retirarán sus zonas y permisos de acceso." : "Se retirarán su posición y sus credenciales."}`
        : `«${label}» · ID ${resource.id}`;
    if (remove) fields.remove();
    else {
        name.value = label;
        name.addEventListener("input", () => name.setCustomValidity(""));
        if (warehouse) {
            for (const [key, caption] of [["rows", "Filas"], ["columns", "Columnas"]]) {
                const field = document.createElement("label");
                field.textContent = caption;
                const input = document.createElement("input");
                input.type = "number"; input.name = key; input.min = 1; input.max = 50;
                input.required = true; input.value = resource[key];
                field.append(input); fields.append(field);
            }
        }
    }
    submit.className = remove ? "danger-button" : "primary-button";
    submit.textContent = remove ? title : "Guardar cambios";
    let saving = false;
    cancel.addEventListener("click", () => dialog.close());
    dialog.addEventListener("cancel", event => { if (saving) event.preventDefault(); });
    function checkAccess() {
        if (warehouse ? session?.role !== "admin" : !canManageWarehouse(resource.warehouseId)) dialog.close();
    }
    document.addEventListener("sessionchange", checkAccess);
    dialog.addEventListener("close", () => {
        document.removeEventListener("sessionchange", checkAccess);
        dialog.remove();
    }, { once: true });
    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (saving) return;
        if (!remove && validateName?.(name.value.trim())) {
            name.setCustomValidity("Ya existe un almacén con ese nombre."); name.reportValidity(); return;
        }
        const data = Object.fromEntries(new FormData(form));
        if (!remove) data.name = data.name.trim();
        if (warehouse && !remove) { data.rows = Number(data.rows); data.columns = Number(data.columns); }
        saving = true;
        for (const control of form.elements) control.disabled = true;
        status.textContent = "Guardando…";
        try {
            const url = `/api/${warehouse ? "warehouses" : "robots"}/${encodeURIComponent(resource.id)}`;
            await requestJson(url, remove ? { method: "DELETE" } : {
                method: "PUT", headers: { "Content-Type": "application/json" }, body: JSON.stringify(data)
            });
            dialog.close();
            await onSaved(remove ? `Se ha eliminado «${label}».` : `Cambios guardados en «${data.name}».`);
        } catch (error) {
            status.textContent = error.message; status.dataset.state = "error";
        } finally {
            saving = false;
            for (const control of form.elements) control.disabled = false;
        }
    });
    document.body.append(dialog);
    dialog.showModal();
    (remove ? cancel : name).focus();
}
