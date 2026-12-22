using System;
using TMPro;
using UnityEngine;

[CreateAssetMenu(menuName = "Potion Shop/Greenhouse Settings")]
public sealed class GreenhouseSettings : ScriptableObject
{
    [Serializable]
    public sealed class Crop
    {
        public IngredientData ingredient;
        [Min(1)] public int price = 4, supplyPrice = 3;
        [Min(1)] public float seconds = 8;
        [Min(1)] public int yieldCount = 2;
        [Min(0)] public int startingSeeds = 1, startingStock = 2;
        [Min(1)] public int harvests = 1;
        [Min(1)] public float regrowthSeconds = 6;
        public Sprite packet, sprout, bud, ripe, item;
        public string Id => ingredient.id;
    }

    [Serializable]
    public struct PotUpgrade
    {
        [Min(0)] public int price;
        [Min(1)] public int extraYield;
        public PotUpgrade(int price, int extraYield)
        {
            this.price = price;
            this.extraYield = extraYield;
        }
    }

    [Serializable]
    public struct HeatingUpgrade
    {
        [Min(0)] public int price;
        [Range(.1f, 1f)] public float timeFactor;
        public HeatingUpgrade(int price, float timeFactor)
        {
            this.price = price;
            this.timeFactor = timeFactor;
        }
    }

    [Header("Location and tools")]
    public TMP_FontAsset font;
    public Sprite[] rooms, pots;
    public Sprite wood, paper, seeds, wateringCan, droplets, lantern, watch, star, garland;
    [Header("Seeds and harvests")]
    public Crop[] crops;
    [Header("Additional pots and room renovations")]
    [Min(0)] public int fourthPotPrice = 18, fifthPotPrice = 24, sixthPotPrice = 30;
    [Min(0)] public int repairPrice = 42, festivalPrice = 68;
    [Header("Glazed and royal pots")]
    public PotUpgrade glazed = new(32, 1);
    public PotUpgrade royal = new(60, 2);
    [Header("Heating")]
    public HeatingUpgrade heating = new(28, .8f);
    public HeatingUpgrade insulation = new(55, .6f);
    [Range(.1f, 1f)] public float lampTimeFactor = .75f;

    public Crop Find(string id)
    {
        foreach (var crop in crops)
            if (crop.ingredient && crop.Id == id) return crop;
        return null;
    }
}
