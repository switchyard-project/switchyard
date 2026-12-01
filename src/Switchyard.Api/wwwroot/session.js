let csrf;
export async function csrfToken() {
    if (!csrf) {
        const response = await fetch("/api/auth/csrf", { cache: "no-store" });
        if (!response.ok) throw new Error("No se pudo preparar la sesión. Recarga la página.");
        csrf = (await response.json()).token;
    }
    return csrf;
}
export function resetCsrf() { csrf = null; }
const onLoginPage = location.pathname === "/login.html";
export const session = onLoginPage ? null : await fetch("/api/auth/me", { cache: "no-store" })
    .then(async response => {
        if (response.status === 401) { location.replace("/login.html"); return null; }
        if (!response.ok) throw new Error("No se pudo consultar la sesión.");
        return response.json();
    }).catch(() => {
        const message = document.createElement("p"); message.className = "list-error";
        message.textContent = "No se pudo contactar con el servidor. Recarga la página para reintentar.";
        document.querySelector("main")?.prepend(message); return null;
    });

if (session) {
    document.documentElement.dataset.role = session.role;
    const controls = document.createElement("div"); controls.className = "session-controls";
    const label = document.createElement("span");
    label.textContent = `${session.name} · ${{ admin: "Administrador", manager: "Gestor", employee: "Empleado" }[session.role]}`;
    controls.append(label);
    if (session.role === "admin") {
        const users = document.createElement("a"); users.href = "/users.html"; users.textContent = "Usuarios"; controls.append(users);
    }
    const logout = document.createElement("button"); logout.type = "button"; logout.textContent = "Salir";
    logout.addEventListener("click", async () => {
        try {
            const response = await fetch("/api/auth/logout", { method: "POST", headers: { "X-CSRF-TOKEN": await csrfToken() } });
            if (!response.ok) throw new Error("No se pudo cerrar la sesión. Inténtalo otra vez.");
            location.replace("/login.html");
        } catch (error) { label.textContent = error.message; }
    });
    controls.append(logout); document.querySelector(".topbar")?.append(controls);
    if (session.role !== "admin" && location.pathname === "/users.html") location.replace("/");
    if (session.role === "employee" && location.pathname === "/design.html")
        location.replace(`/warehouse.html${location.search}`);
    import("./notifications.js").then(module => module.startNotifications(session));
}
