using System.Collections.Generic;
using UnityEngine;
using static AlchemyEffect;

internal static partial class CustomerHistory
{
    internal enum Rating { Correct, Partial, Incorrect, Opposite }
    internal enum Look { None, Oversized, Garden, Glowing, Tired, Pigeons, Magic }
    internal enum Resolution { Pending, Retry, Free, Refunded, Excused, Repaired, Unresolved }

    internal sealed class Visit
    {
        public int Id, Portrait, BaselinePayment, Payment, ReturnAfter;
        public CustomerRequests.Request Request;
        public AlchemyBatch Potion;
        public AlchemyEffect Effect;
        public AlchemyEffect? Side;
        public Rating Outcome;
        public Look Appearance;
        public Resolution State;
        public bool Unexpected, WasServed, Reviewed, OpeningCustomer, GreenhouseOrder;
        public bool FairOrder, Gifted;
        internal CustomerTalk Talk;

        internal bool MatchesOrder(PotionInventory.StoredPotion potion)
        {
            if (potion == null) return false;
            if (GreenhouseOrder) return potion.Batch?.Main == Healing && potion.hasHomegrownBerry;
            if (FairOrder) return potion.Batch?.Main == Request.Wants && !potion.Batch.Side.HasValue;
            return MainEffect(potion) == Request.Wants;
        }

        internal PotionInventory.StoredPotion OrderBottle()
        {
            var inventory = PotionInventory.Instance;
            if (!inventory) return null;
            PotionInventory.StoredPotion infusing = null;
            foreach (var bottle in inventory.potions)
            {
                if (!MatchesOrder(bottle)) continue;
                if (inventory.IsReady(bottle)) return bottle;
                if (bottle.isInfusing && bottle.slotIndex >= 0) infusing = bottle;
            }
            return infusing;
        }
        internal string ViewedRecipe;
        public readonly List<AlchemyBatch> Deliveries = new();
        public StoryText Incident;
        public readonly List<StoryText> Dialogue = new();
        public ChapterOne.Line[] ReturnLines;
        public string Complaint => string.Join(" ", System.Array.ConvertAll(ReturnLines, line => line.Text.Value));
    }

    internal readonly struct Settlement
    {
        public readonly int Coins, Reputation;
        public readonly Rating Rating;
        public readonly bool Unexpected, Discovered;
        public readonly StoryText Reaction;
        public readonly StoryText? Manifestation;

        public Settlement(int coins, int reputation, Rating rating, bool unexpected, bool discovered,
            StoryText reaction, StoryText? manifestation)
        {
            Coins = coins;
            Reputation = reputation;
            Rating = rating;
            Unexpected = unexpected;
            Discovered = discovered;
            Reaction = reaction;
            Manifestation = manifestation;
        }
    }

    private static readonly List<Visit> history = new();
    internal static IEnumerable<Visit> Records => history;
    internal static Visit Active { get; private set; }
    internal static bool IsReturning { get; private set; }
    private static int next, orderIndex;
    private static readonly List<int> deferred = new();

    private static CustomerRequests.Request NextOrder()
    {
        var requests = CustomerRequests.Regular;
        bool Ready(int index) => CustomerRequests.TryRecipe(requests[index], out _, out int price)
            && price <= SceneNavigation.Coins;

        // Return postponed orders in their original order as soon as the ingredients unlock.
        for (int i = 0; i < deferred.Count; i++)
        {
            int index = deferred[i];
            if (!Ready(index)) continue;
            deferred.RemoveAt(i);
            return requests[index];
        }
        for (int i = 0; i < requests.Length; i++)
        {
            int index = orderIndex;
            orderIndex = (orderIndex + 1) % requests.Length;
            if (Ready(index)) return requests[index];
            if (!deferred.Contains(index)) deferred.Add(index);
        }
        return CustomerRequests.First;
    }
    private static Visit waitingDuringCommission;
    private static bool waitingVisitWasReturning;

    private static bool fairGifted;
    private static CustomerTalk fairTalk;
    internal static bool HasScheduledVisit => !MarketingSession.Reserved && (waitingDuringCommission != null || ChapterTwo.CommissionWaiting ||
        WinterFairStory.TakingOrders && CustomerRequests.TryRecipe(WinterFairStory.Order, out _, out int price) &&
        price <= SceneNavigation.Coins);

    internal static void Reset()
    {
        Active?.Talk?.Cancel();
        history.Clear();
        Active = null;
        IsReturning = false;
        fairGifted = false;
        fairTalk = null;
        next = 1;
        orderIndex = 0;
        deferred.Clear();
        waitingDuringCommission = null;
        waitingVisitWasReturning = false;
    }

    internal static Visit Ensure(bool story, int portrait)
    {
        if (Active != null) return Active;
        if (!story && !MarketingSession.Reserved && waitingDuringCommission != null)
        {
            Active = waitingDuringCommission;
            IsReturning = waitingVisitWasReturning;
            waitingDuringCommission = null;
            waitingVisitWasReturning = false;
            return Active;
        }
        if (!story && !MarketingSession.Reserved && ChapterTwo.CommissionWaiting)
        {
            var requestForHarvest = CustomerRequests.GreenhouseOrder;
            Active = new Visit { Id = next++, Portrait = 1,
                Request = requestForHarvest, BaselinePayment = 35, GreenhouseOrder = true };
            Active.Dialogue.Add(requestForHarvest.Problem);
            history.Add(Active);
        }
        else if (!story && !MarketingSession.Reserved && WinterFairStory.TakingOrders)
        {
            var fairOrder = WinterFairStory.Order;
            if (CustomerRequests.TryRecipe(fairOrder, out _, out int price) && price <= SceneNavigation.Coins)
            {
                Active = new Visit { Id = next++, Portrait = WinterFairStory.Portrait, Request = fairOrder,
                    BaselinePayment = 35, FairOrder = true, Gifted = fairGifted, Talk = fairTalk };
                fairGifted = false;
                fairTalk = null;
                Active.Dialogue.Add(fairOrder.Problem);
                history.Add(Active);
            }
        }
        if (Active != null) return Active;
        var request = story ? CustomerRequests.First : NextOrder();
        if (story && orderIndex == 0) orderIndex = 1;
        Active = new Visit { Id = next++, Portrait = portrait, Request = request, OpeningCustomer = story,
            BaselinePayment = Mathf.Max(1, AlchemyCatalog.Data.basePayment + 5 * portrait) };
        Active.Dialogue.Add(request.Problem);
        history.Add(Active);
        return Active;
    }

    internal static void Next()
    {
        Active?.Talk?.Cancel();
        if (!IsReturning && Active?.GreenhouseOrder != true && Active?.FairOrder != true)
            SceneNavigation.CurrentCustomer = (SceneNavigation.CurrentCustomer + 1) % 3;
        MarketingSession.NextCustomer();
        if (Active != null && (Active.GreenhouseOrder || Active.FairOrder))
        {
            bool openingResolved = waitingVisitWasReturning && waitingDuringCommission?.OpeningCustomer == true &&
                waitingDuringCommission.State == Resolution.Repaired;
            if (openingResolved)
            {
                waitingDuringCommission = null;
                waitingVisitWasReturning = false;
            }
        }
        Active = null;
        IsReturning = false;
    }

    // A return takes a regular slot, never the place of an advertised visitor.
    internal static void AdmitRegular(int portrait)
    {
        foreach (var customer in history)
        {
            if (customer.OpeningCustomer && WinterFairStory.Active) continue;
            if (!customer.WasServed || customer.ReturnLines == null || customer.State != Resolution.Pending ||
                customer.ReturnAfter > AlchemySession.Sales) continue;
            Active = customer;
            Active.Gifted = false;
            Active.Talk = null; // A complaint is a new visit, even though it refers to the original sale.
            IsReturning = true;
            foreach (var line in customer.ReturnLines) customer.Dialogue.Add(line.Text);
            return;
        }
        Ensure(false, portrait);
    }

    internal static bool CanServe => !IsReturning || Active.State == Resolution.Pending ||
        Active.State == Resolution.Free || Active.State == Resolution.Retry;

    private static AlchemyEffect MainEffect(PotionInventory.StoredPotion potion) =>
        potion.Batch?.Main ?? (potion.potionName switch
        {
            PotionRecipes.Healing => Healing,
            PotionRecipes.Energy => Energy,
            PotionRecipes.Sleep => Sleep,
            _ => Useless
        });

    internal static Settlement Serve(PotionInventory.StoredPotion potion)
    {
        Visit customer = Active;
        AlchemyEffect effect = MainEffect(potion);
        AlchemyEffect? side = potion.Batch?.Side;
        Rating rating = Assess(customer.Request, effect, side);
        bool unexpected = side.HasValue && side != customer.Request.Wants && side != customer.Request.Helpful;
        bool discovered = AlchemySession.Discover(potion.Batch);
        AlchemySession.RecordSale();
        if (!(IsReturning && customer.State == Resolution.Free)) MarketingSession.RecordPotionSale();
        var catalog = AlchemyCatalog.Data;
        var terms = rating switch
        {
            Rating.Correct => catalog.correct,
            Rating.Partial => catalog.partial,
            Rating.Opposite => catalog.opposite,
            _ => catalog.incorrect
        };
        int coins = IsReturning && customer.State == Resolution.Free ? 0 :
            Mathf.Max(catalog.minimumPayment, Mathf.RoundToInt(customer.BaselinePayment * terms.pay));
        coins = SceneNavigation.PaymentWithReputation(MarketingSession.OrderPayment(customer.Portrait, coins));
        // Unexpected effects have their own reaction and settlement, even for an incorrect potion.
        int reputation = rating == Rating.Incorrect && !unexpected
            ? -10
            : terms.reputation + (unexpected ? catalog.sideEffectReputation : 0);
        if (IsReturning && (rating == Rating.Correct || rating == Rating.Partial)) reputation += catalog.repairReputation;

        StoryText reaction = ReactionFor(customer, rating, unexpected, side);
        var result = AlchemyCatalog.Describe(effect);
        StoryText? manifestation = (discovered || rating == Rating.Opposite) && !string.IsNullOrEmpty(result.englishReaction)
            ? new StoryText(result.englishReaction, result.russianReaction) : null;
        if (manifestation.HasValue) customer.Dialogue.Add(manifestation.Value);
        customer.Dialogue.Add(reaction);
        if (potion.Batch != null) customer.Deliveries.Add(potion.Batch);
        if (IsReturning)
        {
            customer.State = rating == Rating.Correct || rating == Rating.Partial ? Resolution.Repaired : Resolution.Unresolved;
            return new Settlement(coins, reputation, rating, unexpected, discovered, reaction, manifestation);
        }

        customer.WasServed = true;
        customer.Potion = potion.Batch;
        customer.Effect = effect;
        customer.Side = side;
        customer.Outcome = rating;
        customer.Unexpected = unexpected;
        customer.Payment = coins;
        if (customer.FairOrder && WinterFairStory.Progress == WinterFairStory.Step.Fox)
            foreach (var earlier in history)
                if (earlier.OpeningCustomer && earlier.State == Resolution.Pending)
                    earlier.State = Resolution.Repaired;
        DescribeIncident(customer);
        customer.ReturnAfter = customer.ReturnLines == null ? int.MaxValue : AlchemySession.Sales + Mathf.Max(1, catalog.salesBeforeReturn);
        return new Settlement(coins, reputation, rating, unexpected, discovered, reaction, manifestation);
    }

    private static Rating Assess(CustomerRequests.Request request, AlchemyEffect effect, AlchemyEffect? side)
    {
        if (effect == request.Wants) return Rating.Correct;
        if (CustomerRequests.Opposed(request.Wants, effect)) return Rating.Opposite;
        if (request.Helpful == effect || side == request.Wants) return Rating.Partial;
        return Rating.Incorrect;
    }

    private static StoryText ReactionFor(Visit customer, Rating rating, bool unexpected, AlchemyEffect? side)
    {
        if (unexpected)
        {
            var effect = AlchemyCatalog.Describe(side.Value);
            return new StoryText("Well, I definitely noticed something else too: " + effect.englishEffect + ".",
                "Что-то ещё я точно заметил: " + effect.russianEffect + ".");
        }
        return rating switch
        {
            Rating.Correct when customer.OpeningCustomer && !IsReturning => new(
                "Thank you! I'm looking forward to a quiet night for once.",
                "Спасибо! Наконец-то я смогу спокойно поспать."),
            Rating.Correct when customer.GreenhouseOrder => new(
                "Thank you! My hands feel better already. Back to kneading dough!",
                "Спасибо! Рукам уже легче. Пора снова месить тесто!"),
            Rating.Correct when customer.FairOrder && WinterFairStory.Progress == WinterFairStory.Step.Fox => new(
                "Thanks! I'll set two alarms this time.",
                "Спасибо! На этот раз поставлю два будильника."),
            Rating.Correct when customer.FairOrder && WinterFairStory.Progress == WinterFairStory.Step.Porter => new(
                "Ah, my back! I can stand up straight again. Thank you!",
                "Ох, спина! Наконец-то могу выпрямиться. Спасибо!"),
            Rating.Correct when customer.FairOrder && WinterFairStory.Progress == WinterFairStory.Step.Baker => new(
                "Thanks! Six trays of pies, here I come!",
                "Спасибо! Ну, держитесь, шесть противней пирогов!"),
            Rating.Correct when customer.FairOrder && WinterFairStory.Progress == WinterFairStory.Step.Musician => new(
                "Thank you! Maybe tonight the drums will finally go quiet.",
                "Спасибо! Может, сегодня ночью барабаны наконец стихнут."),
            Rating.Correct => new("That's exactly what I needed. Thank you!", "Как раз то, что мне было нужно. Спасибо!"),
            Rating.Partial => new("It's helping a little. That's a start.", "Немного полегчало. Уже что-то."),
            Rating.Opposite => new("I feel quite the reverse of what I asked for.", "Получилось ровно наоборот."),
            _ => new("I think you’re trying to scam me...", "Кажется, это не помогло. Зато флакон чудесный.")
        };
    }

    private static void DescribeIncident(Visit visit)
    {
        // A return belongs to the original sale. Never infer a complaint from
        // the most recent bottle, the customer's portrait or a conversation.
        bool wrong = visit.Effect != visit.Request.Wants;
        bool unwanted = visit.Side.HasValue
            ? visit.Side != visit.Request.Wants && visit.Side != visit.Request.Helpful
            : visit.Unexpected; // A legacy checkpoint may only contain the flag.
        bool failed = wrong && (visit.Outcome == Rating.Incorrect || visit.Outcome == Rating.Opposite ||
            (visit.OpeningCustomer && visit.Outcome == Rating.Partial));
        if (!failed && !unwanted) return;

        var sold = AlchemyCatalog.Describe(visit.Effect);
        var wanted = AlchemyCatalog.Describe(visit.Request.Wants);
        var reminder = wrong
            ? new StoryText($"You sold me the {sold.englishName}, but I asked for the {wanted.englishName}.",
                $"Вы продали мне «{sold.russianName}», а мне нужно было «{wanted.russianName}».")
            : new StoryText($"You sold me the {sold.englishName} I asked for.",
                $"Вы продали мне «{sold.russianName}». С заказом всё верно.");

        var lines = new List<ChapterOne.Line> { new(ChapterOne.Speaker.Customer, reminder) };
        if (wrong)
        {
            var effect = Experience(visit.Effect);
            lines.Add(new ChapterOne.Line(ChapterOne.Speaker.Customer,
                $"One sip and {effect.en}.", $"После глотка {effect.ru}."));
        }
        if (visit.Side.HasValue)
        {
            var side = Experience(visit.Side.Value);
            string en = wrong ? "There was a side effect too" : "After one sip I noticed a side effect";
            string ru = wrong ? "Был ещё и побочный эффект" : "После глотка проявился побочный эффект";
            lines.Add(new ChapterOne.Line(ChapterOne.Speaker.Customer, $"{en} — {side.en}.", $"{ru} — {side.ru}."));
        }
        else if (unwanted)
            lines.Add(new ChapterOne.Line(ChapterOne.Speaker.Customer,
                "I tried it and felt an unexpected side effect.", "После глотка проявился неожиданный побочный эффект."));

        visit.ReturnLines = lines.ToArray();
        (visit.Appearance, visit.Incident) = (visit.Request.Wants, visit.Effect) switch
        {
            (WeightLoss, WeightGain) => (Look.Oversized, new StoryText("Customer asked to lose weight. Tailor called in reinforcements.", "Покупатель хотел похудеть. Портной вызвал подмогу.")),
            (HairGrowth, PlantGrowth) => (Look.Garden, new StoryText("Customer requested hair growth. Received a small garden instead.", "Покупатель хотел отрастить волосы. Получил небольшой сад.")),
            (Invisibility, Glowing) => (Look.Glowing, new StoryText("Customer wanted to become invisible. Became a lighthouse.", "Покупатель хотел стать невидимым. Стал маяком.")),
            (Sleep, Energy) => (Look.Tired, new StoryText("Customer spent the night reorganizing the entire pantry.", "Покупатель всю ночь переставлял припасы в кладовой.")),
            (Love, AnimalAttraction) => (Look.Pigeons, new StoryText("The customer is now a very popular pigeon enthusiast.", "Покупатель теперь пользуется особой популярностью у голубей.")),
            (_, PigeonSpeech) when wrong => (Look.Pigeons, new StoryText("The customer filed a complaint with the pigeons.", "Покупатель подал жалобу в голубиную канцелярию.")),
            _ => (Look.Magic, reminder)
        };
    }

    private static (string en, string ru) Experience(AlchemyEffect effect) => effect switch
    {
        Healing => ("my scratches healed", "у меня зажили царапины"),
        Energy => ("I was wide awake all night", "мне всю ночь не спалось"),
        Sleep => ("I fell fast asleep", "меня тут же сморил сон"),
        Strength => ("I could lift a cart with one paw", "я могу поднять телегу одной лапой"),
        WeightLoss => ("my clothes were too loose", "на мне повисла вся одежда"),
        WeightGain => ("my coat wouldn't button up", "у меня перестало застёгиваться пальто"),
        Appetite => ("I was hungry enough to eat a whole pie", "мне захотелось съесть целый пирог"),
        Calmness => ("I felt much calmer", "мне стало гораздо спокойнее"),
        Confidence => ("I finally felt sure of myself", "у меня появилась уверенность в себе"),
        Invisibility => ("nobody could see me", "меня никто не видит"),
        Glowing => ("I started glowing in the dark", "я свечусь в темноте"),
        PlantGrowth => ("the twig in my pocket grew leaves", "ветка в моём кармане пустила листья"),
        HairGrowth => ("my fur started growing like mad", "у меня вовсю растёт шерсть"),
        VoiceChanging => ("my voice sounded completely different", "у меня изменился голос"),
        Speed => ("I could outrun the mail coach", "я бегаю быстрее почтовой кареты"),
        Laughter => ("I couldn't stop laughing", "я не могу перестать смеяться"),
        Love => ("everyone seemed charming to me", "все вокруг кажутся мне очаровательными"),
        AnimalAttraction => ("a flock of pigeons followed me home", "за мной до дома увязалась стая голубей"),
        PigeonSpeech => ("I started speaking pigeon", "я говорю по-голубиному"),
        Nightmare => ("I had terrible nightmares", "мне снятся кошмары"),
        Honesty => ("I blurted out every thought", "я говорю вслух всё, что думаю"),
        ExcessiveConfidence => ("I felt like I could do anything", "мне кажется, что я могу всё на свете"),
        Hiccups => ("I couldn't stop hiccupping", "меня замучила икота"),
        Wisdom => ("I started giving strange advice", "я раздаю странные советы"),
        _ => ("nothing happened at all", "я совершенно ничего не чувствую")
    };
}
