using System;
using UnityEngine;

internal static class ChapterSave
{
    private static string Key =>
#if UNITY_EDITOR
        UnityEditor.SessionState.GetBool("Potion.Story16.Active", false) ? "PotionShop.CampaignTest.16.u4" :
#endif
        "PotionShop.ChapterTwo.v1";

    [Serializable]
    internal sealed class Checkpoint
    {
        public ChapterTwo.State garden;
        public WinterFairStory.Step fair;
        public int coins, reputation, customer, sales, upgrades;
        public string[] knownRecipes, brewedRecipes, purchasedIngredients;
        public int openingStep;
        public int[] wallpapers;
        public int equippedWallpaper;
        public bool restored, restoredEquipped, plastic, plasticEquipped;
        public long furnishings, equippedFurnishings;
        public PotionInventory.SavedPotion[] potions;
        public CustomerHistory.SavedQueue orders;
        public MarketingSession.SavedStreet street;
    }

    internal static Checkpoint Read()
    {
        if (!PlayerPrefs.HasKey(Key)) return null;
        try
        {
            var saved = JsonUtility.FromJson<Checkpoint>(PlayerPrefs.GetString(Key));
            if (saved?.garden == null) return null;
            bool opening = saved.garden.step == ChapterTwo.Step.Inactive && NarrativeManager.CanResumeOpening(saved.openingStep);
            return ChapterTwo.ValidSave(saved.garden, opening) ? saved : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    internal static void LeaveShop()
    {
        if (SceneNavigation.UpgradeTestMode) return;
        if (ChapterTwo.Progress != ChapterTwo.Step.Inactive) { Write(); return; }
        // Only a real campaign has an opening objective. Direct scene play must not overwrite a save.
        int step = NarrativeManager.OpeningStep;
        if (!NarrativeManager.CanResumeOpening(step)) return;
        var saved = Capture();
        saved.openingStep = step;
        Store(saved);
    }

    internal static void Write()
    {
        if (ChapterTwo.Progress == ChapterTwo.Step.Inactive || SceneNavigation.UpgradeTestMode) return;

        Store(Capture());
    }

    private static void Store(Checkpoint saved)
    {
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(saved));
        PlayerPrefs.Save();
    }

    internal static Checkpoint Capture()
    {
        var saved = new Checkpoint
        {
            garden = ChapterTwo.Garden,
            fair = WinterFairStory.Progress,
            orders = CustomerHistory.Capture(),
            street = MarketingSession.Capture(),
            coins = SceneNavigation.Coins,
            reputation = SceneNavigation.Reputation,
            customer = SceneNavigation.CurrentCustomer,
            potions = PotionInventory.Instance ? PotionInventory.Instance.SavePotions() : Array.Empty<PotionInventory.SavedPotion>()
        };
        AlchemySession.SaveTo(saved);
        WallpaperShop.SaveTo(saved);
        DisplayCounter.SaveTo(saved);
        WindowFrameUpgrade.SaveTo(saved);
        WinterFurnishings.SaveTo(saved);
        return saved;
    }
}
