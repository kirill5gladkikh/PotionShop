using static AlchemyEffect;

internal static class CustomerRequests
{
    internal sealed class Request
    {
        internal readonly StoryText Problem;
        internal readonly AlchemyEffect Wants;
        internal readonly AlchemyEffect? Helpful;
        internal Request(string en, string ru, AlchemyEffect wants, AlchemyEffect? helpful = null)
        {
            Problem = new StoryText(en, ru);
            Wants = wants;
            Helpful = helpful;
        }
    }

    internal static readonly Request First = new("I haven't slept properly in days. Do you have anything to help me sleep?",
        "Я уже несколько дней толком не сплю. У вас есть что-нибудь, чтобы уснуть?", Sleep, Calmness);

    internal static readonly Request GreenhouseOrder = new(
        "I'm the baker. I scraped my hand hauling flour to the kitchen. Could you brew a healing potion with your own red berries?",
        "Я из пекарни. Поцарапал руку, пока тащил муку на кухню. Сварите лечебное зелье из ваших красных ягод?", Healing);

    internal static AlchemyCatalog.Recipe StarterRecipe => System.Array.Find(AlchemyCatalog.Data.recipes,
        recipe => recipe.main == Sleep && recipe.first && recipe.second &&
            recipe.first.price == 0 && recipe.second.price == 0);

    internal static string OrderTitle(AlchemyEffect effect)
    {
        string potion = AlchemyCatalog.Describe(effect).PotionName;
        return new StoryText($"Order: {potion}", $"Заказ: {potion}").Value;
    }

    internal static readonly Request[] Regular = {
        First,
        new("I want to lose a little weight before the tailor measures me again.", "Хочу немного похудеть, пока портной снова не взялся за мерки.", WeightLoss, Speed),
        new("My fur refuses to grow back. At this point I think it’s on strike.", "Волосы никак не растут. По-моему, они объявили забастовку.", HairGrowth),
        new("At the winter fair I'd like to pass through a crowd without anyone noticing me.", "На зимней ярмарке хочу пройти через толпу, чтобы меня никто не заметил.", Invisibility, Calmness),
        new("I've got a date. I'd like to make a better first impression than I usually do.", "У меня свидание. Хочется произвести первое впечатление получше обычного.", Love, Confidence),
        new("The pigeons are holding meetings on my roof. I want to know what they're saying.", "Голуби устраивают собрания у меня на крыше. Хочу знать, о чём они говорят.", PigeonSpeech, VoiceChanging),
        new("I work tonight and need to stay awake.", "Мне бы продержаться на ногах всю ночную смену.", Energy, Speed),
        new("My back hurts after carrying boxes up three flights of stairs.", "Спина болит после того, как я таскал коробки на третий этаж.", Healing, Strength),
        new("I need to lift a barrel without asking my younger sister for help again.", "Надо поднять бочку, а то опять придётся звать младшую сестру.", Strength, Energy),
        new("Nothing grows in my window box except disappointment.", "В ящике на подоконнике у меня растёт только разочарование.", PlantGrowth),
        new("I get so nervous at introductions that I forget my own name.", "При знакомстве я так нервничаю, что забываю собственное имя.", Confidence, Calmness),
        new("Even the friendliest dogs cross the road when they see me.", "Даже самые дружелюбные собаки при виде меня переходят на другую сторону улицы.", AnimalAttraction, PigeonSpeech),
        new("Our cellar is pitch dark and I'm down to my last candle.", "В погребе хоть глаз выколи, а у меня осталась одна свеча.", Glowing),
        new("I have to deliver six letters before the bridge closes.", "Нужно разнести шесть писем, пока мост не закрыли.", Speed, Energy),
        new("I'm playing the giant in our village play. I could stand to fill out the costume.", "В деревенском спектакле я играю великана. Хотелось бы получше заполнить костюм.", WeightGain, Strength),
        new("My aunt cooked five courses. I need to show up hungry.", "Тётя приготовила пять блюд. Надо прийти как следует голодным.", Appetite),
        new("My neighbor practices the trumpet. I need something to help me unwind.", "Сосед разучивает пьесы на трубе. Мне бы чем-нибудь снять напряжение.", Calmness, Sleep),
        new("Could I sound different for a day? My impression of the mayor needs work.", "Можно на день изменить голос? Мэра я изображаю пока неубедительно.", VoiceChanging),
        new("My comedy partner forgot the punch line. We need a laugh from somewhere.", "Напарник забыл концовку шутки. Надо как-то рассмешить зал.", Laughter, Confidence),
        new("I'm writing a ghost story. I'd like a properly dreadful dream for research.", "Пишу историю о привидениях. Для достоверности мне пригодился бы жуткий сон.", Nightmare, Sleep),
        new("I tend to dodge difficult questions. Today I really need to speak my mind.", "Я обычно увиливаю от трудных вопросов. Сегодня надо сказать всё как есть.", Honesty, Confidence),
        new("I'd like enough nerve to challenge the reigning pie champion in public.", "Мне бы набраться наглости и при всех вызвать чемпиона по пирогам.", ExcessiveConfidence, Confidence),
        new("I need to hiccup for a stage gag. Can you make sure the joke lasts?", "Для сценки мне нужна икота. Можно сделать так, чтобы она не прошла раньше шутки?", Hiccups),
        new("I'm judging a philosophy contest and need to sound like I've read the books.", "Я сужу конкурс философов. Надо звучать так, будто я читал их книги.", Wisdom, Honesty),
        new("I need an impressive bottle for a prop. I'd rather it did absolutely nothing.", "Для реквизита нужен впечатляющий флакон, который вообще ничего не делает.", Useless),
        new("I have to make it through tonight's dance without yawning in anyone's face.", "Надо протанцевать весь вечер и ни разу не зевнуть партнёру в лицо.", Energy, Speed),
        new("I'm giving a toast at my brother's wedding. My knees haven't agreed to it yet.", "Мне говорить тост на свадьбе брата, а колени пока против.", Confidence, Calmness),
        new("A bramble scratched my hand and I'm due at the bakery.", "Поцарапал руку о колючки, а мне уже пора в пекарню.", Healing),
        new("The cats on my street refuse to come near me, even with treats.", "Уличные кошки ко мне не подходят даже за угощением.", AnimalAttraction, Love),
        new("I'd like my lantern costume to shine without carrying an actual flame.", "Хочу, чтобы мой костюм фонаря светился сам, без настоящего огня.", Glowing),
        new("I've been awake long enough to hear the milkman make two separate rounds.", "Я так давно не сплю, что слышал, как молочник разносил молоко дважды.", Sleep, Calmness)
    };

    // Only quote a recipe the player can unlock now. Pantry ingredients can be regrown.
    internal static bool TryRecipe(Request request, out AlchemyCatalog.Recipe result, out int cost)
    {
        result = default;
        cost = int.MaxValue;
        if (request == null) return false;
        foreach (var recipe in AlchemyCatalog.Data.recipes)
        {
            if (recipe.main != request.Wants || recipe.hasSide || !recipe.first || !recipe.second) continue;
            if (request == GreenhouseOrder && recipe.first.id != "RedBerry" && recipe.second.id != "RedBerry") continue;
            if (!AlchemySession.Offered(recipe.first) || !AlchemySession.Offered(recipe.second)) continue;
            int price = AlchemySession.Available(recipe.first) ? 0 : recipe.first.price;
            if (recipe.first != recipe.second && !AlchemySession.Available(recipe.second)) price += recipe.second.price;
            if (price >= cost) continue;
            result = recipe;
            cost = price;
        }
        return cost != int.MaxValue;
    }

    internal static bool Opposed(AlchemyEffect a, AlchemyEffect b) =>
        Pair(a, b, Sleep, Energy) || Pair(a, b, Calmness, Hiccups) ||
        Pair(a, b, WeightLoss, WeightGain) || Pair(a, b, Invisibility, Glowing);

    private static bool Pair(AlchemyEffect a, AlchemyEffect b, AlchemyEffect x, AlchemyEffect y) =>
        (a == x && b == y) || (a == y && b == x);
}
