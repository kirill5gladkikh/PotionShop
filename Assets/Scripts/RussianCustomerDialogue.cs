using System;

internal static class RussianCustomerDialogue
{
    public static (string Name, string Personality, string Story, string Voice) Profile(int index) => index switch
    {
        0 => ("Элиан", "Добрый, застенчивый, тревожный.",
            "Лис-курьер ищет лекарство для заболевшего младшего брата.", "Говорит тихо и вежливо."),
        1 => ("Мира", "Уверенная, нетерпеливая, любит приключения.",
            "Зайчиха-часовщица готовится пересечь замёрзшие горы.", "Говорит быстро и с иронией."),
        _ => ("Роуэн", "Замкнутый, вдумчивый, меланхоличный.",
            "Барсук-учёный уже несколько недель страдает от странных снов.", "Говорит коротко и образно.")
    };

    public static DialogueResult Opening(string potion) => potion switch
    {
        PotionRecipes.Healing => new DialogueResult
        {
            npcLine = "Мне нужно зелье «Исцеление». Брат простудился и теперь вычихивает снег. Мы уже занесли в дом лопату.",
            choices = new[]
            {
                "Не переживайте. Скоро лопата снова будет нужна только снаружи.",
                "Когда он впервые чихнул снегом?",
                "Хотя бы двор вам теперь чистить не придётся."
            }
        },
        PotionRecipes.Energy => new DialogueResult
        {
            npcLine = "Мне нужно зелье «Бодрость». На перевале так холодно, что мои часы заснули и сдвинули обед на весну.",
            choices = new[]
            {
                "Вы ещё успеете пообедать. Сейчас что-нибудь придумаем.",
                "Как долго идти до перевала?",
                "Даже часы знают, когда стоит отказаться от вашей затеи."
            }
        },
        PotionRecipes.Sleep => new DialogueResult
        {
            npcLine = "Мне нужно зелье «Сон». По ночам мои кошмары собираются на совещание. На этот раз они выбрали секретаря.",
            choices = new[]
            {
                "Сегодня у них будет выходной. Вам давно пора выспаться.",
                "Как давно вам снятся эти совещания?",
                "Раз уж они всё протоколируют, попросите копию."
            }
        },
        _ => null
    };

    public static DialogueResult Reaction(string potion, string tone)
    {
        string line = (potion, tone) switch
        {
            (PotionRecipes.Healing, "Friendly") => "Спасибо. А то мама уже решила хранить рядом с ним скоропортящееся.",
            (PotionRecipes.Healing, "Neutral") => "Со вчерашнего вечера. К утру у кровати вырос сугроб.",
            (PotionRecipes.Healing, "Negative") => "Если хотите, могу прислать его расчистить и ваш двор.",
            (PotionRecipes.Energy, "Friendly") => "Вот это разговор. Мои часы уже начинают оттаивать.",
            (PotionRecipes.Energy, "Neutral") => "Часа три, если тропа под снегом ещё на месте.",
            (PotionRecipes.Energy, "Negative") => "Часы хотя бы два раза в день бывают правы. А вы?",
            (PotionRecipes.Sleep, "Friendly") => "Отлично. Надеюсь, они сами найдут, кто запишет итоги.",
            (PotionRecipes.Sleep, "Neutral") => "Третью неделю. С тех пор как они ввели повестку дня.",
            (PotionRecipes.Sleep, "Negative") => "Будь у меня копия, вы бы попали в раздел «Прочее».",
            (_, "Friendly") => "Спасибо. Хорошо, что я всё-таки заглянул к вам.",
            (_, "Neutral") => "Трудно сказать. Я до сих пор пытаюсь во всём разобраться.",
            (_, "Negative") => "У вас всегда так встречают покупателей?",
            _ => null
        };
        return line == null ? null : new DialogueResult { npcLine = line, choices = Array.Empty<string>() };
    }
}
