using System;
using System.Collections.Generic;
using UnityEngine;

internal static partial class CustomerHistory
{
    [Serializable]
    internal sealed class SavedQueue
    {
        public int nextId, cursor, current, waiting;
        public bool returning, waitingReturn, fairGifted, fairDeparture;
        public CustomerTalk fairTalk;
        public int[] deferredOrders;
        public List<SavedVisit> visits = new();
    }

    [Serializable]
    internal sealed class SavedVisit
    {
        public int id, portrait, request, quote, paid, returnAt;
        public bool opening, greenhouse, served, unexpected, reviewed, gifted;
        public Rating rating;
        public Resolution resolution;
        public AlchemyEffect effect, side;
        public bool hasSide;
        public string recipe;
        public CustomerTalk talk;
    }

    internal static SavedQueue Capture()
    {
        bool fairVisit = Active?.FairOrder == true;
        var state = new SavedQueue
        {
            nextId = next, cursor = orderIndex, deferredOrders = deferred.ToArray(),
            current = (fairVisit ? waitingDuringCommission : Active)?.Id ?? 0,
            returning = fairVisit ? waitingVisitWasReturning : IsReturning,
            waiting = fairVisit ? 0 : waitingDuringCommission?.Id ?? 0,
            waitingReturn = !fairVisit && waitingVisitWasReturning,
            fairDeparture = fairVisit && Active.WasServed,
            fairGifted = fairVisit ? !Active.WasServed && Active.Gifted : fairGifted,
            fairTalk = fairVisit ? (Active.WasServed ? null : Active.Talk) : fairTalk
        };
        foreach (var v in history)
        {
            if (v.FairOrder || (v != Active && v != waitingDuringCommission && !v.OpeningCustomer && v.ReturnLines == null))
                continue;
            state.visits.Add(new SavedVisit
            {
                id = v.Id, portrait = v.Portrait, request = Array.IndexOf(CustomerRequests.Regular, v.Request),
                quote = v.BaselinePayment, paid = v.Payment, returnAt = v.ReturnAfter, opening = v.OpeningCustomer,
                greenhouse = v.GreenhouseOrder, served = v.WasServed, unexpected = v.Unexpected, reviewed = v.Reviewed,
                talk = v.Talk, gifted = v.Gifted, rating = v.Outcome, resolution = v.State, effect = v.Effect,
                hasSide = v.Side.HasValue, side = v.Side.GetValueOrDefault(), recipe = v.Potion?.Key
            });
        }
        return state;
    }

    internal static void Restore(SavedQueue state, int sales)
    {
        Reset();
        int count = CustomerRequests.Regular.Length;
        // Old checkpoints only recorded totals. They cannot identify past returns.
        if (state == null || state.nextId < 1 || state.visits == null)
        {
            orderIndex = Mathf.Max(0, sales) % count;
            next = Mathf.Max(1, sales + 1);
            return;
        }
        next = state.nextId;
        fairGifted = state.fairGifted;
        fairTalk = state.fairTalk;
        orderIndex = Mathf.Max(0, state.cursor) % count;
        foreach (int i in state.deferredOrders ?? Array.Empty<int>())
            if (i >= 0 && i < count && !deferred.Contains(i)) deferred.Add(i);

        foreach (var item in state.visits)
        {
            if (item == null || item.id <= 0 || (!item.greenhouse && (item.request < 0 || item.request >= count))) continue;
            var v = new Visit
            {
                Id = item.id, Portrait = Mathf.Clamp(item.portrait, 0, 2), BaselinePayment = Mathf.Max(1, item.quote),
                Request = item.greenhouse ? CustomerRequests.GreenhouseOrder : CustomerRequests.Regular[item.request],
                GreenhouseOrder = item.greenhouse, OpeningCustomer = item.opening, WasServed = item.served,
                Talk = item.talk, Gifted = item.gifted, Payment = item.paid, ReturnAfter = item.returnAt, Unexpected = item.unexpected, Reviewed = item.reviewed,
                Outcome = item.rating, State = item.resolution, Effect = item.effect,
                Side = item.hasSide ? item.side : null
            };
            v.Dialogue.Add(v.Request.Problem);
            if (v.WasServed)
            {
                foreach (var batch in AlchemySession.Discoveries)
                    if (batch.Key == item.recipe) { v.Potion = batch; v.Side ??= batch.Side; v.Deliveries.Add(batch); break; }
                DescribeIncident(v);
                if (v.ReturnLines == null) v.ReturnAfter = int.MaxValue;
                if (v.ReturnLines != null && (v.Reviewed || item.id == state.current && state.returning))
                    foreach (var line in v.ReturnLines) v.Dialogue.Add(line.Text);
            }
            history.Add(v);
            if (item.id == state.current) Active = v;
            if (item.id == state.waiting) waitingDuringCommission = v;
        }
        IsReturning = state.returning && Active?.ReturnLines != null;
        waitingVisitWasReturning = state.waitingReturn && waitingDuringCommission?.ReturnLines != null;
        // Payment is committed before the customer animation. Never charge or reward again on resume.
        if (state.fairDeparture)
        {
            // Fair visits aren't serialized. Preserve the usual gap even on a mid-farewell save.
            waitingDuringCommission = Active;
            waitingVisitWasReturning = IsReturning;
            Active = null;
            IsReturning = false;
            MarketingSession.NextCustomer();
            return;
        }
        if (Active == null || !Active.WasServed || (IsReturning && CanServe)) return;
        Next();
    }
}
