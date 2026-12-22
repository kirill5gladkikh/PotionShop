using System;
using UnityEngine;

[CreateAssetMenu(menuName = "Potion Shop/Wallpaper Catalog")]
public sealed class ShopWallpaperCatalog : ScriptableObject
{
    [Serializable]
    public struct Wallpaper
    {
        public string name;
        public int price;
        public Sprite sprite;
    }

    [SerializeField] private Wallpaper[] wallpapers;

    public int Count => wallpapers.Length;
    public Wallpaper this[int index] => wallpapers[index];
}
