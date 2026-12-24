using System.Linq;
using static ChapterOne.Speaker;
using Line = ChapterOne.Line;
using Request = CustomerRequests.Request;

internal static class WinterFairStory
{
    internal enum Step { Fox, Porter, Baker, Musician, Fair, BackToShop, Complete }
    internal static Step Progress { get; private set; }
    internal static bool Active => ChapterTwo.Progress == ChapterTwo.Step.Complete && Progress != Step.Complete;
    internal static bool TakingOrders => Active && Progress < Step.Fair;

    private static readonly Request porter = new("I carried the fair stalls here. Now my back needs a word with you. Something healing, please.",
        "Я притащил сюда прилавки для ярмарки. Теперь моя спина хочет с вами поговорить. Мне бы лечебное зелье.", AlchemyEffect.Healing);
    private static readonly Request baker = new("I have six trays to bake before the fair. A little energy would help.",
        "К ярмарке нужно испечь шесть противней пирогов. Мне бы немного бодрости.", AlchemyEffect.Energy);
    private static readonly Request musician = new("After rehearsal I still hear the drums. Could you make me something for sleep?",
        "После репетиции у меня в голове всё ещё гремят барабаны. Сварите мне что-нибудь для сна?", AlchemyEffect.Sleep);

    internal static readonly StoryText ThirdTitle = new("A Familiar Knock", "Знакомый стук");
    internal static readonly StoryText FourthTitle = new("Three Bottles for the Fair", "Три флакона для ярмарки");
    internal static readonly StoryText FifthTitle = new("The Winter Fair", "Зимняя ярмарка");

    internal static void Restore(Step step) => Progress = step >= Step.Fox && step <= Step.Complete ? step : Step.Fox;
    internal static void Advance() => Progress++;

    internal static Request Order => Progress switch
    {
        Step.Fox => FoxOrder(),
        Step.Porter => porter,
        Step.Baker => baker,
        Step.Musician => musician,
        _ => null
    };

    internal static int Portrait => Progress switch
    {
        Step.Porter => 2,
        Step.Baker => 1,
        Step.Musician => 2,
        _ => 0
    };

    private static Request FoxOrder()
    {
        var first = CustomerHistory.Records.FirstOrDefault(visit => visit.OpeningCustomer && visit.WasServed);
        if (first?.Outcome == CustomerHistory.Rating.Correct && !first.Unexpected)
            return new Request("I slept until noon. The neighbors thought I'd left town. Could you make me another sleep potion?",
                "Я проспал до обеда. Соседи решили, что я уехал. Сварите мне ещё одно зелье для сна?", AlchemyEffect.Sleep);
        if (first?.Outcome == CustomerHistory.Rating.Correct)
            return new Request("I did get some sleep, though getting there was an adventure. Could we try a plain sleep potion this time?",
                "Уснуть я всё-таки смог, хотя по дороге случилось всякое. Можно на этот раз простое зелье для сна?", AlchemyEffect.Sleep);
        if (first != null)
            return new Request("I'm still losing sleep. The baker says you've been growing your own ingredients. Shall we give that sleep potion another try?",
                "Я всё ещё плохо сплю. Пекарь говорит, вы теперь сами выращиваете ингредиенты. Попробуем ещё раз со снотворным?", AlchemyEffect.Sleep);
        return new Request("Good to see you again. Could you make me a sleep potion?",
            "Рад снова вас видеть. Сварите мне зелье для сна?", AlchemyEffect.Sleep);
    }

    internal static StoryText Objective => Progress switch
    {
        Step.Fox => new("Chapter 3 · Brew a sleep potion for the fox", "Глава 3 · Сварите лису зелье для сна"),
        Step.Porter => new("Chapter 4 · Healing potion for the porter", "Глава 4 · Лечебное зелье для грузчика"),
        Step.Baker => new("Chapter 4 · Energy potion for the baker", "Глава 4 · Зелье бодрости для пекаря"),
        Step.Musician => new("Chapter 4 · Sleep potion for the musician", "Глава 4 · Зелье для сна музыкантке"),
        Step.Fair => new("Chapter 5 · Step outside for the winter fair", "Глава 5 · Выйдите на улицу к зимней ярмарке"),
        _ => new("Chapter 5 · Return to the shop", "Глава 5 · Вернитесь в лавку")
    };

    internal static readonly Line[] Invitation =
    {
        new(Customer, "I'll tell the fair organizer where I got this. She needs someone to brew a few potions for the fair.",
            "Расскажу распорядительнице ярмарки, где я взял зелье. Она как раз ищет, кто сварит несколько зелий для ярмарки."),
        new(Thought, "The fox is recommending me for the fair. I think that makes him head of advertising now.",
            "Лис рекомендует меня для ярмарки. Кажется, теперь он заведует рекламой."),
        new(Thought, "The next morning, a note arrives from the fair organizer.",
            "На следующее утро приходит записка от распорядительницы ярмарки."),
        new(Thought, "One healing potion for the porter.\nOne energy potion for the baker.\nOne sleep potion for the musician.",
            "Лечебное зелье для грузчика.\nЗелье бодрости для пекаря.\nСнотворное для музыкантки."),
        new(Thought, "Three bottles. I'll tell her to send them in one at a time.",
            "Три флакона. Попрошу её присылать покупателей по одному.")
    };

    internal static readonly Line[] FairLines =
    {
        new(Thought, "The porter is carrying benches again. The baker waves from behind some pies.",
            "Грузчик снова таскает скамейки. Пекарь машет мне из-за горы пирогов."),
        new(Thought, "The musician just told me she finally slept after last night's rehearsal. She still brought her drum.",
            "Музыкантка только что сказала, что после вчерашней репетиции наконец выспалась. Барабан всё равно принесла."),
        new(Customer, "That's the shop I told you about. See? We have a potion maker of our own now.",
            "Вот та самая лавка, про которую я говорил. Видишь? Теперь у нас есть свой зельевар.")
    };

    internal static readonly Line[] Closing =
    {
        new(Thought, "I used to dream about the sound of coins. Funny how fond I've grown of that bell over the door.",
            "Помню, как мечтал о звоне монет. А теперь больше всего люблю этот колокольчик над дверью."),
        new(Player, "Come in. What can I brew for you?", "Входите. Что вам сварить?")
    };
}
