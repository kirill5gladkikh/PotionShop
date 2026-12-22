using System.Collections.Generic;
using UnityEngine;

internal static class AlchemySession
{
    private static readonly Dictionary<string, AlchemyBatch> discoveries = new();
    private static readonly Dictionary<string, HashSet<AlchemyEffect>> studied = new();
    private static readonly HashSet<string> brewed = new();
    internal static bool HasBrewed(string key) => brewed.Contains(key);

    internal static void MarkBrewed(AlchemyBatch batch)
    {
        if (batch != null && brewed.Add(batch.Key)) ChapterSave.Write();
    }

    private static readonly HashSet<string> bought = new();
    private static int upgradeCount;
    public static int Sales { get; private set; }
    internal static string LatestDiscovery { get; private set; }
    internal static int DiscoveryCount => discoveries.Count;
    internal static int UpgradeCount => upgradeCount;
    public static IEnumerable<AlchemyBatch> Discoveries => discoveries.Values;
    public static bool Knows(string key) => discoveries.ContainsKey(key);
    public static bool Knows(string id, AlchemyEffect effect) =>
        studied.TryGetValue(id, out var properties) && properties.Contains(effect);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    internal static void Reset()
    {
        discoveries.Clear();
        brewed.Clear();
        LatestDiscovery = null;
        studied.Clear();
        bought.Clear();
        Sales = upgradeCount = 0;
        CustomerHistory.Reset();
    }

    internal static void RecordSale() => Sales++;

    internal static void UpgradeBought() => upgradeCount++;
    internal static bool Offered(IngredientData item) => Sales >= item.salesRequired &&
        discoveries.Count >= item.discoveriesRequired && upgradeCount >= item.upgradeRequired &&
        (!item.needsChapterOne || NarrativeManager.ChapterCompleted);
    internal static bool Available(IngredientData item) => bought.Contains(item.id) || (item.price == 0 && Offered(item));
    internal static bool Buy(IngredientData item)
    {
        if (Available(item)) return true;
        if (!Offered(item) || !SceneNavigation.SpendCoins(item.price, false)) return false;
        bought.Add(item.id);
        ChapterSave.Write();
        return true;
    }

    internal static void SaveTo(ChapterSave.Checkpoint saved)
    {
        saved.sales = Sales;
        saved.upgrades = upgradeCount;
        saved.brewedRecipes = new List<string>(brewed).ToArray();
        saved.knownRecipes = new List<string>(discoveries.Keys).ToArray();
        saved.purchasedIngredients = new List<string>(bought).ToArray();
    }

    internal static void Restore(ChapterSave.Checkpoint saved)
    {
        Sales = saved.sales;
        // Sold and shelved batches also prove a successful brew in older checkpoints.
        brewed.UnionWith(saved.brewedRecipes ?? System.Array.Empty<string>());
        brewed.UnionWith(saved.knownRecipes ?? System.Array.Empty<string>());
        foreach (var entry in saved.potions ?? System.Array.Empty<PotionInventory.SavedPotion>())
            if (!string.IsNullOrEmpty(entry?.first) && !string.IsNullOrEmpty(entry.second))
                brewed.Add(AlchemyBatch.RecipeKey(entry.first, entry.second));
        upgradeCount = saved.upgrades;
        foreach (string id in saved.purchasedIngredients ?? System.Array.Empty<string>())
            bought.Add(id);
        foreach (string key in saved.knownRecipes ?? System.Array.Empty<string>())
        {
            var parts = key.Split('|');
            if (parts.Length != 2) continue;
            var first = AlchemyCatalog.Find(parts[0]);
            var second = AlchemyCatalog.Find(parts[1]);
            if (!first || !second) continue;
            var batch = AlchemyCatalog.Mix(first, second);
            if (!discoveries.TryAdd(batch.Key, batch)) continue;
            Study(batch.First, batch.Main, batch.Side);
            if (batch.Second != batch.First) Study(batch.Second, batch.Main, batch.Side);
        }
    }

    internal static bool Discover(AlchemyBatch batch)
    {
        if (batch == null || !discoveries.TryAdd(batch.Key, batch)) return false;
        LatestDiscovery = batch.Key;
        Study(batch.First, batch.Main, batch.Side);
        if (batch.Second != batch.First) Study(batch.Second, batch.Main, batch.Side);
        ShopActionAudio.Play(ShopActionAudio.Cue.AlchemyDiscovery);
        return true;
    }

    private static void Study(IngredientData ingredient, AlchemyEffect main, AlchemyEffect? side)
    {
        if (!studied.TryGetValue(ingredient.id, out var properties))
            studied.Add(ingredient.id, properties = new HashSet<AlchemyEffect>());
        foreach (var property in ingredient.properties)
        {
            if ((property.effect == main || property.effect == side) && properties.Add(property.effect)) return;
        }
        foreach (var property in ingredient.properties)
            if (properties.Add(property.effect)) return;
    }
}
