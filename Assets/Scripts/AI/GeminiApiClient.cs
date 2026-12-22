using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>Gemini generateContent client for the shop and the editor connection test.</summary>
public sealed 
    class GeminiApiClient
{
    private const string DefaultModel = "gemini-3.5-flash-lite";
    private readonly string apiKey;
    private readonly string model;
    private readonly int timeoutSeconds;

    public GeminiApiClient(string apiKey, string model = DefaultModel, int timeoutSeconds = 30)
    {
        this.apiKey = apiKey;
        this.model = string.IsNullOrWhiteSpace(model) ? DefaultModel : model;
        this.timeoutSeconds = Math.Max(1, timeoutSeconds);
    }

    public static GeminiApiClient FromLocalKeyFile(string path, string model = DefaultModel)
    {
        if (!Application.isEditor) { var buildKey = Path.Combine(Path.GetDirectoryName(Application.dataPath), "GeminiApiKey.txt"); if (File.Exists(buildKey)) path = buildKey; }
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("Укажите путь к файлу API-ключа.", nameof(path));
        if (!File.Exists(path)) throw new FileNotFoundException("Файл Gemini API-ключа не найден.", path);
        return new GeminiApiClient(File.ReadAllText(path, Encoding.UTF8).Trim(), model);
    }

    public Task<GeminiResult> GenerateAsync(string prompt, bool dialogue = false, CancellationToken cancellation = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey)) return Task.FromResult(GeminiResult.Failure("Gemini API-ключ не настроен."));
        if (string.IsNullOrWhiteSpace(prompt)) return Task.FromResult(GeminiResult.Failure("Текст запроса пуст."));
        return SendAsync(prompt, dialogue, cancellation);
    }

    private async Task<GeminiResult> SendAsync(string prompt, bool dialogue, CancellationToken cancellation)
    {
        string url = "https://generativelanguage.googleapis.com/v1beta/models/" + Uri.EscapeDataString(model) + ":generateContent";
        string config = dialogue ? ",\"generationConfig\":{\"responseMimeType\":\"application/json\"}" : "";
        string body = "{\"contents\":[{\"parts\":[{\"text\":" + JsonString(prompt) + "}]}]" + config + "}";
        using (var request = new UnityWebRequest(url, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            request.downloadHandler = new DownloadHandlerBuffer();
            // A slow conversation stays on Thinking until the request actually completes.
            request.timeout = dialogue ? 0 : timeoutSeconds;
            request.SetRequestHeader("Content-Type", "application/json; charset=utf-8");
            request.SetRequestHeader("x-goog-api-key", apiKey);
            try
            {
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    if (cancellation.IsCancellationRequested)
                    {
                        request.Abort();
                        return GeminiResult.Failure("Визит завершён.");
                    }
                    await Task.Yield();
                }
            }
            catch (Exception ex) { return GeminiResult.Failure("Не удалось выполнить запрос к Gemini: " + ex.Message); }

            string response = request.downloadHandler == null ? string.Empty : request.downloadHandler.text;
            if (request.result != UnityWebRequest.Result.Success)
                return GeminiResult.Failure(DescribeHttpError(request.responseCode, response, request.error));
            try
            {
                string answer = ExtractText(response);
                return string.IsNullOrWhiteSpace(answer)
                    ? GeminiResult.Failure("Gemini вернул пустой ответ или заблокировал запрос.")
                    : GeminiResult.Success(answer);
            }
            catch (Exception ex) { return GeminiResult.Failure("Не удалось разобрать ответ Gemini: " + ex.Message); }
        }
    }

    private static string DescribeHttpError(long code, string body, string fallback)
    {
        string detail = ExtractErrorMessage(body);
        if (code == 400) return "Gemini отклонил запрос (400). Проверьте модель и формат запроса." + AppendDetail(detail);
        if (code == 401 || code == 403) return "Gemini не принял API-ключ или у проекта нет доступа (" + code + "). Проверьте ключ и доступность API." + AppendDetail(detail);
        if (code == 404) return "Модель или Gemini API не найдены (404). Проверьте имя модели и включён ли API." + AppendDetail(detail);
        if (code == 429) return "Лимит запросов Gemini исчерпан (429). Повторите позже или проверьте квоты." + AppendDetail(detail);
        if (code == 0) return "Нет соединения с Gemini: " + (string.IsNullOrEmpty(fallback) ? "проверьте сеть." : fallback);
        return "Gemini вернул HTTP " + code + "." + AppendDetail(string.IsNullOrEmpty(detail) ? fallback : detail);
    }

    private static string AppendDetail(string detail) { return string.IsNullOrWhiteSpace(detail) ? string.Empty : " Детали: " + detail; }

    private static string ExtractErrorMessage(string json)
    {
        try { return ReadStringAfter(json, "\"message\""); }
        catch { return string.Empty; }
    }

    [Serializable] private class Response { public Candidate[] candidates = null; }
    [Serializable] private class Candidate { public Content content = null; }
    [Serializable] private class Content { public Part[] parts = null; }
    [Serializable] private class Part { public bool thought = false; public string text = null; }

    private static string ExtractText(string json)
    {
        var candidates = JsonUtility.FromJson<Response>(json)?.candidates;
        if (candidates == null || candidates.Length == 0) return "";
        var parts = candidates[0]?.content?.parts;
        if (parts == null) return "";
        var answer = new StringBuilder();
        foreach (var part in parts)
            if (part != null && !part.thought) answer.Append(part.text);
        return answer.ToString().Trim();
    }

    private static string ReadStringAfter(string json, string key, int searchFrom = 0)
    {
        int index = json.IndexOf(key, searchFrom, StringComparison.Ordinal);
        if (index < 0) return string.Empty;
        index = json.IndexOf(':', index + key.Length) + 1;
        while (index < json.Length && char.IsWhiteSpace(json[index])) index++;
        if (index >= json.Length || json[index] != '"') return string.Empty;
        index++;
        var value = new StringBuilder();
        while (index < json.Length)
        {
            char c = json[index++];
            if (c == '"') return value.ToString();
            if (c != '\\') { value.Append(c); continue; }
            if (index >= json.Length) break;
            char escaped = json[index++];
            switch (escaped)
            {
                case '"': value.Append('"'); break;
                case '\\': value.Append('\\'); break;
                case '/': value.Append('/'); break;
                case 'b': value.Append('\b'); break;
                case 'f': value.Append('\f'); break;
                case 'n': value.Append('\n'); break;
                case 'r': value.Append('\r'); break;
                case 't': value.Append('\t'); break;
                case 'u':
                    if (index + 4 > json.Length) throw new FormatException("Некорректная unicode-последовательность.");
                    value.Append((char)Convert.ToInt32(json.Substring(index, 4), 16)); index += 4; break;
                default: throw new FormatException("Неизвестная escape-последовательность JSON.");
            }
        }
        throw new FormatException("Незакрытая строка JSON.");
    }

    private static string JsonString(string value)
    {
        var output = new StringBuilder("\"");
        foreach (char c in value)
        {
            switch (c)
            {
                case '"': output.Append("\\\""); break;
                case '\\': output.Append("\\\\"); break;
                case '\b': output.Append("\\b"); break;
                case '\f': output.Append("\\f"); break;
                case '\n': output.Append("\\n"); break;
                case '\r': output.Append("\\r"); break;
                case '\t': output.Append("\\t"); break;
                default: if (c < 32) output.Append("\\u" + ((int)c).ToString("x4")); else output.Append(c); break;
            }
        }
        return output.Append('"').ToString();
    }
}

public sealed class GeminiResult
{
    public bool IsSuccess { get; private set; }
    public string Text { get; private set; }
    public string Error { get; private set; }
    private GeminiResult(bool success, string text, string error) { IsSuccess = success; Text = text; Error = error; }
    public static GeminiResult Success(string text) { return new GeminiResult(true, text, null); }
    public static GeminiResult Failure(string error) { return new GeminiResult(false, null, error); }
}
