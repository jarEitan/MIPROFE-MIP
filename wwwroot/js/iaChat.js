function inicializarChatIa() {
    const chat = document.getElementById("chatIa");
    if (!chat) return;

    const botonAbrir = document.getElementById("botonAbrirChatIa");
    const botonCerrar = document.getElementById("botonCerrarChatIa");
    const panel = document.getElementById("panelChatIa");
    const formulario = document.getElementById("formularioChatIa");
    const campo = document.getElementById("campoMensajeChatIa");
    const mensajes = document.getElementById("mensajesChatIa");
    const botonEnviar = document.getElementById("botonEnviarChatIa");
    const token = formulario.querySelector("input[name='__RequestVerificationToken']")?.value;
    const historial = [];

    function abrirChat() {
        panel.hidden = false;
        botonAbrir.setAttribute("aria-expanded", "true");
        campo.focus();
    }

    function cerrarChat() {
        panel.hidden = true;
        botonAbrir.setAttribute("aria-expanded", "false");
        botonAbrir.focus();
    }

    function agregarBurbuja(texto, tipo) {
        const burbuja = document.createElement("div");
        burbuja.className = `burbujaChatIa ${tipo}`;

        const expresionLink = /\[([^\]]{1,100})\]\((\/Home\/Perfil\?id=\d+|\/Catalogo(?:\/Index)?|\/Home\/PanelControl(?:\?tab=(?:chat|clases|agenda))?)\)/g;
        let ultimoIndice = 0;
        let coincidencia;

        while ((coincidencia = expresionLink.exec(texto)) !== null) {
            burbuja.append(document.createTextNode(texto.slice(ultimoIndice, coincidencia.index)));

            const enlace = document.createElement("a");
            enlace.href = coincidencia[2];
            enlace.textContent = coincidencia[1];
            enlace.target = coincidencia[2].startsWith("/Home/Perfil") ? "_blank" : "_self";
            burbuja.appendChild(enlace);

            ultimoIndice = coincidencia.index + coincidencia[0].length;
        }

        burbuja.append(document.createTextNode(texto.slice(ultimoIndice)));
        mensajes.appendChild(burbuja);
        mensajes.scrollTop = mensajes.scrollHeight;
        return burbuja;
    }

    botonAbrir.addEventListener("click", () => panel.hidden ? abrirChat() : cerrarChat());
    botonCerrar.addEventListener("click", cerrarChat);

    campo.addEventListener("input", () => {
        campo.style.height = "auto";
        campo.style.height = `${Math.min(campo.scrollHeight, 120)}px`;
    });

    campo.addEventListener("keydown", evento => {
        if (evento.key === "Enter" && !evento.shiftKey) {
            evento.preventDefault();
            formulario.requestSubmit();
        }
    });

    formulario.addEventListener("submit", evento => {
        evento.preventDefault();
        const mensaje = campo.value.trim();
        if (mensaje === "") {
            campo.focus();
            return;
        }

        agregarBurbuja(mensaje, "usuario");
        historial.push({ role: "user", content: mensaje });
        campo.value = "";
        campo.style.height = "auto";
        botonEnviar.disabled = true;
        const cargando = agregarBurbuja("Escribiendo...", "ia cargando");

        fetch("/Ia/Responder", {
            method: "POST",
            headers: { "RequestVerificationToken": token || "" },
            body: new URLSearchParams({
                mensaje,
                historial: JSON.stringify(historial.slice(-12))
            })
        })
            .then(respuesta => respuesta.json())
            .then(datos => {
                cargando.remove();
                if (datos.codigo === 0) {
                    agregarBurbuja(datos.respuesta, "ia");
                    historial.push({ role: "assistant", content: datos.respuesta });
                } else if (datos.codigo === 1) {
                    agregarBurbuja("Escribí un mensaje antes de enviar.", "ia");
                } else if (datos.codigo === 2) {
                    agregarBurbuja("El mensaje es demasiado largo.", "ia");
                } else {
                    agregarBurbuja("Ahora no pude responder. Intentá de nuevo en unos segundos.", "ia");
                }
            })
            .catch(() => {
                cargando.remove();
                agregarBurbuja("No pude conectar con el asistente.", "ia");
            })
            .finally(() => {
                botonEnviar.disabled = false;
                campo.focus();
            });
    });
}

document.addEventListener("DOMContentLoaded", inicializarChatIa);
