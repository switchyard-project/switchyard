import { session } from "./session.js";
import { requestJson } from "./http-client.js";
const form = document.querySelector("#user-form");
let editing = null;
function reset() {
    editing = null;
    form.reset();
    form.elements.password.required = true;
    document.querySelector("#user-form-title").textContent = "Nueva cuenta";
}
async function refresh() {
    const [users, warehouses] = await Promise.all([requestJson("/api/users"), requestJson("/api/warehouses")]);
    const fieldset = document.querySelector("#user-warehouses");
    for (const label of fieldset.querySelectorAll("label")) label.remove();
    for (const warehouse of warehouses) {
        const label = document.createElement("label"), input = document.createElement("input");
        input.type = "checkbox"; input.name = "warehouse"; input.value = warehouse.id;
        label.append(input, document.createTextNode(warehouse.name)); fieldset.append(label);
    }
    document.querySelector("#users-list").replaceChildren(...users.map(user => {
        const article = document.createElement("article"); article.className = "task-row";
        const name = document.createElement("h3"); name.textContent = user.name;
        const description = document.createElement("p");
        description.textContent = `${user.email} · ${{ admin: "Administrador", manager: "Gestor", employee: "Empleado" }[user.role]} · ${user.active ? "Cuenta activa" : "Desactivada"}`;
        const button = document.createElement("button"); button.className = "secondary-button"; button.textContent = "Editar permisos";
        button.addEventListener("click", () => {
            editing = user.id;
            for (const key of ["name", "email", "role"]) form.elements[key].value = user[key];
            form.elements.password.required = false;
            form.elements.password.value = ""; form.elements.active.checked = user.active;
            for (const input of fieldset.querySelectorAll("input")) input.checked = user.warehouseIds.includes(Number(input.value));
            document.querySelector("#user-form-title").textContent = `Editar ${user.name}`; form.elements.name.focus();
        });
        article.append(name, description, button); return article;
    }));
}
form.addEventListener("submit", async event => {
    event.preventDefault();
    const data = new FormData(form), message = document.querySelector("#user-message");
    const button = form.querySelector('[type="submit"]'); button.disabled = true;
    message.dataset.state = "";
    try {
        await requestJson(`/api/users${editing ? `/${editing}` : ""}`, { method: editing ? "PUT" : "POST", headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ email: data.get("email"), name: data.get("name"), role: data.get("role"),
                password: data.get("password") || null, active: data.has("active"), warehouseIds: data.getAll("warehouse").map(Number) }) });
        message.dataset.state = "success";
        message.textContent = "Cuenta guardada. Los permisos se actualizan sin cerrar la sesión. Cambiar la contraseña o desactivar la cuenta sí retira el acceso."; reset(); await refresh();
    } catch (error) { message.textContent = error.message; message.dataset.state = "error"; }
    finally { button.disabled = false; }
});
document.querySelector("#new-user").addEventListener("click", reset);
reset();
if (session?.role === "admin") await refresh().catch(error => { document.querySelector("#user-message").textContent = error.message; });
