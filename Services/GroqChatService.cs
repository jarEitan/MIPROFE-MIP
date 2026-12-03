using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace MIP_MIPROFESOR.Services
{
    public interface IGroqChatService
    {
        Task<string?> ResponderAsync(List<MensajeGroq> mensajes);
    }

    public class MensajeGroq
    {
        public string role { get; set; } = "";
        public string content { get; set; } = "";
    }

    public class GroqChatService : IGroqChatService
    {
        private readonly HttpClient httpClient;
        private readonly ILogger<GroqChatService> logger;
        private readonly string apiKey;
        private readonly string model;
        private readonly string endpoint;

        public GroqChatService(HttpClient httpClient, IConfiguration configuration, ILogger<GroqChatService> logger)
        {
            this.httpClient = httpClient;
            this.logger = logger;
            apiKey = configuration["Groq:ApiKey"]?.Trim() ?? "";
            model = configuration["Groq:Model"]?.Trim() ?? "openai/gpt-oss-20b";
            endpoint = configuration["Groq:Endpoint"]?.Trim() ?? "https://api.groq.com/openai/v1/chat/completions";
        }

        public async Task<string?> ResponderAsync(List<MensajeGroq> mensajes)
        {
            if (apiKey == "") return null;

            var mensajesApi = new List<object>
            {
                new { role = "system", content = GroqComandos.SystemPrompt }
            };

            foreach (var mensaje in mensajes)
            {
                mensajesApi.Add(new { role = mensaje.role, content = mensaje.content });
            }

            var payload = new
            {
                model,
                temperature = 0.4,
                max_completion_tokens = 700,
                messages = mensajesApi
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            try
            {
                using var response = await httpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    var error = await response.Content.ReadAsStringAsync();
                    logger.LogWarning("Groq respondió {Codigo}: {Respuesta}", (int)response.StatusCode, error);
                    return null;
                }

                var body = await response.Content.ReadAsStringAsync();
                using var documento = JsonDocument.Parse(body);
                var contenido = documento.RootElement
                    .GetProperty("choices")[0]
                    .GetProperty("message")
                    .GetProperty("content")
                    .GetString();

                return contenido?.Trim();
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "No se pudo consultar Groq para el chat.");
                return null;
            }
        }
    }
}
