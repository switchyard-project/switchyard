import { csrfToken, resetCsrf } from "./session.js";
const form = document.querySelector("#login-form");
form.addEventListener("submit", async event => {
    event.preventDefault();
    const button = form.querySelector("button"); button.disabled = true;
    const message = document.querySelector("#login-message"); message.textContent = "Entrando…";
    try {
        const response = await fetch("/api/auth/login", { method: "POST",
            headers: { "Content-Type": "application/json", "X-CSRF-TOKEN": await csrfToken() },
            body: JSON.stringify(Object.fromEntries(new FormData(form))) });
        if (!response.ok) {
            if (response.status === 429) throw new Error("Demasiados intentos. Espera un minuto y vuelve a probar.");
            throw new Error((await response.json()).title ?? "No se pudo iniciar sesión.");
        }
        resetCsrf(); location.replace("/");
    } catch (error) { message.textContent = error.message; }
    finally { button.disabled = false; }
});
