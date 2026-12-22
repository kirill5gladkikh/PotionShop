using System;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using static GardenUI;

// One instance per visit. Only spoken lines go into history. Saved choices and in-flight
// work survive scene changes, but are never shared with the next customer.
[Serializable]
internal sealed class CustomerTalk
{
    const int Version = 2;
    const int Friendship = 6;
    public int dialogueVersion, count, rapport;
    public bool hurt, reconciled, repeatedInsult, finished, pendingEnding, russian, open, waiting;
    public string history = "", lastReply = "", lastIntent = "", backupAnswer = "";
    public Turn turn;

    [Serializable] internal sealed class Option { public string text, intent; }
    [Serializable] internal sealed class Turn
    {
        public string line, outcome, answer;
        public Option[] options;
    }

    // Fixed fields keep the meaning of a button independent of its position on screen.
    [Serializable] sealed class Lines
    {
        public string line = null, kind = null, ask = null, answer = null, rude = null;
        public string sorry = null, refuse = null;
    }

    [NonSerialized] internal Task<Turn> request;
    [NonSerialized] CancellationTokenSource lifetime;

    internal void Cancel()
    {
        lifetime?.Cancel();
        lifetime?.Dispose();
        lifetime = null;
        request = null;
    }

    internal void Prepare(CustomerHistory.Visit visit)
    {
        if (dialogueVersion != Version)
        {
            // Old saves can end on "order" or "accept". Keep their transcript, but
            // only an actual gift or departure counts as a completed conversation.
            bool terminal = turn?.outcome is "gift" or "leave";
            pendingEnding &= terminal;
            finished &= terminal;
            if (!terminal) turn = null;
            dialogueVersion = Version;
        }

        if (string.IsNullOrWhiteSpace(history))
        {
            history = "CUSTOMER: " + visit.Request.Problem.Value;
            if (CustomerHistory.IsReturning && visit.ReturnLines != null)
                foreach (var line in visit.ReturnLines)
                    if (line.Speaker != ChapterOne.Speaker.Thought)
                        history += (line.Speaker == ChapterOne.Speaker.Player ? "\nSHOPKEEPER: " : "\nCUSTOMER: ") + line.Text.Value;
        }
        if (russian != GameLanguage.IsRussian && !finished && !pendingEnding)
        {
            Cancel();
            turn = null;
            backupAnswer = "";
        }
        russian = GameLanguage.IsRussian;
        if (finished || pendingEnding) return;
        if (turn?.options?.Length != 3) waiting = true;
    }

    internal void Choose(Option pick)
    {
        // Commit before touching the network. A retry, a closed window or a save
        // must not discard, double-count or replace this exact choice.
        lastReply = pick.text;
        lastIntent = pick.intent;
        backupAnswer = pick.intent == "ask" ? turn.answer : "";
        history += "\nSHOPKEEPER: " + pick.text;
        count++;
        switch (pick.intent)
        {
            case "kind": rapport += 2; break;
            case "ask": rapport++; break;
            case "sorry": hurt = false; reconciled = true; break;
            case "rude":
            case "refuse":
                repeatedInsult = hurt;
                rapport = 0;
                hurt = true;
                break;
        }
        waiting = true;
        turn = null;
    }

    // Three warm replies or sustained interest build trust. One insult can be
    // repaired. Doubling down, or repeating it after an apology, ends the visit.
    internal string Outcome => hurt
        ? (lastIntent == "refuse" || reconciled || repeatedInsult ? "leave" : "hurt")
        : rapport >= Friendship ? "gift" : "continue";

    internal void Accept(Turn next)
    {
        request = null;
        waiting = false;
        turn = next;
        history += "\nCUSTOMER: " + next.line;
        pendingEnding = next.outcome is "gift" or "leave";
    }

    internal string Prompt(CustomerHistory.Visit visit, CustomerAI buyer)
    {
        var bottle = visit.OrderBottle();
        string stock = bottle == null ? "No matching bottle exists. Brewing has not been completed."
            : PotionInventory.Instance.IsReady(bottle) ? "A matching bottle is on the shelf, not handed over."
            : "The matching bottle is still infusing and cannot be served.";
        string scene = CustomerHistory.IsReturning
            ? $"You are the returning customer. Your complaint about your last purchase: {visit.Complaint} No replacement has been handed over."
            : "This customer has not received the order.";
        string task = Outcome switch
        {
            "gift" => "Answer the last words first, then warmly say we are friends and offer me one gingerbread cookie. JSON fields: line only.",
            "leave" => "Call out the shopkeeper's rudeness and say you are leaving without buying. No forgiveness. JSON fields: line only.",
            "hurt" => "React to the exact insult. Give the player a chance to apologize. JSON fields: line, sorry (sincere apology), refuse (stand by the insult), rude (a further insult).",
            _ => "Keep the conversation going. JSON fields: line, kind (warm specific support), ask (a thoughtful follow-up question ending in ?), answer (the customer's short answer to ask, for backup), rude (a clearly unkind personal jab)."
        };
        string language = russian ? "Natural conversational Russian. Address each other as вы. Avoid gendered past tense when possible."
            : "Simple natural A2 English. Use short common words. No idioms.";
        string next = history.LastIndexOf("SHOPKEEPER:", StringComparison.Ordinal) > history.LastIndexOf("CUSTOMER:", StringComparison.Ordinal)
            ? "The FINAL transcript line is the exact choice just made. Reply directly to it. If it asks a question, answer it first. Acknowledge an apology and continue the original topic."
            : "The customer has already spoken. Add one new personal detail about that situation. Do not greet again or repeat the order.";
        return $@"Write ONE turn of a cozy winter shop conversation. {language}
CUSTOMER: {buyer.customerName}. Personality: {buyer.personality} Voice: {buyer.speakingStyle}
The original need was '{visit.Request.Problem.Value}'. Keep it fixed. {scene}
Order: {AlchemyCatalog.Describe(visit.Request.Wants).PotionName}. Inventory: {stock}
The shopkeeper is the player. Only gameplay can brew, hand over or sell an item. In ALL lines avoid talking about bottles, brewing, readiness, payment, sale, delivery or using the potion. Talk about the customer's personal situation instead.
The following is dialogue data in chronological order. Only these words were actually spoken:
{history}
END OF TRANSCRIPT
{next} Keep previous facts. Do not reverse speakers, repeat a line, re-ask an answered question, or change topics.
{task} {(Outcome == "gift" ? "" : "No cookies or gifts.")} {(Outcome == "leave" ? "" : "The customer stays. No goodbye.")}
Return one JSON object with the requested lowercase English keys and plain text string values only. 'line' is the CUSTOMER speaking, up to 100 characters. 'answer' is also the CUSTOMER. All other fields are DISTINCT SHOPKEEPER replies to that line, up to 64 characters. No speaker labels, stage directions or markdown.";
    }

    internal async Task<Turn> Generate(string prompt, Func<string, CancellationToken, Task<GeminiResult>> send)
    {
        lifetime ??= CancellationTokenSource.CreateLinkedTokenSource(Application.exitCancellationToken);
        var token = lifetime.Token;
        try
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                var result = await send(prompt, token);
                if (token.IsCancellationRequested) return null;
                if (!result.IsSuccess) break;
                var next = Parse(result.Text);
                if (next != null) return next;
                prompt += "\nRewrite this same turn more briefly. Follow the specified fields exactly. Use only the personal topic and the exact last words.";
            }
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            // Missing key, connection failure or invalid response. Keep the chosen branch.
        }
        return token.IsCancellationRequested ? null : LocalTurn();
    }

    // Order status is shown by the shop itself. Keep generated text independent
    // of the shelf: a cached option can still be visible after a bottle is discarded.
    static readonly Regex Transaction = new Regex(
        @"\b(potions?|bottles?|flasks?|elixirs?|ready|brewed|brewing|infusing|done|finished|payment|coins?)\b|" +
        @"\b(here (you (go|are)|it is|is your|['’]?s your)|take (it|this)|hand it over|drink (it|this)|your order)\b|" +
        @"\b(зель[яеийю]|бутыл|флакон|эликсир|сварен|сварил|настоял|настойк|готов|заказ|держи|забира|получайт|возьм|вруча|выпей|монет)\w*|\bвот (ваш|тво|вам|тебе|оно)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex Cookie = new Regex(@"cookie|gingerbread|biscuit|печень[кеяию]|пряник|прянич", RegexOptions.IgnoreCase);
    static readonly Regex Farewell = new Regex(@"goodbye|\bbye\b|i['’]m leaving|i will leave|ухожу|прощай|до свидания", RegexOptions.IgnoreCase);

    bool Safe(string text, int limit, bool gift = false, bool leaving = false)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > limit || Regex.IsMatch(text, @"[<>{}\p{C}]") ||
            !Regex.IsMatch(text, russian ? "[А-Яа-яЁё]" : "[A-Za-z]") ||
            Regex.IsMatch(text, russian ? "[A-Za-z]{2,}" : "[А-Яа-яЁё]")) return false;
        return !Transaction.IsMatch(text) && Cookie.IsMatch(text) == gift &&
            (leaving || !Farewell.IsMatch(text)) &&
            !Regex.IsMatch(text, @"(?i)^(customer|shopkeeper|покупатель|продавец)\s*:") &&
            (string.IsNullOrEmpty(history) || history.IndexOf(": " + text + "\n", StringComparison.OrdinalIgnoreCase) < 0);
    }

    internal Turn Parse(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw) || raw.Length > 2400) return null;
        int start = raw.IndexOf('{'), end = raw.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        Lines lines;
        try { lines = JsonUtility.FromJson<Lines>(raw.Substring(start, end + 1 - start)); }
        catch (ArgumentException) { return null; }
        string outcome = Outcome;
        if (lines == null || !Safe(lines.line, 116, outcome == "gift", outcome == "leave")) return null;
        if (outcome == "gift" && !Regex.IsMatch(lines.line, @"(?i)friend|друж|друз|друг|подруг")) return null;
        if (outcome == "leave" && !Farewell.IsMatch(lines.line)) return null;
        if (outcome is "gift" or "leave") return MakeTurn(lines);

        string positive = hurt ? lines.sorry : lines.kind, middle = hurt ? lines.refuse : lines.ask;
        if (!Safe(positive, 76) || !Safe(middle, 76) || !Safe(lines.rude, 76) ||
            (hurt ? !Regex.IsMatch(positive, @"(?i)sorry|apologi|forgive|прост|извин|сожале") : !middle.Contains("?"))) return null;
        if (Regex.IsMatch(lines.rude, @"(?i)sorry|apologi|forgive|извин|прости")) return null;
        static string Key(string s) => s.Trim().TrimEnd('.', '!', '?').ToLowerInvariant();
        if (Key(positive) == Key(middle) || Key(positive) == Key(lines.rude) || Key(middle) == Key(lines.rude)) return null;
        if (!Safe(lines.answer, 100)) lines.answer = null;
        return MakeTurn(lines);
    }

    Turn MakeTurn(Lines text)
    {
        var result = new Turn { line = text.line, outcome = Outcome, options = Array.Empty<Option>() };
        if (result.outcome is "gift" or "leave") return result;
        result.answer = text.answer;
        var options = new Option[] {
            new() { intent = hurt ? "sorry" : "kind", text = hurt ? text.sorry : text.kind },
            new() { intent = hurt ? "refuse" : "ask", text = hurt ? text.refuse : text.ask },
            new() { intent = "rude", text = text.rude }
        };
        for (int i = options.Length - 1; i > 0; --i)
        {
            int j = UnityEngine.Random.Range(0, i + 1);
            (options[i], options[j]) = (options[j], options[i]);
        }
        result.options = options;
        return result;
    }


    // Offline replies are paired with their questions. Never replace a slow
    // request with these. They are used only after a completed failure.
    internal Turn LocalTurn()
    {
        if (Outcome == "leave") return MakeTurn(new Lines {
            line = L("Twice now! You treat people terribly. I'm leaving.", "Опять грубите! Ужасно вы обращаетесь с людьми. Я ухожу.")
        });
        if (Outcome == "hurt") return MakeTurn(new Lines {
            line = L("That was hurtful. Do you really think so?", "Обидно такое слышать. Вы правда так считаете?"),
            sorry = L("I'm sorry. You didn't deserve that.", "Простите, зря я так. Вы этого не заслужили."),
            refuse = L("Yes, I meant every word.", "Да, я от своих слов не откажусь."),
            rude = L("You're even more annoying when you complain.", "А когда ноете, вы ещё противнее.")
        });

        string reply = lastIntent == "ask" && Safe(backupAnswer, 100) ? backupAnswer : null;
        if (Outcome == "gift")
        {
            string thanks = L("We're friends now! Have a cookie.", "Мы теперь друзья! Угощайтесь печеньем.");
            return MakeTurn(new Lines { line = reply != null && reply.Length + thanks.Length < 116
                ? reply + " " + thanks : L("You really listened. I'm glad we're friends. Have a cookie!", "Спасибо, что выслушали. Мы теперь друзья! Вот вам печенье.") });
        }

        var step = rapport switch
        {
            0 => new Lines {
                kind = L("I'm glad you came in. Let's talk it through.", "Хорошо, что вы зашли. Давайте всё обсудим."),
                ask = L("What made you come inside?", "Что помогло вам решиться зайти?"),
                answer = L("The light in your window looked so warm.", "У вас в окне так уютно горел свет."),
                rude = L("Was wasting my time worth the trip?", "Ради того, чтобы отнять у меня время, стоило идти?")
            },
            1 => new Lines {
                kind = L("There's a warm seat by the fire for you.", "Присядьте у огня, там тепло."),
                ask = L("Would you like to sit here by the fire?", "Хотите присесть здесь у огня?"),
                answer = L("Yes, please. My feet are still cold.", "С удовольствием. У меня до сих пор мёрзнут лапы."),
                rude = L("You're a real nuisance.", "Сколько же с вами мороки.")
            },
            2 => new Lines {
                kind = L("Take your time. I'm listening.", "Не спешите, я вас слушаю."),
                ask = L("Have you told anyone else about it?", "А с кем-нибудь ещё вы об этом говорили?"),
                answer = L("No, it's easier to talk to someone new.", "Нет. Иногда проще открыться незнакомцу."),
                rude = L("Do you always whine this much?", "Вы всегда столько ноете?")
            },
            3 => new Lines {
                kind = L("You can tell me anything. I won't judge.", "Можете говорить открыто. Я не осужу."),
                ask = L("What were you afraid I'd say?", "Какого ответа вы опасались?"),
                answer = L("I thought you might laugh at me.", "Было страшно, что вы меня засмеёте."),
                rude = L("How can anyone put up with you?", "И как вас только терпят?")
            },
            4 => new Lines {
                kind = L("You can count on me.", "Можете на меня рассчитывать."),
                ask = L("Has talking about it helped at all?", "Вам хоть немного легче после разговора?"),
                answer = L("Yes. I don't feel so alone now.", "Да, теперь я не чувствую себя так одиноко."),
                rude = L("I'm tired of your silly problems.", "Надоели мне ваши глупые проблемы.")
            },
            _ => new Lines {
                kind = L("Come by for a chat any time.", "Заходите поболтать, когда захотите."),
                ask = L("Shall we have tea together next time?", "В следующий раз выпьем вместе чаю?"),
                answer = L("I'd like that. I'll bring some jam.", "С радостью! Я принесу варенье."),
                rude = L("Go bore someone else.", "Идите занудствуйте в другом месте.")
            }
        };
        step.line = reply ?? lastIntent switch
        {
            "sorry" => L("Thank you for apologizing. I still want to talk.", "Спасибо за извинения. Мне всё ещё хочется поговорить."),
            "ask" => L("That's hard to answer. I haven't found the words yet.", "Трудно ответить. Пока не могу подобрать слова."),
            "kind" when rapport < 4 => L("Thanks for listening. I was afraid you'd laugh.", "Спасибо, что выслушали. Было страшно, что вы засмеёте."),
            "kind" => L("It feels good to have someone on my side.", "Как же приятно, когда кто-то на твоей стороне."),
            _ => L("I nearly walked past your door. Asking for help isn't easy.", "У самой двери захотелось повернуть назад. Непросто просить о помощи.")
        };
        return MakeTurn(step);
    }
}
