using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using MIP_MIPROFESOR.Models;
using MIP_MIPROFESOR.Services;

namespace MIP_MIPROFESOR.Controllers;

public class IaController : Controller
{
    private readonly IGroqChatService groqChatService;

    public IaController(IGroqChatService groqChatService)
    {
        this.groqChatService = groqChatService;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Responder(string? mensaje, string? historial)
    {
        if (mensaje == null || mensaje.Trim() == "")
            return Json(new ResultadoChatIA { codigo = 1 });

        if (mensaje.Length > 1000)
            return Json(new ResultadoChatIA { codigo = 2 });

        string idCuenta = HttpContext.Session.GetString("idUsuario") ?? "0";
        string nombreCuenta = HttpContext.Session.GetString("nombre") ?? "";
        string apellidoCuenta = HttpContext.Session.GetString("apellido") ?? "";
        string tipoCuenta = HttpContext.Session.GetString("tipoUsuario") ?? "";

        var mensajes = new List<MensajeGroq>();
        if (!string.IsNullOrWhiteSpace(historial))
        {
            List<MensajeGroq>? historialGuardado = JsonSerializer.Deserialize<List<MensajeGroq>>(historial);
            if (historialGuardado != null)
            {
                foreach (var item in historialGuardado.Take(12))
                {
                    if (item.role == "user" || item.role == "assistant")
                        mensajes.Add(item);
                }
            }
        }

        string contexto = crearContextoBD(int.Parse(idCuenta), nombreCuenta, apellidoCuenta, tipoCuenta, mensaje.Trim());
        mensajes.Add(new MensajeGroq { role = "system", content = contexto });
        mensajes.Add(new MensajeGroq { role = "user", content = mensaje.Trim() });

        string? respuesta = await groqChatService.ResponderAsync(mensajes);

        if (respuesta == null || respuesta == "")
            return Json(new ResultadoChatIA { codigo = 3 });

        return Json(new ResultadoChatIA { codigo = 0, respuesta = respuesta });
    }

    private static string crearContextoBD(int idUsuario, string nombre, string apellido, string tipo, string consulta)
    {
        BD bd = new BD();
        var texto = new StringBuilder();
        texto.Append("DATOS REALES DE LA SESIÓN ACTUAL:\n");
        texto.Append($"- Fecha actual: {DateTime.Today:dd/MM/yyyy} ({DateTime.Today.ToString("dddd")}). Mañana: {DateTime.Today.AddDays(1):dd/MM/yyyy}.\n");
        texto.Append($"- ID: {idUsuario}. Nombre: {nombre} {apellido}. Tipo de cuenta: {tipo}. Perfil propio: /Home/Perfil?id={idUsuario}.\n");

        if (idUsuario > 0)
        {
            Usuario perfil = bd.obtenerPerfil(idUsuario, idUsuario);
            texto.Append($"- Cuenta propia: {perfil.nombre} {perfil.apellido}, rol {perfil.tipoUsuario}, verificada: {perfil.verificado}.\n");
            if (perfil.descripcion != "") texto.Append("- Descripción propia: " + limpiarDescripcion(perfil.descripcion) + "\n");
            if (perfil.materias != "") texto.Append("- Materias propias: " + perfil.materias + "\n");
            if (perfil.niveles != "") texto.Append("- Niveles propios: " + perfil.niveles + "\n");
            if (perfil.modalidades != "") texto.Append("- Modalidades propias: " + perfil.modalidades + "\n");
            if (perfil.colegios != "") texto.Append("- Colegios propios: " + perfil.colegios + "\n");

            List<Usuario> amigos = bd.obtenerAmigos(idUsuario);
            if (amigos.Count > 0)
            {
                texto.Append("- Amigos: ");
                texto.Append(string.Join("; ", amigos.Select(amigo => $"{amigo.nombre} {amigo.apellido} (ID {amigo.id})")));
                texto.Append(".\n");
            }

            List<ClaseCalendario> clases = bd.obtenerCalendarioClases(idUsuario, DateTime.Today.AddMonths(-12), DateTime.Today.AddMonths(12));
            if (clases.Count > 0)
            {
                texto.Append("- Clases visibles:\n");
                foreach (var clase in clases.Take(40))
                {
                    texto.Append($"  · ID {clase.id}: {clase.materia}, {clase.fecha:dd/MM/yyyy HH:mm} a {clase.fechaFin:HH:mm}, estado {clase.estado}, con {clase.nombreOtro} {clase.apellidoOtro} (ID {clase.idOtroUsuario}, perfil /Home/Perfil?id={clase.idOtroUsuario}).\n");
                }
            }
            else
            {
                texto.Append("- Clases visibles: ninguna en el período consultado.\n");
            }

            if (tipo == "profesor")
            {
                AgendaProfesor agenda = bd.obtenerDisponibilidad(idUsuario);
                texto.Append("- Disponibilidad semanal propia: " + (agenda.franjas.Count == 0 ? "sin configurar." : "configurada.") + "\n");
            }

            ResultadoHistorial historial = bd.obtenerHistorialClases(idUsuario, idUsuario, 0, 20);
            if (historial.codigo == 0 && historial.clases.Count > 0)
            {
                texto.Append("- Historial propio: ");
                texto.Append(string.Join("; ", historial.clases.Take(20).Select(clase => $"{clase.materia} con {clase.nombreOtro} {clase.apellidoOtro}, {clase.estado}, {clase.fecha:dd/MM/yyyy}")));
                texto.Append(".\n");
            }
        }

        List<Usuario> usuariosBuscados = bd.buscarUsuarios(consulta.Trim());
        if (usuariosBuscados.Count == 0)
            usuariosBuscados = bd.buscarUsuarios("");

        if (usuariosBuscados.Count > 0)
        {
            texto.Append("- Usuarios visibles que pueden servir de contexto:\n");
            foreach (var usuario in usuariosBuscados.Take(20))
            {
                Usuario perfil = bd.obtenerPerfil(usuario.id, idUsuario);
                texto.Append($"  · ID {usuario.id}: {usuario.nombre} {usuario.apellido}, rol {usuario.tipoUsuario}, verificado: {usuario.verificado}, perfil /Home/Perfil?id={usuario.id}.");
                if (perfil.descripcion != "") texto.Append(" Descripción: " + limpiarDescripcion(perfil.descripcion) + ".");
                if (perfil.materias != "") texto.Append(" Materias: " + perfil.materias + ".");
                if (perfil.precioHora > 0) texto.Append($" Precio por hora: {perfil.precioHora}.");
                texto.Append("\n");
            }
        }

        texto.Append("Usá estos datos reales y no los modifiques: este asistente solo responde y orienta.\n");
        return texto.ToString();
    }

    private static string limpiarDescripcion(string html)
    {
        string texto = Regex.Replace(html, "<[^>]+>", " ");
        return WebUtility.HtmlDecode(texto).Replace("&nbsp;", " ").Trim();
    }
}
