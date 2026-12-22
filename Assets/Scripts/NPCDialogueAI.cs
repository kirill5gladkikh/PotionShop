using System;
using System.Collections;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

public class NPCDialogueAI : MonoBehaviour
{
    public static NPCDialogueAI Instance { get; private set; }

    [Header("GPT4All")]
    [SerializeField] private string apiUrl = "http://127.0.0.1:4891/v1/chat/completions";
    [SerializeField] private string modelName = "Llama 3.2 1B Instruct";
    [SerializeField] private float timeoutSeconds = 90f;
    [Range(0f, 2f)]
    [SerializeField] private float temperature = 0.7f;

    public bool IsGenerating => pendingRequest != null;
    public event Action<DialogueResult> OnDialogueGenerated;
    public event Action<string> OnDialogueError;

    private readonly List<ChatMessage> history = new List<ChatMessage>();
    private string customerContext;
    private string order;
    private string responseTone;
    private bool usedFallbackOpening;
    private HttpClient client;
    private CancellationTokenSource pendingRequest;
    private Coroutine generation;

    private const string SystemPrompt =
        "You write brief English dialogue for a cozy fantasy potion shop. " +
        "Use these four labels verbatim: CUSTOMER, FRIENDLY, NEUTRAL, NEGATIVE. " +
        "Each line is one short sentence. The last three are alternate replies spoken by the shopkeeper. " +
        "FRIENDLY offers comfort. NEUTRAL asks a question. NEGATIVE mocks the problem. No prices or recipes.";

    private const string ReactionSystemPrompt =
        "Write only the customer's short English reply in a cozy fantasy potion shop. Use dry storybook humor.";

    private const string RussianSystemPrompt =
        "Ты пишешь короткий диалог для сказочной лавки зелий. Весь диалог на русском языке. " +
        "Сохрани четыре метки: CUSTOMER, FRIENDLY, NEUTRAL, NEGATIVE. " +
        "Первую реплику говорит покупатель, остальные три — варианты ответа продавца.";

    private const string RussianReactionPrompt =
        "Ты покупатель в сказочной лавке зелий. Ответь продавцу одной короткой репликой по-русски.";

    private static readonly Regex Cyrillic = new Regex(@"\p{IsCyrillic}");
    private static readonly Regex LatinWord = new Regex(@"[A-Za-z]{2,}");

    private const string OpeningFormat =
        "Write four short lines. The customer names the actual potion and a strange magical problem. " +
        "The shopkeeper's three options reassure, ask a factual question, and make a dry jab. Example format:\n" +
        "CUSTOMER: I need a Shrinking Potion. My umbrella swallowed the moon.\n" +
        "FRIENDLY: We'll have it back before midnight.\n" +
        "NEUTRAL: Where did the umbrella find it?\n" +
        "NEGATIVE: Most umbrellas know when to shut.\n" +
        "Now use the actual customer and order above. End after NEGATIVE.";

    private static readonly Regex DialogueLine = new Regex(
        @"^[ \t]*(?:[-*•]|\d+[.)])?[ \t]*\**(CUSTOMER|NPC|FRIENDLY|NEUTRAL|NEGATIVE|RUDE)\b" +
        @"(?:[ \t]+(?:REASON|REPLY|RESPONSE|CHOICE))?\**[ \t]*[:–-][ \t*]*([^\r\n]+)",
        RegexOptions.Multiline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private void Awake()
    {
        if (Instance == null)
            Instance = this;

        client = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
    }

    private void OnDestroy()
    {
        ResetConversation();
        client?.Dispose();
        if (Instance == this)
            Instance = null;
    }

    public void StartConversation(string npcName, string personality, string situation, string requestedPotion = null)
    {
        ResetConversation();
        order = requestedPotion;
        if (GameLanguage.IsRussian)
        {
            string potion = string.IsNullOrEmpty(order) ? "" : GameLanguage.Text(order);
            customerContext = $"Покупатель: {npcName}. {personality} {situation} Заказ: {potion}.";
            Begin(customerContext + "\nПокупатель называет своё зелье и смешную сказочную причину. " +
                "Продавец либо утешает, либо задаёт вопрос, либо язвит. Пример из другого разговора:\n" +
                "CUSTOMER: Мне нужно зелье от икоты. Мой чайник икает паром уже третий день.\n" +
                "FRIENDLY: Мы поможем ему до вечернего чая.\n" +
                "NEUTRAL: Когда чайник начал икать?\n" +
                "NEGATIVE: Может, ему просто надоело ваше чаепитие.\n" +
                $"Теперь напиши четыре новые строки для этого покупателя. Название его зелья: «{potion}».", true);
            return;
        }
        customerContext = $"Customer: {npcName}. {personality} {situation}";
        if (!string.IsNullOrWhiteSpace(requestedPotion))
            customerContext += $" Order: {requestedPotion}.";
        string prompt = string.IsNullOrWhiteSpace(requestedPotion)
            ? $"Customer: {npcName}. {personality}\n{situation}\n{OpeningFormat}"
            : $"Scene: {situation} {personality} Give the customer a funny little magical problem. " +
                $"Complete all four lines. Use the exact name {requestedPotion}.\n\n" +
                $"CUSTOMER: I need {(IsVowel(requestedPotion[0]) ? "an" : "a")} {requestedPotion}. [Brief reason]\n" +
                "FRIENDLY: [Comforting answer]\nNEUTRAL: [Short question?]\nNEGATIVE: [Dry insult]";
        Begin(prompt, true);
    }

    public void ChooseResponse(string playerChoice, string tone = null)
    {
        if (history.Count == 0)
            return;

        responseTone = tone;
        if (GameLanguage.IsRussian)
        {
            Begin($"Продавец сказал: «{playerChoice}». " +
                "Ответь на его слова от лица покупателя по-русски. Одна строка CUSTOMER: до 16 слов.", false);
            return;
        }
        Begin($"The shopkeeper said ({tone ?? "player"}): {playerChoice}\n" +
            "React in the customer's voice. Write one CUSTOMER: line, up to 16 words.", false);
    }

    public void GenerateCustomDialogue(string context)
    {
        ResetConversation();
        customerContext = context;
        Begin(context + "\n" + OpeningFormat, true);
    }

    public void ResetConversation()
    {
        if (generation != null)
        {
            StopCoroutine(generation);
            generation = null;
        }

        if (pendingRequest != null)
        {
            pendingRequest.Cancel();
            pendingRequest.Dispose();
            pendingRequest = null;
        }

        history.Clear();
        customerContext = null;
        order = null;
        responseTone = null;
        usedFallbackOpening = false;
    }

    private void Begin(string prompt, bool needsChoices, bool retryFormat = true)
    {
        if (IsGenerating)
            return;

        if (!Uri.TryCreate(apiUrl, UriKind.Absolute, out Uri endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttp || !endpoint.IsLoopback ||
            !string.IsNullOrEmpty(endpoint.UserInfo))
        {
            ReportError("The GPT4All endpoint must be a local HTTP URL.");
            return;
        }

        var userMessage = new ChatMessage { role = "user", content = prompt };
        var messages = new List<ChatMessage>(history.Count + 2)
        {
            new ChatMessage
            {
                role = "system",
                content = GameLanguage.IsRussian
                    ? (needsChoices ? RussianSystemPrompt : RussianReactionPrompt)
                    : (needsChoices ? SystemPrompt : ReactionSystemPrompt)
            }
        };
        messages.AddRange(history);
        messages.Add(userMessage);
        var request = new ChatRequest
        {
            model = modelName,
            messages = messages.ToArray(),
            temperature = retryFormat
                ? (needsChoices ? Mathf.Min(temperature, 0.22f) : temperature)
                : Mathf.Min(temperature, 0.15f),
            max_tokens = GameLanguage.IsRussian ? (needsChoices ? 160 : 48) : (needsChoices ? 104 : 32),
            stream = false
        };

        pendingRequest = new CancellationTokenSource(TimeSpan.FromSeconds(Mathf.Max(1f, timeoutSeconds)));
        Task<string> task = SendAsync(endpoint, JsonUtility.ToJson(request), pendingRequest.Token);
        generation = StartCoroutine(WaitForDialogue(task, userMessage, needsChoices, retryFormat));
    }

    private static bool IsVowel(char character) => "AEIOUaeiou".IndexOf(character) >= 0;

    private async Task<string> SendAsync(Uri endpoint, string json, CancellationToken cancellation)
    {
        using var body = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await client.PostAsync(endpoint, body, cancellation).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
    }

    private IEnumerator WaitForDialogue(Task<string> task, ChatMessage userMessage, bool needsChoices, bool retryFormat)
    {
        yield return new WaitUntil(() => task.IsCompleted);

        generation = null;
        pendingRequest.Dispose();
        pendingRequest = null;

        if (task.IsCanceled || task.IsFaulted)
        {
            string error = task.IsCanceled ? "The local model took too long to respond."
                : task.Exception.GetBaseException().Message;
            if (!TryRussianFallback(needsChoices))
                ReportError(error);
            yield break;
        }

        if (!TryReadDialogue(task.Result, needsChoices, out DialogueResult result, out string content) ||
            (GameLanguage.IsRussian && !IsRussianResult(result, needsChoices)))
        {
            if (TryRussianFallback(needsChoices))
                yield break;

            if (retryFormat)
            {
                string reminder = needsChoices
                    ? "Start on the first line with CUSTOMER:. Then put FRIENDLY:, NEUTRAL:, and NEGATIVE: on separate lines."
                    : "Start your single line with CUSTOMER:.";
                Begin(userMessage.content + "\n" + reminder, needsChoices, false);
            }
            else
            {
                ReportError("The local model returned an incomplete dialogue.");
            }
            yield break;
        }

        if (needsChoices)
        {
            history.Add(new ChatMessage { role = "user", content = customerContext });
            history.Add(new ChatMessage { role = "assistant", content = result.npcLine });
        }
        else
        {
            history.Add(userMessage);
            history.Add(new ChatMessage { role = "assistant", content = content });
        }
        OnDialogueGenerated?.Invoke(result);
    }

    private bool IsRussianResult(DialogueResult result, bool needsChoices)
    {
        if (!IsRussianLine(result.npcLine))
            return false;
        if (!needsChoices)
            return true;
        if (!string.IsNullOrEmpty(order) &&
            result.npcLine.IndexOf(GameLanguage.Text(order), StringComparison.OrdinalIgnoreCase) < 0)
            return false;
        foreach (string choice in result.choices)
        {
            if (!IsRussianLine(choice))
                return false;
        }
        return true;
    }

    private static bool IsRussianLine(string value) =>
        Cyrillic.IsMatch(value) && !LatinWord.IsMatch(value) && !value.Contains("[") && !value.Contains("]");

    private bool TryRussianFallback(bool needsChoices)
    {
        if (!GameLanguage.IsRussian || string.IsNullOrEmpty(order))
            return false;
        DialogueResult result = needsChoices ? RussianCustomerDialogue.Opening(order) :
            RussianCustomerDialogue.Reaction(usedFallbackOpening ? order : null, responseTone);
        if (result == null)
            return false;

        Debug.Log("GPT4All dialogue: using the Russian fallback.");
        if (needsChoices)
        {
            usedFallbackOpening = true;
            history.Add(new ChatMessage { role = "user", content = customerContext });
            history.Add(new ChatMessage { role = "assistant", content = result.npcLine });
        }
        OnDialogueGenerated?.Invoke(result);
        return true;
    }

    private static bool TryReadDialogue(string json, bool needsChoices,
        out DialogueResult result, out string content)
    {
        result = null;
        content = null;
        try
        {
            ChatResponse response = JsonUtility.FromJson<ChatResponse>(json);
            if (response?.choices == null || response.choices.Length == 0)
                return false;
            content = response.choices[0]?.message?.content?.Trim();
        }
        catch (ArgumentException)
        {
            return false;
        }

        if (string.IsNullOrEmpty(content))
            return false;

        var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in DialogueLine.Matches(content))
        {
            string line = match.Groups[2].Value.Trim(' ', '\t', '*', '"', '“', '”');
            string label = match.Groups[1].Value.ToUpperInvariant();
            if (label == "NPC")
                label = "CUSTOMER";
            else if (label == "RUDE")
                label = "NEGATIVE";
            labels.TryAdd(label, line);
        }

        if (!labels.TryGetValue("CUSTOMER", out string opening))
        {
            if (needsChoices || content.Contains("\n"))
                return false;
            opening = content.Trim('"', '“', '”', '*');
        }

        if (string.IsNullOrWhiteSpace(opening) || opening.Length > 255)
            return false;

        result = new DialogueResult { npcLine = opening, choices = Array.Empty<string>() };
        if (!needsChoices)
            return true;

        var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] toneLabels = { "FRIENDLY", "NEUTRAL", "NEGATIVE" };
        result.choices = new string[toneLabels.Length];
        for (int i = 0; i < toneLabels.Length; i++)
        {
            if (!labels.TryGetValue(toneLabels[i], out string reply) || reply.Length == 0 ||
                reply.Length > 150 || !unique.Add(reply.TrimEnd('.', '!', '?')))
                return false;
            result.choices[i] = reply;
        }
        return result.choices[1].Contains("?");
    }

    private void ReportError(string error)
    {
        Debug.LogWarning("GPT4All dialogue: " + error);
        OnDialogueError?.Invoke(error);
    }

    [Serializable]
    private class ChatMessage
    {
        public string role;
        public string content;
    }

    [Serializable]
    private class ChatRequest
    {
        public string model;
        public ChatMessage[] messages;
        public float temperature;
        public int max_tokens;
        public bool stream;
    }

    [Serializable]
    private class ChatResponse
    {
        public ChatChoice[] choices = null;
    }

    [Serializable]
    private class ChatChoice
    {
        public ChatMessage message = null;
    }
}

[Serializable]
public class DialogueResult
{
    public string npcLine;
    public string[] choices;
}
