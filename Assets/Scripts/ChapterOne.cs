internal readonly struct StoryText
{
    private readonly string english;
    private readonly string russian;

    public StoryText(string english, string russian)
    {
        this.english = english;
        this.russian = russian;
    }

    public string Value => GameLanguage.IsRussian ? russian : english;
}

internal static class ChapterOne
{
    internal enum Speaker { Thought, Player, Customer }
    internal readonly struct Line
    {
        public readonly Speaker Speaker;
        public readonly StoryText Text;
        public Line(Speaker speaker, string english, string russian)
        {
            Speaker = speaker;
            Text = new StoryText(english, russian);
        }
        public Line(Speaker speaker, StoryText text) { Speaker = speaker; Text = text; }
    }

    private static Line Think(string en, string ru) => new Line(Speaker.Thought, en, ru);
    private static Line Say(string en, string ru) => new Line(Speaker.Player, en, ru);
    private static Line Hear(string en, string ru) => new Line(Speaker.Customer, en, ru);

    internal static readonly Line[] Opening = {
        Think("I've always dreamed of opening my own potion shop.", "Я всегда мечтал открыть свою лавку зелий."),
        Think("I imagined crowds of customers, piles of gold, and a luxurious life.", "Я представлял толпы покупателей, горы золота и жизнь в роскоши."),
        Think("Well...", "Ну…"),
        Think("At least I have a shop.", "Лавка у меня уже есть.")
    };
    internal static readonly Line Wall = Think("Let's call it vintage.", "Назовём это винтажем.");
    internal static readonly Line Window = Think("Free ventilation. Even when it's closed.", "Бесплатное проветривание. Даже когда окно закрыто.");
    internal static readonly Line Counter = Think("Minimalism. Very expensive aesthetic. Probably.", "Минимализм. Очень дорогой стиль. Наверное.");
    internal static readonly Line WaitForCustomer = Think("Now all I need is my first customer.", "Осталось дождаться первого покупателя.");
    internal static readonly Line[] MarketingRealization = {
        Think("...", "…"),
        Think("Business is booming.", "Бизнес процветает."),
        Think("It is not.", "Ничего подобного."),
        Think("Wait. Does anyone even know this shop exists?", "Погодите. А кто-нибудь вообще знает, что эта лавка существует?"),
        Think("Right. Marketing.", "Точно. Реклама.")
    };
    internal static readonly Line[] Board = {
        Think("Alright. I need to advertise my business.", "Так. Надо дать рекламу."),
        Think("Professionally. Responsibly. Like a respectable business owner.", "Профессионально. Ответственно. Как подобает солидному предпринимателю.")
    };
    internal static readonly Line[] Bird = {
        Think("Or...", "Или…"),
        Think("I could hire someone.", "Можно кого-нибудь нанять."),
        Think("Someone with very low salary expectations.", "Кого-нибудь, кто согласится работать за сущие зёрнышки.")
    };
    internal static readonly Line BoardGreeting = Hear("I saw your notice on the board!", "Я увидел ваше объявление на доске!");
    internal static readonly Line PigeonGreeting = Hear("Your pigeon brought me a flyer!", "Ваш голубь принёс мне объявление!");
    internal static readonly Line AdvertisementWorked = Think("The flyer worked!", "Листовка сработала!");
    internal static readonly Line Gingerbread = Hear("And I have a gift for you. Here's a gingerbread cookie!",
        "А у меня для вас подарок. Вот, имбирное печенье!");
    internal static readonly Line CookieTip = Think("Drag a cookie from the plate to a customer, or save it to make peace with an angry visitor.",
        "Перетащите печенье с тарелки на покупателя или приберегите его, чтобы помириться с рассерженным гостем.");
    internal static readonly Line SecondFlight = Say("That's it, I'll never have to buy cookies again!",
        "Вот и всё, печенье теперь можно не покупать!");
    internal static readonly Line[] FirstOrder = {
        Hear("Could you brew me a sleep potion?", "Можете приготовить мне зелье для сна?"),
        Say("Y-yes, of course!", "Д-да, конечно!")
    };
    internal static readonly Line[] EmptyAfterSale = {
        Think("I could wait for the next customer… or go outside and advertise again.",
            "Можно подождать следующего покупателя… Или выйти на улицу и снова дать рекламу.")
    };
    internal static readonly Line PigeonResident = Hear(
        "Your pigeon crapped all over my windowsill. I demand compensation!",
        "Ваш голубь обосрал мне весь подоконник! Я требую компенсацию");
    internal static readonly Line[] PigeonReplies = {
        Say("Here are ten coins. I hope that covers a rag and the emotional damage.",
            "Вот десять монет. Надеюсь, хватит на тряпку и моральный ущерб."),
        Say("What's it got to do with me? Take it up with the pigeon.",
            "А я тут при чём? С голубем и разбирайтесь."),
        Say("How about we make peace over a cookie?", "А если мириться будем за печеньем?")
    };
    internal static readonly Line[] Sale = {
        Think("My first customer.", "Мой первый покупатель."),
        Think("My first sale.", "Первая продажа."),
        Think("My first possible lawsuit.", "Мой первый возможный судебный иск.")
    };
    internal static readonly Line[] Mold = {
        Think("Probably.", "Наверное."),
        Hear("Is that mold on your wall?", "У вас на стене плесень?"),
        Say("It's decorative.", "Это украшение."),
        Hear("It moved.", "Оно пошевелилось."),
        Say("It's interactive.", "Интерактивное украшение.")
    };

    internal static readonly StoryText Title = new("BUSINESS IS BOOMING!", "БИЗНЕС ПРОЦВЕТАЕТ!");
    internal static readonly StoryText TitleAside = new("It is not.", "Ничего подобного.");
    internal static readonly StoryText NextTitle = new("TECHNICALLY PROFITABLE", "ТЕХНИЧЕСКИ ПРИБЫЛЬНО");
    internal static readonly StoryText PosterStart = new("Time to become a legitimate business owner.", "Пора стать настоящим предпринимателем.");
    internal static readonly StoryText[] PosterSuccess = {
        new("Look at that. Professional advertising.", "Вот она, профессиональная реклама."),
        new("I'm practically a marketing genius.", "Да я почти гений маркетинга.")
    };
    internal static readonly StoryText[] PigeonCaught = {
        new("My first employee.", "Мой первый сотрудник."),
        new("Our company offers excellent career opportunities.", "Наша компания предлагает отличные карьерные перспективы."),
        new("Mostly seeds.", "В основном зерно.")
    };
    internal static readonly StoryText PigeonLaunch = new("I'll go see if it worked.", "Пойду проверю, сработало ли.");
    internal static readonly StoryText PigeonSuccess = new("That was surprisingly effective.", "На удивление действенно.");
    internal static readonly StoryText Return = new("Now let's see if any of that actually worked.", "Теперь посмотрим, был ли от этого толк.");
    internal static readonly StoryText OldWall = new("I hope that's mold and not a new form of life.", "Надеюсь, это плесень, а не новая форма жизни.");
    internal static readonly StoryText OldWindow = new("Who needs air conditioning when you have structural damage?", "Зачем кондиционер, когда есть щели в раме?");
    internal static readonly StoryText EmptyTill = new("My financial reserves consist entirely of optimism.", "Мои финансовые резервы целиком состоят из оптимизма.");
    internal static readonly StoryText EmptyShelf = new("Everything is sold out. Technically.", "Всё распродано. Технически.");
    internal static readonly StoryText Upgrade = new("This place is starting to look almost legal.", "Теперь лавка выглядит почти законно.");
    internal static readonly StoryText Broke = new("And that's how empires end.", "А вот так империи рушатся.");
    internal static readonly StoryText Complaint = new("All publicity is good publicity. Probably.", "Любая реклама полезна. Наверное.");
}
