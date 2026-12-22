using System;
using System.Collections.Generic;

public sealed partial class MarketingSession
{
    [Serializable]
    internal sealed class SavedStreet
    {
        public int visit, current, gingerbread;
        public int letterAddress;
        public int salesTowardPosterRemoval;
        public int flights, complaintChoice;
        public bool secondJokeShown, greeted, clockRunning;
        public float remainingSeconds, scheduledDelay;
        public int[] nextMap, gratefulSpecies;
        public MarketingSource[] waiting;
        public List<int> boards = new(), slots = new(), homes = new();
        public List<DeliveryOutcome> outcomes = new();
    }

    internal static SavedStreet Capture()
    {
        var state = new SavedStreet
        {
            visit = Visit, current = CurrentSource.HasValue ? (int)CurrentSource.Value : -1,
            salesTowardPosterRemoval = MarketingSession.salesTowardPosterRemoval,
            waiting = pendingSource.HasValue ? new[] { pendingSource.Value } : Array.Empty<MarketingSource>(),
            letterAddress = LetterHouse + 1,
            gingerbread = Gingerbread, flights = Flights, secondJokeShown = secondJokeShown,
            nextMap = chances, gratefulSpecies = new List<int>(gratefulSpecies).ToArray(),
            greeted = Greeted, complaintChoice = ComplaintReply + 1,
            clockRunning = regularAt >= 0,
            scheduledDelay = (float)Math.Max(0, scheduledAt - UnityEngine.Time.timeAsDouble),
            remainingSeconds = (float)Math.Max(0, regularAt - UnityEngine.Time.timeAsDouble)
        };
        foreach (var poster in posters)
        {
            state.boards.Add(poster.board);
            state.slots.Add(poster.slot);
        }
        foreach (var entry in houses)
        {
            state.homes.Add(entry.Key);
            state.outcomes.Add(entry.Value);
        }
        return state;
    }

    internal static void Restore(SavedStreet state)
    {
        ResetSession();
        if (state == null) return;
        salesTowardPosterRemoval = Math.Max(0, Math.Min(2, state.salesTowardPosterRemoval));
        Visit = Math.Max(0, state.visit);
        if (Enum.IsDefined(typeof(MarketingSource), state.current)) CurrentSource = (MarketingSource)state.current;
        if (!CurrentSource.HasValue && state.waiting?.Length > 0 && Enum.IsDefined(typeof(MarketingSource), state.waiting[0]))
            pendingSource = state.waiting[0];
        Gingerbread = Math.Max(0, state.gingerbread);
        // A legacy rooftop failure did not deliver a gift, so it does not spend flight one.
        Flights = Math.Max(0, state.flights);
        if (Flights == 0 && state.outcomes?.Contains(DeliveryOutcome.Surprise) == true)
            Flights = state.outcomes.Count;
        chances = state.nextMap;
        secondJokeShown = state.secondJokeShown;
        Greeted = state.greeted && CurrentSource.HasValue;
        if (CurrentSource == MarketingSource.PigeonComplaint && state.complaintChoice is >= 1 and <= 3)
            ComplaintReply = state.complaintChoice - 1;
        foreach (int portrait in state.gratefulSpecies ?? Array.Empty<int>()) gratefulSpecies.Add(portrait);
        if (state.clockRunning)
        {
            regularAt = UnityEngine.Time.timeAsDouble + Math.Max(0, state.remainingSeconds);
            scheduledAt = UnityEngine.Time.timeAsDouble + Math.Max(0, state.scheduledDelay);
        }
        LetterHouse = state.letterAddress - 1;
        if (state.boards != null && state.slots != null)
            for (int i = 0; i < Math.Min(state.boards.Count, state.slots.Count); i++)
                if (!posters.Contains((state.boards[i], state.slots[i]))) posters.Add((state.boards[i], state.slots[i]));
        if (state.homes != null && state.outcomes != null)
            for (int i = 0; i < Math.Min(state.homes.Count, state.outcomes.Count); i++)
                houses[state.homes[i]] = state.outcomes[i];
    }
}
