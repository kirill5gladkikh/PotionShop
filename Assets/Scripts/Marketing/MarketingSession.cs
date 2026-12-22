using System.Collections.Generic;
using UnityEngine;

public enum MarketingSource { NormalMarketing, PigeonSpam, PigeonGift, PigeonComplaint }
public enum DeliveryOutcome { Delivered, Rooftop, OwnAdvert, Complaint, Surprise }

[System.Serializable]
public class DeliveryRule
{
    public DeliveryOutcome outcome;
    [Min(0)] public float weight;
    [Min(0)] public int customers;
    public int reputation;
    public DeliveryRule(DeliveryOutcome outcome, float weight, int customers, int reputation)
    {
        this.outcome = outcome; this.weight = weight; this.customers = customers; this.reputation = reputation;
    }
}

public sealed partial class MarketingSession : MonoBehaviour
{
    [Min(1)] public int slotsPerBoard = 3;
    public int posterReputation = 3;
    public DeliveryRule[] deliveries = {
        new DeliveryRule(DeliveryOutcome.Delivered, 56, 6, -4),
        new DeliveryRule(DeliveryOutcome.Rooftop, 13, 0, 0),
        new DeliveryRule(DeliveryOutcome.OwnAdvert, 11, 0, 0),
        new DeliveryRule(DeliveryOutcome.Complaint, 12, 0, -1),
        new DeliveryRule(DeliveryOutcome.Surprise, 8, 0, 0)
    };

    private static readonly List<(int board, int slot)> posters = new();
    private static int salesTowardPosterRemoval;
    private static readonly Dictionary<int, DeliveryOutcome> houses = new();
    private static MarketingSource? pendingSource;
    public static MarketingSource? CurrentSource { get; private set; }
    public static int Visit { get; private set; }
    internal static int Gingerbread { get; private set; }
    internal static int Flights { get; private set; }
    private static int[] chances;
    private static bool secondJokeShown;
    private static readonly HashSet<int> gratefulSpecies = new();
    private static double regularAt = -1;
    // Begin the gap on departure, never while the player is brewing.
    private static double scheduledAt = -1;
    internal const float AdvertisedDelay = 3.5f;
    private const float ScheduledDelay = 8f;
    internal static bool Greeted { get; private set; }
    internal static int ComplaintReply { get; private set; } = -1;
    internal static int LetterHouse { get; private set; } = -1;
    public static int Waiting => pendingSource.HasValue ? 1 : 0;
    internal static bool AdVisit => pendingSource.HasValue || CurrentSource.HasValue;
    internal static bool Reserved => AdVisit;
    internal static bool CanRecruit => !Reserved && CustomerHistory.Active == null;
    internal static bool CanPost => CanRecruit;
    internal static bool CanFly => CanRecruit;
    public static bool Posted(int board, int slot) => posters.Contains((board, slot));
    public static bool Contacted(int house) => houses.ContainsKey(house);
    public static bool ResultAt(int house, out DeliveryOutcome result) => houses.TryGetValue(house, out result);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void ResetSession()
    {
        posters.Clear(); houses.Clear(); pendingSource = CurrentSource = null; Visit = Gingerbread = 0;
        salesTowardPosterRemoval = 0;
        Flights = 0;
        chances = null;
        Greeted = secondJokeShown = false;
        regularAt = scheduledAt = -1;
        ComplaintReply = -1;
        gratefulSpecies.Clear();
        LetterHouse = -1;
    }
    internal static void RecordPotionSale() { if (posters.Count == 0) { salesTowardPosterRemoval = 0; return; } if (++salesTowardPosterRemoval >= 3) { posters.RemoveAt(0); salesTowardPosterRemoval = 0; } }

    public bool Post(int board, int slot)
    {
        if (!CanPost || board < 0 || slot < 0 || slot >= slotsPerBoard || posters.Contains((board, slot))) return false;
        posters.Add((board, slot));
        pendingSource = MarketingSource.NormalMarketing;
        SceneNavigation.Reputation = Mathf.Clamp(SceneNavigation.Reputation + posterReputation, 0, 100);
        NarrativeManager.CampaignResult(MarketingSource.NormalMarketing, 1);
        ChapterSave.Write();
        return true;
    }

    // A map belongs to the next dispatch. Closing it, changing birds or loading a save
    // must not re-roll a house or advance the two story flights.
    internal IReadOnlyList<int> FlightChances(int count)
    {
        if (chances?.Length == count) return chances;
        chances = new int[count];
        int temptingHouse = Flights == 1 ? Random.Range(0, count) : -1;
        float standard = Weight(DeliveryOutcome.Delivered) + Weight(DeliveryOutcome.Complaint);
        for (int i = 0; i < count; i++)
        {
            if (Flights == 0) chances[i] = 100;
            else if (i == temptingHouse) chances[i] = 93;
            else if (Flights == 1)
            {
                // Draw distinct percentages for the remaining five addresses.
                int chance = Random.Range(12, 53);
                while (System.Array.IndexOf(chances, chance, 0, i) >= 0) chance++;
                chances[i] = chance;
            }
            else
            {
                float gift = Weight(DeliveryOutcome.Surprise) * Random.Range(.9f, 4.7f);
                chances[i] = Mathf.RoundToInt(100 * gift / Mathf.Max(.001f, standard + gift));
            }
        }
        ChapterSave.Write();
        return chances;
    }

    internal static bool TakeSecondJoke()
    {
        if (Flights != 1 || secondJokeShown) return false;
        secondJokeShown = true;
        ChapterSave.Write();
        return true;
    }

    private float Weight(DeliveryOutcome outcome)
    {
        var rule = System.Array.Find(deliveries, entry => entry != null && entry.outcome == outcome);
        return rule == null ? 0 : Mathf.Max(0, rule.weight);
    }

    public bool Deliver(int house, out DeliveryOutcome outcome)
    {
        outcome = default;
        if (!CanFly || house < 0) return false;
        int count = StreetDirector.Current ? StreetDirector.Current.homes.Length : chances?.Length ?? house + 1;
        if (house >= count) return false;
        int gift = FlightChances(count)[house];
        if (Flights == 0) outcome = DeliveryOutcome.Surprise;
        else if (Flights == 1) outcome = DeliveryOutcome.Complaint;
        else if (Random.Range(0, 100) < gift) outcome = DeliveryOutcome.Surprise;
        else
        {
            float complaint = Weight(DeliveryOutcome.Complaint);
            outcome = Random.value * (complaint + Weight(DeliveryOutcome.Delivered)) < complaint
                ? DeliveryOutcome.Complaint : DeliveryOutcome.Delivered;
        }

        Flights++;
        chances = null;
        LetterHouse = house;
        houses[house] = outcome;
        pendingSource = outcome switch
        {
            DeliveryOutcome.Surprise => MarketingSource.PigeonGift,
            DeliveryOutcome.Complaint => MarketingSource.PigeonComplaint,
            _ => MarketingSource.PigeonSpam
        };
        NarrativeManager.CampaignResult(pendingSource.Value, 1, outcome);
        ChapterSave.Write();
        return true;
    }

    // Called only at the end of the entrance, when the biscuit lands.
    internal static void FinishGreeting()
    {
        if (!CurrentSource.HasValue || Greeted) return;
        if (CurrentSource == MarketingSource.PigeonGift) Gingerbread++;
        Greeted = true;
        ChapterSave.Write();
    }

    internal static void ReceiveConversationGift()
    {
        Gingerbread++;
        ChapterSave.Write();
    }

    internal static void LoseReputation() =>
        SceneNavigation.Reputation = Mathf.Max(0, SceneNavigation.Reputation - 10);

    internal static bool GiveCookie(CustomerHistory.Visit guest)
    {
        if (Gingerbread <= 0 || guest == null || guest != CustomerHistory.Active || guest.Gifted ||
            CurrentSource == MarketingSource.PigeonComplaint || (CurrentSource.HasValue && !Greeted)) return false;
        Gingerbread--;
        guest.Gifted = true;
        gratefulSpecies.Add(guest.Portrait);
        SceneNavigation.Reputation = Mathf.Min(100, SceneNavigation.Reputation + 10);
        ChapterSave.Write();
        return true;
    }

    internal static int OrderPayment(int portrait, int coins) =>
        gratefulSpecies.Contains(portrait) ? (coins * 3 + 1) / 2 : coins;

    internal static bool ResolveComplaint(int choice)
    {
        if (CurrentSource != MarketingSource.PigeonComplaint || ComplaintReply >= 0) return false;
        switch (choice)
        {
            case 0:
                if (!SceneNavigation.SpendCoins(10, false)) return false;
                break;
            case 1:
                LoseReputation();
                break;
            case 2:
                if (Gingerbread == 0) return false;
                Gingerbread--;
                break;
            default: return false;
        }
        ComplaintReply = choice;
        ChapterSave.Write();
        return true;
    }

    public static void NextCustomer()
    {
        double now = Time.timeAsDouble;
        scheduledAt = now + ScheduledDelay;
        regularAt = now + Random.Range(20f, 60f);
        LetterHouse = -1;
        ComplaintReply = -1;
        Greeted = false;
        Visit++;
        CurrentSource = null;
    }

    internal static void StartClockIfIdle()
    {
        if (regularAt < 0 && !AdVisit && CustomerHistory.Active == null)
            regularAt = Time.timeAsDouble + Random.Range(20f, 60f);
    }

    internal static bool TryAdmitRegular()
    {
        if (AdVisit || CustomerHistory.Active != null) return false;
        double now = Time.timeAsDouble;
        if (now < scheduledAt) return false;
        bool scheduled = CustomerHistory.HasScheduledVisit;
        if (!scheduled && (regularAt < 0 || now < regularAt)) return false;

        regularAt = scheduledAt = -1;
        if (scheduled) CustomerHistory.Ensure(false, SceneNavigation.CurrentCustomer);
        else CustomerHistory.AdmitRegular(SceneNavigation.CurrentCustomer);
        return true;
    }

    internal static bool TryActivateCustomer()
    {
        if (CurrentSource.HasValue) return true;
        if (pendingSource.HasValue) regularAt = scheduledAt = -1;
        CurrentSource = pendingSource;
        pendingSource = null;
        return CurrentSource.HasValue;
    }

    public static string L(string english, string russian) => GameLanguage.IsRussian ? russian : english;
    public static string Greeting() => CurrentSource switch
    {
        MarketingSource.NormalMarketing => L("I saw your notice on the board!", "Я увидел ваше объявление на доске!"),
        MarketingSource.PigeonSpam or MarketingSource.PigeonGift => ChapterOne.PigeonGreeting.Text.Value,
        _ => ""
    };
}
