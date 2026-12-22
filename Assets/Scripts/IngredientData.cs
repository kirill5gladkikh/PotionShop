using System;
using UnityEngine;

public enum IngredientKind { Berry, Root, Mushroom, Flower, Herb }
public enum IngredientRarity { Common, Unusual, Rare }
public enum AlchemyEffect
{
    Healing, Energy, Sleep, Strength, WeightLoss, WeightGain, Appetite, Calmness,
    Confidence, Invisibility, Glowing, PlantGrowth, HairGrowth, VoiceChanging,
    Speed, Laughter, Love, AnimalAttraction, PigeonSpeech, Nightmare, Honesty,
    ExcessiveConfidence, Hiccups, Wisdom, Useless
}

[CreateAssetMenu(menuName = "Potion Shop/Ingredient")]
public sealed class IngredientData : ScriptableObject
{
    [Serializable]
    public struct Property
    {
        public AlchemyEffect effect;
        [Min(1)] public int strength;
    }

    public string id;
    public string englishName, russianName;
    [TextArea] public string englishDescription, russianDescription;
    public IngredientKind category;
    public IngredientRarity rarity;
    public Sprite icon, whole, residue;
    public Sprite[] processed = Array.Empty<Sprite>();
    public Vector2[] controlPoints = Array.Empty<Vector2>();
    public Property[] properties = Array.Empty<Property>();
    public Color pigment = Color.white;
    [Min(1)] public int actions = 5;
    [Min(.01f)] public float animationSeconds = .08f;
    public AudioClip processingSound;
    [Range(0f, 1f)] public float soundVolume = .36f;
    [Range(.75f, 1.25f)] public float soundPitch = 1;
    [Min(0)] public int price, salesRequired, discoveriesRequired, upgradeRequired;
    public bool needsChapterOne;

    public string DisplayName => GameLanguage.IsRussian ? russianName : englishName;
    public string Description => GameLanguage.IsRussian ? russianDescription : englishDescription;
    public Sprite Icon => icon ? icon : whole;
}
