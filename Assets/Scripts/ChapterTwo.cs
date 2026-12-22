using System;
using System.Collections.Generic;
using UnityEngine;
using Crop = GreenhouseSettings.Crop;

internal static class ChapterTwo
{
    internal enum Step { Inactive, Renovate, Harvest, Commission, Complete }
    internal enum Upgrade { ExtraPot, Expansion, PotQuality, Warmth }
    internal enum Stage { Empty, Dry, Sprout, Bud, Ripe }
    internal const int MaxPots = 6;

    [Serializable]
    internal sealed class Pot
    {
        public int crop; // Numeric crop id in three-pot saves.
        public string plantId;
        public int cuts;
        public float remaining, duration;
        public bool watered;
        public Stage Phase
        {
            get
            {
                if (string.IsNullOrEmpty(plantId)) return Stage.Empty;
                if (!watered) return Stage.Dry;
                if (remaining <= 0) return Stage.Ripe;
                return remaining > duration * .5f ? Stage.Sprout : Stage.Bud;
            }
        }
    }

    [Serializable]
    internal sealed class Supply
    {
        public string id;
        public int seeds, fresh, pantry;
        public int Total => fresh + pantry;
    }

    [Serializable]
    internal sealed class State
    {
        public Step step;
        public Pot[] pots;
        public int unlocked, warmPot, expansion, potLevel, speedLevel;
        public int firstPortrait;
        public List<Supply> supplies;

        // Retain the fields written by the original ChapterTwo.v1 checkpoint.
        public int herbSeeds, berrySeeds, herbs, berries, pantryHerbs, pantryBerries;
    }

    private static State garden;
    private static GreenhouseSettings settings;
    internal static GreenhouseSettings Settings => settings ? settings :
        settings = Resources.Load<GreenhouseSettings>("WinterGarden/Balance");
    internal static State Garden
    {
        get
        {
            if (garden == null) Restore(new State { unlocked = 3 });
            return garden;
        }
    }

    internal static Step Progress => Garden.step;
    internal static bool CommissionWaiting => Progress == Step.Commission;
    internal static bool PanelOpen { get; set; }
    internal static int Capacity => 4 + Garden.expansion;

    internal static void Reset()
    {
        garden = null;
        settings = null;
        PanelOpen = false;
    }

    internal static bool ValidSave(State saved, bool opening = false)
    {
        if (saved == null || saved.step < (opening ? Step.Inactive : Step.Renovate) || saved.step > Step.Complete ||
            saved.pots == null || saved.unlocked < 1 || saved.unlocked > saved.pots.Length ||
            saved.warmPot < 0 || saved.warmPot >= saved.unlocked || Array.Exists(saved.pots, p => p == null))
            return false;
        if (saved.pots.Length == 3) return Array.TrueForAll(saved.pots, p => p.crop >= 0 && p.crop <= 2);
        return saved.pots.Length == MaxPots && saved.supplies != null && saved.unlocked >= 3 &&
            saved.expansion >= 0 && saved.expansion <= 2 && saved.unlocked <= 4 + saved.expansion &&
            saved.potLevel >= 0 && saved.potLevel <= 2 && saved.speedLevel >= 0 && saved.speedLevel <= 2 &&
            saved.supplies.TrueForAll(s => s != null && s.seeds >= 0 && s.fresh >= 0 && s.pantry >= 0) &&
            Array.TrueForAll(saved.pots, p => string.IsNullOrEmpty(p.plantId) || Settings.Find(p.plantId) != null);
    }

    internal static void Restore(State saved)
    {
        bool legacy = saved.pots?.Length == 3;
        garden = saved;
        Array.Resize(ref garden.pots, MaxPots);
        garden.supplies ??= new List<Supply>();
        foreach (Crop crop in Settings.crops)
        {
            if (Stock(crop.Id) != null) continue;
            var supply = new Supply { id = crop.Id, seeds = crop.startingSeeds, pantry = crop.startingStock };
            if (legacy && saved.step >= Step.Harvest)
            {
                if (crop.Id == "Herb")
                    (supply.seeds, supply.fresh, supply.pantry) = (saved.herbSeeds, saved.herbs, saved.pantryHerbs);
                if (crop.Id == "RedBerry")
                    (supply.seeds, supply.fresh, supply.pantry) = (saved.berrySeeds, saved.berries, saved.pantryBerries);
            }
            garden.supplies.Add(supply);
        }
        // Each previously purchased pot still grants a slot above the new starting three.
        if (legacy)
        {
            garden.unlocked += 2;
            garden.expansion = Mathf.Max(0, garden.unlocked - 4);
        }
        for (int i = 0; i < MaxPots; i++)
        {
            var pot = garden.pots[i] ??= new Pot();
            if (!legacy || pot.crop == 0) continue;
            pot.plantId = pot.crop == 1 ? "Herb" : "RedBerry";
            pot.crop = 0;
            pot.watered = true;
            float fraction = Mathf.Clamp01(pot.remaining / Mathf.Max(1f, pot.duration));
            SetTimer(i);
            pot.remaining *= fraction;
        }
    }

    internal static void Begin(int portrait, bool firstUpgradeBought)
    {
        Garden.firstPortrait = portrait;
        Garden.step = Step.Renovate;
        if (firstUpgradeBought) Renovate();
    }

    internal static void Renovate()
    {
        if (Progress != Step.Renovate) return;
        Garden.step = Step.Harvest;
        var berries = Stock("RedBerry");
        berries.seeds = Mathf.Max(1, berries.seeds);
    }

    internal static void Complete() => Garden.step = Step.Complete;

    internal static void Tick(float seconds)
    {
        if (garden == null || seconds <= 0f) return;
        foreach (Pot pot in garden.pots)
            if (pot.watered && pot.remaining > 0f)
                pot.remaining = Mathf.Max(0f, pot.remaining - seconds);
    }

    internal static Supply Stock(string id)
    {
        foreach (var supply in Garden.supplies)
            if (supply.id == id) return supply;
        return null;
    }

    internal static bool CanUse(string id, int amount)
    {
        var supply = Stock(id);
        return supply == null || supply.Total >= amount;
    }

    // The two reservations are committed together, only when a bottle can reach the shelf.
    internal static bool TryConsume(AlchemyBatch batch, out bool freshBerry)
    {
        freshBerry = false;
        string a = batch.First.id, b = batch.Second.id;
        if (!CanUse(a, a == b ? 2 : 1) || !CanUse(b, 1)) return false;
        bool healing = batch.Main == AlchemyEffect.Healing;
        bool firstBerry = Consume(a, healing);
        bool secondBerry = Consume(b, healing);
        freshBerry = firstBerry || secondBerry;
        return true;
    }

    private static bool Consume(string id, bool healing)
    {
        var supply = Stock(id);
        if (supply == null) return false;
        bool berry = id == "RedBerry";
        if (supply.pantry > 0 && (supply.fresh == 0 || (berry && CommissionWaiting && !healing)))
        {
            supply.pantry--;
            return false;
        }
        supply.fresh--;
        return berry;
    }

    internal static int SeedPrice(Crop crop)
    {
        var supply = Stock(crop.Id);
        bool needsBerries = crop.Id == "RedBerry" && (Progress == Step.Harvest || CommissionWaiting);
        if (SceneNavigation.Coins >= crop.price || supply.seeds > 0 || (!needsBerries && supply.Total >= 2))
            return crop.price;
        foreach (var pot in Garden.pots)
            if (pot.plantId == crop.Id) return crop.price;
        return 0;
    }

    internal static bool Buy(Crop crop, bool seeds)
    {
        var supply = Stock(crop.Id);
        if (supply == null || !SceneNavigation.BuyGardenSupply(seeds ? SeedPrice(crop) : crop.supplyPrice))
            return false;
        if (seeds) supply.seeds++;
        else supply.pantry++;
        ChapterSave.Write();
        return true;
    }

    internal static int Price(Upgrade kind)
    {
        var state = Garden;
        var rules = Settings;
        return kind switch
        {
            Upgrade.ExtraPot when state.unlocked < Capacity => state.unlocked switch
            {
                3 => rules.fourthPotPrice,
                4 => rules.fifthPotPrice,
                _ => rules.sixthPotPrice
            },
            Upgrade.Expansion when state.expansion < 2 =>
                state.expansion == 0 ? rules.repairPrice : rules.festivalPrice,
            Upgrade.PotQuality when state.potLevel < 2 =>
                state.potLevel == 0 ? rules.glazed.price : rules.royal.price,
            Upgrade.Warmth when state.speedLevel < 2 =>
                state.speedLevel == 0 ? rules.heating.price : rules.insulation.price,
            _ => -1
        };
    }

    internal static bool UpgradeGarden(Upgrade kind)
    {
        int price = Price(kind);
        if (price < 0 || !SceneNavigation.BuyShopUpgrade(price)) return false;
        switch (kind)
        {
            case Upgrade.ExtraPot: Garden.unlocked++; break;
            case Upgrade.Expansion: Garden.expansion++; break;
            case Upgrade.PotQuality: Garden.potLevel++; break;
            case Upgrade.Warmth:
                float previous = TimeFactor;
                Garden.speedLevel++;
                foreach (Pot pot in Garden.pots) ScaleTimer(pot, TimeFactor / previous);
                break;
        }
        ChapterSave.Write();
        return true;
    }

    private static float TimeFactor => Garden.speedLevel switch
    {
        1 => Settings.heating.timeFactor,
        2 => Settings.insulation.timeFactor,
        _ => 1f
    };

    internal static float GrowthSeconds(Crop crop) => crop.seconds * TimeFactor;
    internal static int Yield(Crop crop) => crop.yieldCount + (Garden.potLevel switch
    {
        1 => Settings.glazed.extraYield,
        2 => Settings.royal.extraYield,
        _ => 0
    });

    private static bool Valid(int slot) => slot >= 0 && slot < Garden.unlocked;

    internal static bool Plant(int slot, Crop crop)
    {
        if (!Valid(slot) || crop == null || Garden.pots[slot].Phase != Stage.Empty) return false;
        var supply = Stock(crop.Id);
        if (supply == null || supply.seeds <= 0) return false;
        supply.seeds--;
        Garden.pots[slot].plantId = crop.Id;
        ChapterSave.Write();
        return true;
    }

    internal static bool Water(int slot)
    {
        if (!Valid(slot) || Garden.pots[slot].Phase != Stage.Dry) return false;
        Garden.pots[slot].watered = true;
        SetTimer(slot);
        ChapterSave.Write();
        return true;
    }

    internal static bool SetWarmPot(int slot)
    {
        if (!Valid(slot) || slot == Garden.warmPot) return false;
        ScaleTimer(Garden.pots[Garden.warmPot], 1f / Settings.lampTimeFactor);
        Garden.warmPot = slot;
        ScaleTimer(Garden.pots[slot], Settings.lampTimeFactor);
        ChapterSave.Write();
        return true;
    }

    private static void ScaleTimer(Pot pot, float factor)
    {
        if (pot.remaining <= 0) return;
        pot.remaining *= factor;
        pot.duration *= factor;
    }

    private static void SetTimer(int slot)
    {
        var pot = Garden.pots[slot];
        var crop = Settings.Find(pot.plantId);
        float seconds = pot.cuts > 0 ? crop.regrowthSeconds : crop.seconds;
        float factor = slot == Garden.warmPot ? Settings.lampTimeFactor : 1f;
        pot.duration = pot.remaining = seconds * TimeFactor * factor;
    }

    internal static bool Harvest(int slot)
    {
        if (!Valid(slot) || Garden.pots[slot].Phase != Stage.Ripe) return false;
        var pot = Garden.pots[slot];
        var crop = Settings.Find(pot.plantId);
        Stock(crop.Id).fresh += Yield(crop);
        if (crop.Id == "RedBerry" && Progress == Step.Harvest) Garden.step = Step.Commission;
        if (++pot.cuts < crop.harvests) SetTimer(slot);
        else Garden.pots[slot] = new Pot();
        ChapterSave.Write();
        return true;
    }

    internal static bool ClearRegrowth(int slot)
    {
        if (!Valid(slot) || Garden.pots[slot].cuts == 0) return false;
        Garden.pots[slot] = new Pot();
        ChapterSave.Write();
        return true;
    }

    internal static string Objective => Progress switch
    {
        Step.Renovate => new StoryText("Buy your first shop improvement.", "Купите первое улучшение лавки.").Value,
        Step.Harvest => new StoryText("Grow and harvest red berries.", "Вырастите и соберите красные ягоды.").Value,
        Step.Commission => new StoryText("Sell the healing potion made with your berries.", "Продайте лечебное зелье из своего урожая.").Value,
        _ => ""
    };

    private static string HarvestHint()
    {
        Stage stage = Stage.Empty;
        foreach (var pot in Garden.pots)
            if (pot.plantId == "RedBerry" && pot.Phase > stage) stage = pot.Phase;
        return stage switch
        {
            Stage.Ripe => GardenUI.L("Open the Greenhouse and pick the ripe berries.",
                "Откройте оранжерею и соберите спелые ягоды."),
            Stage.Sprout or Stage.Bud => GardenUI.L("Your berries are growing in the Greenhouse.",
                "Ягоды растут в оранжерее. Дождитесь созревания."),
            Stage.Dry => GardenUI.L("Open the Greenhouse and click the pot to water it.",
                "Откройте оранжерею и нажмите на горшок, чтобы полить ягоду."),
            _ => GardenUI.L("Open the Greenhouse. Plant crimson berries and water the pot.",
                "Откройте оранжерею. Посадите багровую ягоду и полейте её.")
        };
    }

    internal static string Hint => Progress switch
    {
        Step.Renovate => new StoryText("Make another sale if you need coins. Then visit Upgrades.",
            "Если не хватает монет, обслужите ещё одного покупателя. Затем откройте «Улучшения».").Value,
        Step.Harvest => HarvestHint(),
        Step.Commission => new StoryText("Brew Crimson Berry + Swiftleaf and store the bottle.",
            "Сварите багровую ягоду со скоролистом и уберите флакон на полку.").Value,
        _ => ""
    };
}
