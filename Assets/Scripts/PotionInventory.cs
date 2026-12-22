
using System;
using System.Collections.Generic;
using UnityEngine;

public class PotionInventory : MonoBehaviour
{
    public static PotionInventory Instance { get; private set; }

    [Header("Testing")]
    public bool testMode = true;

    [Header("Infusion Times")]
    public float healingTime = 3f;
    public float energyTime = 4f;
    public float sleepTime = 5f;

    [Header("Storage")]
    [Min(1)]
    public int cabinetCapacity = 3;

    [Serializable]
    public class StoredPotion
    {
        public int id;
        public string potionName;
        public int slotIndex;
        public double finishTime;
        public float infusionDuration;
        public bool isInfusing;
        public Color liquidColor;
        public bool hasLiquidColor;
        public bool hasHomegrownBerry;
        [NonSerialized] public AlchemyBatch Batch;
        public string DisplayName => Batch?.DisplayName ?? GameLanguage.Text(potionName);
        [NonSerialized] internal bool readySoundPlayed;
        [NonSerialized] internal bool readyGlintPlayed;
    }

    public List<StoredPotion> potions =
        new List<StoredPotion>();

    private int nextId = 1;
    private static SavedPotion[] pendingPotions;

    [Serializable]
    internal sealed class SavedPotion
    {
        public string name, first, second;
        public int slot;
        public float remaining, duration;
        public bool hasLiquidColor, hasHomegrownBerry;
        public Color color;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ClearPending() => pendingPotions = null;

    internal static void LoadOnEntry(SavedPotion[] saved)
    {
        pendingPotions = saved;
        if (Instance) Instance.ApplyPending();
    }

    internal SavedPotion[] SavePotions()
    {
        return potions.ConvertAll(potion => new SavedPotion
        {
            name = potion.potionName, first = potion.Batch?.First.id, second = potion.Batch?.Second.id,
            slot = potion.slotIndex, remaining = (float)GetRemainingTime(potion), duration = potion.infusionDuration,
            color = potion.liquidColor, hasLiquidColor = potion.hasLiquidColor, hasHomegrownBerry = potion.hasHomegrownBerry
        }).ToArray();
    }

    private void ApplyPending()
    {
        if (pendingPotions == null) return;
        ResetSession();
        foreach (var saved in pendingPotions)
        {
            if (saved == null || saved.slot < 0 || saved.slot >= cabinetCapacity ||
                potions.Exists(potion => potion.slotIndex == saved.slot)) continue;
            var first = AlchemyCatalog.Find(saved.first);
            var second = AlchemyCatalog.Find(saved.second);
            potions.Add(new StoredPotion
            {
                id = nextId++, potionName = saved.name, slotIndex = saved.slot, infusionDuration = saved.duration,
                finishTime = GetCurrentTime() + saved.remaining, isInfusing = true,
                liquidColor = saved.color, hasLiquidColor = saved.hasLiquidColor,
                hasHomegrownBerry = saved.hasHomegrownBerry, readySoundPlayed = saved.remaining <= 0f,
                Batch = first && second ? AlchemyCatalog.Mix(first, second) : null
            });
        }
        pendingPotions = null;
    }

    public int TotalCapacity => cabinetCapacity;

    public bool HasFreeSpace =>
        potions.Count < cabinetCapacity;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        foreach (StoredPotion potion in potions)
        {
            nextId = Mathf.Max(nextId, potion.id + 1);
        }
        ApplyPending();
    }

    private void Update()
    {
        // This inventory persists across the shop, street and workbench, including direct Play.
        ChapterTwo.Tick(Time.deltaTime);
        foreach (StoredPotion potion in potions)
        {
            if (potion == null || potion.readySoundPlayed || !IsReady(potion))
                continue;

            potion.readySoundPlayed = true;
            ShopActionAudio.Play(ShopActionAudio.Cue.Infused);
            NarrativeManager.PotionReady();
        }
    }

    internal void ResetSession()
    {
        potions.Clear();
        nextId = 1;
    }

    // =====================================
    // ADD POTION
    // =====================================

    public bool AddPotion(string potionName, Color? liquidColor = null)
        => Store(potionName, liquidColor, null);

    public bool AddPotion(AlchemyBatch batch)
        => batch != null && Store(batch.DisplayName, batch.Color, batch);

    private bool Store(string potionName, Color? liquidColor, AlchemyBatch batch)
    {
        if (!HasFreeSpace)
        {
            Debug.LogWarning(
                "Cabinet is full! Sell or discard a potion."
            );
            return false;
        }

        int freeSlot = FindFreeCabinetSlot();

        if (freeSlot < 0)
        {
            Debug.LogWarning(
                "No free cabinet slot!"
            );
            return false;
        }

        bool freshBerry = false;
        if (batch != null && !ChapterTwo.TryConsume(batch, out freshBerry)) return false;

        float duration = GetInfusionDuration(batch == null ? potionName : batch.Main switch
        {
            AlchemyEffect.Healing => PotionRecipes.Healing,
            AlchemyEffect.Energy => PotionRecipes.Energy,
            AlchemyEffect.Sleep => PotionRecipes.Sleep,
            _ => ""
        });
        StoredPotion potion = new StoredPotion
        {
            id = nextId++,
            potionName = potionName,
            slotIndex = freeSlot,
            finishTime = GetCurrentTime() + duration,
            infusionDuration = duration,
            isInfusing = true,
            liquidColor = liquidColor.GetValueOrDefault(),
            hasLiquidColor = liquidColor.HasValue,
            Batch = batch,
            hasHomegrownBerry = freshBerry
        };

        potions.Add(potion);
        ChapterSave.Write();

        Debug.Log(
            potionName +
            " stored in slot " +
            freeSlot
        );

        return true;
    }

    // =====================================
    // INFUSION
    // =====================================

    public float GetInfusionDuration(string potionName)
    {
        float duration = 3f;

        switch (potionName)
        {
            case "Healing Potion":
                duration = healingTime;
                break;

            case "Energy Potion":
                duration = energyTime;
                break;

            case "Sleep Potion":
                duration = sleepTime;
                break;
        }

        return testMode ? duration : duration * 60f;
    }

    public double GetRemainingTime(StoredPotion potion)
    {
        if (potion == null ||
            !potion.isInfusing ||
            potion.slotIndex < 0)
        {
            return 0;
        }

        return Math.Max(
            0,
            potion.finishTime - GetCurrentTime()
        );
    }

    public bool IsReady(StoredPotion potion)
    {
        if (potion == null ||
            !potion.isInfusing ||
            potion.slotIndex < 0)
        {
            return false;
        }

        return GetRemainingTime(potion) <= 0;
    }

    // =====================================
    // SELL POTION
    // =====================================

    public bool RemovePotion(int potionId)
    {
        StoredPotion potion = potions.Find(
            p => p.id == potionId
        );

        if (potion == null || !IsReady(potion))
            return false;

        potions.Remove(potion);

        Debug.Log(
            potion.potionName + " sold. Slot freed."
        );

        return true;
    }

    // =====================================
    // DISCARD POTION
    // =====================================

    public bool DiscardPotion(int potionId)
    {
        StoredPotion potion = potions.Find(
            p => p.id == potionId
        );

        if (potion == null)
            return false;

        string removedName = potion.potionName;
        potions.Remove(potion);
        ChapterSave.Write();

        Debug.Log(
            removedName +
            " discarded. Cabinet slot freed."
        );

        return true;
    }

    // =====================================
    // CABINET SLOTS
    // =====================================

    private int FindFreeCabinetSlot()
    {
        for (int i = 0; i < cabinetCapacity; i++)
        {
            bool occupied = potions.Exists(
                p => p.slotIndex == i
            );

            if (!occupied)
                return i;
        }

        return -1;
    }

    private double GetCurrentTime()
    {
        return Time.realtimeSinceStartupAsDouble;
    }
}
