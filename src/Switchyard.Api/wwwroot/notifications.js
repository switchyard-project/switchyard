export async function startNotifications(session) {
    const warehouseId = Number(new URLSearchParams(location.search).get("warehouse"));
    if (!Number.isSafeInteger(warehouseId) || warehouseId < 1) return;
    let warehouseName;
    try {
        const response = await fetch(`/api/warehouses/${warehouseId}`, { cache: "no-store" });
        if (!response.ok) return;
        warehouseName = (await response.json()).name;
    } catch { return; }
    const stack = document.createElement("aside"); stack.className = "toast-stack";
    stack.setAttribute("aria-live", "polite"); stack.setAttribute("aria-label", "Avisos de robots");
    document.body.append(stack);
    const storageKey = `switchyard.events.${session.id}.${warehouseId}`;
    let cursor = 0, loading = false, initialized = false;
    try { cursor = Number(sessionStorage.getItem(storageKey)) || 0; } catch { /* Storage is optional. */ }
    async function refresh() {
        if (loading || document.hidden) return;
        loading = true;
        try {
            const response = await fetch(`/api/warehouses/${warehouseId}/events?after=${initialized ? cursor : 0}`, { cache: "no-store" });
            if (!response.ok) return;
            const events = await response.json();
            const first = !initialized;
            initialized = true;
            for (const event of events) {
                const text = `${warehouseName} · ${event.robotName}${event.taskId ? ` · Tarea #${event.taskId}` : ""}: ${event.message}`;
                const list = document.querySelector("#event-list");
                if (list) { const item = document.createElement("li"); item.textContent = `${new Date(event.createdAt).toLocaleTimeString("es-ES")} · ${text}`; list.prepend(item); while (list.children.length > 20) list.lastChild.remove(); }
                if (!first) {
                    const toast = document.createElement("div"); toast.className = "toast"; toast.dataset.kind = event.kind;
                    const close = document.createElement("button"); close.type = "button"; close.textContent = "×"; close.setAttribute("aria-label", "Cerrar aviso");
                    close.addEventListener("click", () => toast.remove());
                    const message = document.createElement("p"); message.textContent = text; toast.append(close, message); stack.append(toast);
                    while (stack.children.length > 3) stack.firstChild.remove();
                    setTimeout(() => toast.remove(), 15000);
                }
                cursor = Math.max(cursor, event.id);
            }
            try { sessionStorage.setItem(storageKey, String(cursor)); } catch { /* Storage is optional. */ }
        } catch { /* The page shows its own connection state. */ }
        finally { loading = false; }
    }
    refresh(); setInterval(refresh, 2000);
}
