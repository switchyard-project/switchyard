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
export let session = null;
let pendingRefresh;
let controls;
const onLoginPage = location.pathname === "/login.html";
const roles = { admin: "Administrador", manager: "Gestor", employee: "Empleado" };

export function canManageWarehouse(warehouseId) {
    return session?.role === "admin"
        || session?.role === "manager" && session.warehouseIds.includes(warehouseId);
}

function applySession() {
    document.documentElement.dataset.role = session.role;
    if (controls) {
        controls.querySelector("[data-session-label]").textContent = `${session.name} · ${roles[session.role]}`;
        controls.querySelector("[data-users-link]").hidden = session.role !== "admin";
    }
    const warehouseId = Number(new URLSearchParams(location.search).get("warehouse"));
    document.documentElement.dataset.canManageWarehouse = String(canManageWarehouse(warehouseId));
    for (const link of document.querySelectorAll('a[data-warehouse-link]')) {
        if (new URL(link.href).pathname === "/design.html") link.hidden = !canManageWarehouse(warehouseId);
    }
    if (session.role !== "admin" && location.pathname === "/users.html") location.replace("/");
    if (warehouseId > 0 && session.role !== "admin" && !session.warehouseIds.includes(warehouseId)) {
        location.replace("/");
    } else if (location.pathname === "/design.html" && !canManageWarehouse(warehouseId)) {
        location.replace(`/warehouse.html${location.search}`);
    }
    document.dispatchEvent(new CustomEvent("sessionchange", { detail: session }));
}

export function refreshSession() {
    if (onLoginPage) return Promise.resolve(null);
    if (pendingRefresh) return pendingRefresh;
    pendingRefresh = readSession().finally(() => { pendingRefresh = null; });
    return pendingRefresh;
}

async function readSession() {
    const response = await fetch("/api/auth/me", { cache: "no-store", signal: AbortSignal.timeout(10000) });
    if (response.status === 401) {
        session = null;
        location.replace("/login.html");
        return null;
    }
    if (!response.ok) throw new Error("No se pudo consultar la sesión.");
    const current = await response.json();
    if (JSON.stringify(current) !== JSON.stringify(session)) {
        session = current;
        applySession();
    }
    return session;
}

await refreshSession().catch(() => {
    const message = document.createElement("p"); message.className = "list-error";
    message.textContent = "No se pudo contactar con el servidor. Recarga la página para reintentar.";
    document.querySelector("main")?.prepend(message);
});

if (session) {
    controls = document.createElement("div"); controls.className = "session-controls";
    const label = document.createElement("span"); label.dataset.sessionLabel = "";
    const users = document.createElement("a"); users.href = "/users.html"; users.textContent = "Usuarios";
    if (location.pathname === "/users.html") users.setAttribute("aria-current", "page");
    users.dataset.usersLink = "";
    const logout = document.createElement("button"); logout.type = "button"; logout.textContent = "Salir";
    logout.addEventListener("click", async () => {
        try {
            const response = await fetch("/api/auth/logout", { method: "POST", headers: { "X-CSRF-TOKEN": await csrfToken() } });
            if (!response.ok) throw new Error("No se pudo cerrar la sesión. Inténtalo otra vez.");
            location.replace("/login.html");
        } catch (error) { label.setAttribute("role", "alert"); label.textContent = error.message; }
    });
    controls.append(label, users, logout);
    document.querySelector("#theme-toggle")?.before(controls);
    applySession();
    import("./notifications.js").then(module => module.startNotifications(session));
    const refreshVisibleSession = () => {
        if (!document.hidden) refreshSession().catch(() => { /* Keep the last view; API permissions remain authoritative. */ });
    };
    document.addEventListener("visibilitychange", refreshVisibleSession);
    window.addEventListener("focus", refreshVisibleSession);
    setInterval(refreshVisibleSession, 5000);
}
