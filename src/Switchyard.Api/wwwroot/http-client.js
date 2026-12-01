import { csrfToken, session } from "./session.js";
const timeoutMilliseconds = 10000;

export async function requestJson(url, options = {}, errorMessages = {}) {
    if (!session) throw new Error("Inicia sesión para continuar.");
    if (options.method && options.method !== "GET")
        options = { ...options, headers: { ...options.headers, "X-CSRF-TOKEN": await csrfToken() } };
    const controller = new AbortController();
    const timeout = setTimeout(() => controller.abort(), timeoutMilliseconds);

    try {
        const response = await fetch(url, { ...options, cache: "no-store", signal: controller.signal });
        if (response.status === 401) location.replace("/login.html");
        if (response.status === 403) throw new Error("No tienes permiso para realizar esta acción en este almacén.");
        if (!response.ok) {
            const problem = await response.json().catch(() => ({}));
            throw new Error(errorMessages[response.status] ?? problem.title
                ?? `El servidor respondió con un error (HTTP ${response.status}).`);
        }
        return response.status === 204 ? null : await response.json();
    } catch (error) {
        if (error.name === "AbortError") {
            throw new Error("El servidor no respondió en 10 segundos.");
        }
        if (error instanceof TypeError) {
            throw new Error("No se pudo contactar con el servidor. Comprueba la conexión.");
        }
        if (error instanceof SyntaxError) {
            throw new Error("La respuesta del servidor no se puede interpretar.");
        }
        throw error;
    } finally {
        clearTimeout(timeout);
    }
}
