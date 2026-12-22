using System;
using System.Collections.Generic;
using UnityEngine;

public enum AlchemyTell { Sparks, Steam, Frost, Glow, Leaves, Bubbles, Emotion }

[CreateAssetMenu(menuName = "Potion Shop/Alchemy Catalog")]
public sealed class AlchemyCatalog : ScriptableObject
{
    [Serializable]
    public struct EffectDetails
    {
        public AlchemyEffect effect;
        public string englishName, russianName, englishEffect, russianEffect;
        [TextArea] public string englishReaction, russianReaction;
        public AlchemyTell tell;
        public Color accent;
        public string PotionName => GameLanguage.IsRussian ? russianName : englishName;
        public string EffectName => GameLanguage.IsRussian ? russianEffect : englishEffect;
    }

    [Serializable]
    public struct Recipe
    {
        public IngredientData first, second;
        public AlchemyEffect main;
        public bool hasSide;
        public AlchemyEffect side;

        public bool Matches(IngredientData a, IngredientData b) =>
            (first == a && second == b) || (first == b && second == a);
    }

    [Serializable]
    public struct SaleTerms
    {
        [Range(0, 2)] public float pay;
        public int reputation;
        public SaleTerms(float pay, int reputation) { this.pay = pay; this.reputation = reputation; }
    }

    public IngredientData[] ingredients = Array.Empty<IngredientData>();
    public EffectDetails[] effects = Array.Empty<EffectDetails>();
    public Recipe[] recipes = Array.Empty<Recipe>();
    public SaleTerms correct = new(1, 5), partial = new(.7f, 1), incorrect = new(.4f, -2), opposite = new(.4f, -4);
    [Min(1)] public int basePayment = 20;
    [Min(0)] public int minimumPayment = 1;
    public int sideEffectReputation = -1, repairReputation = 3;
    [Min(1)] public int salesBeforeReturn = 1;
    public Sprite bookCover, bottle, pigeon;
    public GameObject shopBottle;

    private static AlchemyCatalog loaded;
    public static AlchemyCatalog Data => loaded ? loaded : loaded = Resources.Load<AlchemyCatalog>("Alchemy/AlchemyCatalog");

    public static IngredientData Find(string instanceName)
    {
        if (string.IsNullOrEmpty(instanceName) || !Data) return null;
        int suffix = instanceName.IndexOf('#');
        string id = suffix >= 0 ? instanceName.Substring(0, suffix) : instanceName;
        foreach (IngredientData entry in Data.ingredients)
            if (entry && entry.id == id) return entry;
        return null;
    }

    public static EffectDetails Describe(AlchemyEffect effect)
    {
        foreach (EffectDetails entry in Data.effects)
            if (entry.effect == effect) return entry;
        return default;
    }

    public static AlchemyBatch Mix(IngredientData a, IngredientData b)
    {
        if (string.CompareOrdinal(a.id, b.id) > 0) (a, b) = (b, a);
        var scores = new Dictionary<AlchemyEffect, int>();
        Score(a, scores);
        Score(b, scores);
        var ranked = new List<AlchemyEffect>(scores.Keys);
        ranked.Sort((x, y) =>
        {
            int strength = scores[y].CompareTo(scores[x]);
            return strength != 0 ? strength : x.CompareTo(y);
        });

        AlchemyEffect main = ranked.Count == 0 ? AlchemyEffect.Useless : ranked[0];
        bool conflicting = ranked.Count > 1 && CustomerRequests.Opposed(main, ranked[1]);
        int top = ranked.Count == 0 ? 0 : scores[main];
        AlchemyEffect? side = ranked.Count > 1 && (conflicting || scores[ranked[1]] >= 5)
            ? ranked[1] : null;
        int quality = Mathf.Clamp(46 + top * 5 + (a.category != b.category ? 9 : 0) - (conflicting ? 18 : 0), 25, 100);
        foreach (Recipe recipe in Data.recipes)
        {
            if (!recipe.Matches(a, b)) continue;
            main = recipe.main;
            side = recipe.hasSide ? recipe.side : null;
            quality = Mathf.Max(quality, 76);
            break;
        }
        Color color = IngredientPigment.Blend(a.pigment, b.pigment, .5f);
        color = Color.Lerp(color, Describe(main).accent, .24f);
        return new AlchemyBatch(a, b, main, side, quality, color);
    }

    private static void Score(IngredientData ingredient, Dictionary<AlchemyEffect, int> scores)
    {
        foreach (var property in ingredient.properties)
        {
            scores.TryGetValue(property.effect, out int score);
            scores[property.effect] = score + property.strength;
        }
    }
}

public sealed class AlchemyBatch
{
    public readonly IngredientData First, Second;
    public readonly AlchemyEffect Main;
    public readonly AlchemyEffect? Side;
    public readonly int Quality;
    public readonly Color Color;
    internal static string RecipeKey(string a, string b) => string.CompareOrdinal(a, b) <= 0 ? a + "|" + b : b + "|" + a;
    public string Key => RecipeKey(First.id, Second.id);
    public bool Known => AlchemySession.Knows(Key);
    internal bool NamedByGuide => Main == AlchemyEffect.Sleep && CustomerRequests.StarterRecipe.Matches(First, Second);
    // Discovery affects the journal. A finished bottle always has the effect it was brewed with.
    public string DisplayName => AlchemyCatalog.Describe(Main).PotionName;

    public AlchemyBatch(IngredientData first, IngredientData second, AlchemyEffect main,
        AlchemyEffect? side, int quality, Color color)
    {
        First = first;
        Second = second;
        Main = main;
        Side = side;
        Quality = quality;
        Color = color;
    }
}
