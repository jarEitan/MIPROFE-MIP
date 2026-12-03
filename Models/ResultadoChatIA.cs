// codigo: 0 = respuesta ok, 1 = mensaje vacío, 2 = mensaje demasiado largo, 3 = Groq no pudo responder
public class ResultadoChatIA
{
    public int codigo { get; set; }
    public string? respuesta { get; set; }
}
