using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using WebView2_WinUI3_Sample.Models;

namespace WebView2_WinUI3_Sample.Services
{
    public sealed class AiAssistantService
    {
        private readonly HttpClient _httpClient = new() { Timeout = TimeSpan.FromSeconds(45) };

        public async Task<string> AskAsync(
            string prompt,
            BrowserSettings settings,
            string? pageTitle,
            string? pageUrl,
            string? pageSnippet,
            string language)
        {
            if (string.IsNullOrWhiteSpace(settings.AiApiKey) || string.IsNullOrWhiteSpace(settings.AiEndpointUrl))
            {
                return BuildLocalDiagnosticReply(prompt, pageTitle, pageUrl, pageSnippet, language);
            }

            try
            {
                var systemMsg = language == "en"
                    ? $"You are Aura Browser's built-in assistant. Active tab: {pageTitle} ({pageUrl}). Snippet: {pageSnippet}"
                    : $"Ты встроенный ассистент Aura Browser. Активная вкладка: {pageTitle} ({pageUrl}). Фрагмент страницы: {pageSnippet}";

                var payload = new
                {
                    model = string.IsNullOrWhiteSpace(settings.AiModel) ? "gpt-4o-mini" : settings.AiModel,
                    messages = new object[]
                    {
                        new { role = "system", content = systemMsg },
                        new { role = "user", content = prompt }
                    },
                    temperature = 0.4
                };

                using var req = new HttpRequestMessage(HttpMethod.Post, settings.AiEndpointUrl);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.AiApiKey.Trim());
                req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                using var resp = await _httpClient.SendAsync(req);
                var raw = await resp.Content.ReadAsStringAsync();
                if (!resp.IsSuccessStatusCode)
                {
                    return $"API Error ({(int)resp.StatusCode}): {raw}";
                }

                using var doc = JsonDocument.Parse(raw);
                if (doc.RootElement.TryGetProperty("choices", out var choices) &&
                    choices.GetArrayLength() > 0 &&
                    choices[0].TryGetProperty("message", out var msg) &&
                    msg.TryGetProperty("content", out var content))
                {
                    return content.GetString() ?? string.Empty;
                }

                return raw;
            }
            catch (Exception ex)
            {
                return language == "en"
                    ? $"Request failed: {ex.Message}"
                    : $"Ошибка запроса к AI API: {ex.Message}";
            }
        }

        private static string BuildLocalDiagnosticReply(
            string prompt,
            string? pageTitle,
            string? pageUrl,
            string? pageSnippet,
            string language)
        {
            var sb = new StringBuilder();
            if (language == "en")
            {
                sb.AppendLine($"Active tab: {pageTitle ?? "New Tab"}");
                sb.AppendLine($"URL: {pageUrl ?? "aura://speeddial"}");
                if (!string.IsNullOrWhiteSpace(pageSnippet))
                {
                    sb.AppendLine();
                    sb.AppendLine("Extracted page excerpt:");
                    sb.AppendLine(pageSnippet.Length > 500 ? pageSnippet[..500] + "..." : pageSnippet);
                }
                sb.AppendLine();
                sb.Append("Tip: Add your OpenAI-compatible API key in Settings -> AI Assistant to enable full generative answers.");
            }
            else
            {
                sb.AppendLine($"Активная вкладка: {pageTitle ?? "Новая вкладка"}");
                sb.AppendLine($"Адрес: {pageUrl ?? "aura://speeddial"}");
                if (!string.IsNullOrWhiteSpace(pageSnippet))
                {
                    sb.AppendLine();
                    sb.AppendLine("Извлечённый фрагмент страницы:");
                    sb.AppendLine(pageSnippet.Length > 500 ? pageSnippet[..500] + "..." : pageSnippet);
                }
                sb.AppendLine();
                sb.Append("Подсказка: чтобы получать полноценные ответы нейросети, укажите API-ключ в Настройках -> AI Ассистент.");
            }

            return sb.ToString();
        }
    }
}
