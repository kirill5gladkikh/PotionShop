using System;
using UnityEngine;

internal static class WinterFurnishings
{
    [Flags]
    internal enum Item : long
    {
        // The first four bits are stored in existing chapter saves.
        Cabinet = 1, Garland = 2, Frame = 4, Counter = 8,
        Candle = 1L << 4, Tree = 1L << 5, Snowflake = 1L << 6, Wreath = 1L << 7,
        Clock = 1L << 8, Lantern = 1L << 9, Tinsel = 1L << 10, Baubles = 1L << 11,
        OakFrame = 1L << 12, CedarFrame = 1L << 13, ChestnutFrame = 1L << 14,
        LaurelFrame = 1L << 15, IceFrame = 1L << 16, GarnetFrame = 1L << 17, SapphireFrame = 1L << 18,
        MapleShelf = 1L << 19, CherryShelf = 1L << 20, SunflowerShelf = 1L << 21,
        EnamelShelf = 1L << 22, AmberShelf = 1L << 23, SunShelf = 1L << 24,
        MoonShelf = 1L << 25, RubyShelf = 1L << 26,
        MapleCounter = 1L << 27, CherryCounter = 1L << 28, SunflowerCounter = 1L << 29,
        EnamelCounter = 1L << 30, AmberCounter = 1L << 31, MoonCounter = 1L << 32, RubyCounter = 1L << 33
    }

    internal const Item Decorations = Item.Garland | Item.Candle | Item.Tree | Item.Snowflake |
        Item.Wreath | Item.Clock | Item.Lantern | Item.Tinsel | Item.Baubles;
    internal const Item Frames = Item.Frame | Item.OakFrame | Item.CedarFrame | Item.ChestnutFrame |
        Item.LaurelFrame | Item.IceFrame | Item.GarnetFrame | Item.SapphireFrame;
    internal const Item Shelves = Item.Cabinet | Item.MapleShelf | Item.CherryShelf | Item.SunflowerShelf |
        Item.EnamelShelf | Item.AmberShelf | Item.SunShelf | Item.MoonShelf | Item.RubyShelf;
    internal const Item Counters = Item.Counter | Item.MapleCounter | Item.CherryCounter | Item.SunflowerCounter |
        Item.EnamelCounter | Item.AmberCounter | Item.MoonCounter | Item.RubyCounter;

    internal static Sprite Artwork(Item item) => Resources.Load<Sprite>("ShopUpgrades/" + item);

    internal static Sprite Selected(Item group, Item original, Sprite originalArt)
    {
        Item choice = equipped & group;
        if (choice == 0) return null;
        return choice == original ? originalArt : Artwork(choice);
    }

    private static Item owned;
    private static Item equipped;

    internal static bool IsOwned(Item item) => (owned & item) != 0;
    internal static bool IsEquipped(Item item) => (equipped & item) != 0;

    internal static bool BuyOrEquip(Item item, int price)
    {
        if (!IsOwned(item) && !SceneNavigation.BuyShopUpgrade(price))
            return false;
        owned |= item;
        if ((item & Frames) != 0) Unequip(Frames);
        else if ((item & Shelves) != 0) Unequip(Shelves);
        else if ((item & Counters) != 0) Unequip(Counters);
        else if (IsEquipped(item))
        {
            Unequip(item);
            return true;
        }
        equipped |= item;
        return true;
    }

    internal static void Unequip(Item item) => equipped &= ~item;

    internal static void SaveTo(ChapterSave.Checkpoint saved)
    {
        saved.furnishings = (long)owned;
        saved.equippedFurnishings = (long)equipped;
    }

    internal static void Restore(ChapterSave.Checkpoint saved)
    {
        owned = (Item)saved.furnishings;
        equipped = (Item)saved.equippedFurnishings & owned;
    }

    internal static void Reset()
    {
        owned = 0;
        equipped = 0;
    }
}
