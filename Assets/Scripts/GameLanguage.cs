using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GameLanguage
{
#if UNITY_EDITOR
    private const string LanguageKey = "PotionShop.RussianSelected";
#endif
    public static bool IsRussian { get; private set; }

    private static readonly Dictionary<string, string> Russian = new Dictionary<string, string>
    {
        ["Potion Shop"] = "Лавка зелий",
        ["Play"] = "Играть",
        ["New Game"] = "Новая игра",
        ["Quit"] = "Выход",
        ["Start a new game?"] = "Начать новую игру?",
        ["The next autosave will replace your current progress."] = "При следующем автосохранении прежний прогресс будет заменён.",
        ["Continue"] = "Продолжить",
        ["Order: {0}"] = "Заказ: {0}",
        ["Settings"] = "Настройки",
        ["Back"] = "Назад",
        ["Volume: {0}%"] = "Громкость: {0}%",
        ["Language"] = "Язык",
        ["Language: {0}"] = "Язык: {0}",
        ["Russian"] = "Русский",
        ["English"] = "Английский",
        ["Potion"] = "Лавка",
        ["Shop"] = "зелий",
        ["Upgrades"] = "Улучшения",
        ["Brew Potion"] = "Сварить зелье",
        ["Return to Shop"] = "Вернуться в лавку",
        ["Coins: {0}"] = "Монеты: {0}",
        ["Reputation: {0}/100"] = "Репутация: {0}/100",
        ["Your potion cabinet is full!\nSell or discard a potion to make space."] =
            "Шкаф для зелий заполнен!\nПродайте или выбросьте зелье, чтобы освободить место.",
        ["All orders completed! You can still brew potions!"] =
            "Все заказы выполнены! Можно продолжить варить зелья.",
        ["Hello! Could you brew me one {0}!"] = "Здравствуйте! Мне нужно зелье «{0}»!",
        ["Wrong potion! My order was for one {0}!"] = "Это другое зелье! Мне нужно зелье «{0}»!",
        ["Thinking…"] = "Думаю…",
        ["Retry"] = "Повторить",
        ["My thoughts are tangled. I still need my {0}. Try again?"] =
            "Что-то мысли перепутались. Мне всё ещё нужно зелье «{0}». Попробуем снова?",
        ["Recipe Book"] = "Книга рецептов",
        [PotionRecipes.Healing] = "Исцеление",
        [PotionRecipes.Energy] = "Бодрость",
        [PotionRecipes.Sleep] = "Сон",
        ["Unknown Potion"] = "Неизвестное зелье",
        ["Upgrade Shop"] = "Магазин улучшений",
        ["Back to Shop"] = "Вернуться в лавку",
        ["Back to Categories"] = "К разделам",
        ["Wallpapers"] = "Обои",
        ["Decorations"] = "Украшения",
        ["Window Frames"] = "Оконные рамы",
        ["Potion Cabinets"] = "Шкафы для зелий",
        ["Display Counters"] = "Прилавки",
        ["Weathered Counter"] = "Старый прилавок",
        ["Restored Counter"] = "Обновлённый прилавок",
        ["Weathered Wood"] = "Старая деревянная рама",
        ["Plastic Frame"] = "Пластиковая рама",
        ["Coming Soon"] = "Скоро",
        ["Not enough coins"] = "Недостаточно монет",
        ["Test Mode"] = "Тестовый режим",
        ["Test Mode Active"] = "Тестовый режим включён",
        ["Take for Free"] = "Забрать бесплатно",
        ["Bare Wall"] = "Стена без украшений",
        ["Holly Candle"] = "Свеча с падубом",
        ["Paper Snowflakes"] = "Бумажные снежинки",
        ["Golden Tinsel"] = "Золотая мишура",
        ["Holly Wreath"] = "Зимний венок",
        ["Glass Baubles"] = "Ёлочные шары",
        ["Star Lantern"] = "Звёздный фонарь",
        ["Little Fir"] = "Ёлочка",
        ["Cuckoo Clock"] = "Часы с кукушкой",
        ["Brassbound Oak"] = "Дуб с латунью",
        ["Carved Cedar"] = "Резной кедр",
        ["Crowned Chestnut"] = "Резной каштан",
        ["Gilded Laurel"] = "Золотой лавр",
        ["Silver Frost"] = "Серебряный иней",
        ["Royal Garnet"] = "Царский гранат",
        ["Sapphire Crown"] = "Венец из сапфиров",
        ["Maple Shelf"] = "Кленовая полка",
        ["Cherry Carving"] = "Резная вишня",
        ["Sunflower Shelf"] = "Подсолнухи",
        ["Enamel & Gold"] = "Эмаль и золото",
        ["Amber Shelf"] = "Янтарная полка",
        ["Sun Crest"] = "Солнечный герб",
        ["Moonlight Shelf"] = "Лунная полка",
        ["Ruby Reliquary"] = "Рубиновый ларец",
        ["Braced Maple"] = "Крепкий клён",
        ["Cherry Scrolls"] = "Вишнёвые завитки",
        ["Sunflower Inlay"] = "Подсолнухи",
        ["Ivory Inlay"] = "Слоновая кость",
        ["Amber Medallion"] = "Янтарный медальон",
        ["Celestial Gold"] = "Золото небес",
        ["Ruby Treasury"] = "Рубиновая казна",
        ["Fir and Bells"] = "Ель и колокольчики",
        ["Weathered Shelf"] = "Старая полка",
        ["Winter Cabinet"] = "Зимняя полка для зелий",
        ["Frosted Wood Frame"] = "Морозная рама",
        ["Winter Counter"] = "Зимний прилавок",
        ["Buy  ·  {0} Coins"] = "Купить  ·  {0} мон.",
        ["{0} Coins"] = "Монеты: {0}",
        ["Weathered Plaster"] = "Старая штукатурка",
        ["First Frost"] = "Первый иней",
        ["Snowfall"] = "Снегопад",
        ["Winter Knit"] = "Зимняя вязка",
        ["Snowy Firs"] = "Заснеженные ели",
        ["Holly and Berries"] = "Падуб и ягоды",
        ["Silver Ornaments"] = "Серебряные игрушки",
        ["Fir Garland"] = "Еловая гирлянда",
        ["Christmas Brocade"] = "Рождественская парча",
        ["Midnight"] = "Полночь"
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Initialize()
    {
#if UNITY_EDITOR
        IsRussian = PlayerPrefs.GetInt(LanguageKey, 0) == 1;
#else
        IsRussian = false;
#endif
        SceneManager.sceneLoaded -= TranslateScene;
        SceneManager.sceneLoaded += TranslateScene;
    }

    public static void Select(bool russian)
    {
#if UNITY_EDITOR
        IsRussian = russian;
        PlayerPrefs.SetInt(LanguageKey, russian ? 1 : 0);
        PlayerPrefs.Save();
#endif
    }

    public static string Text(string english) =>
        IsRussian && !string.IsNullOrEmpty(english) && Russian.TryGetValue(english, out string russian)
            ? russian : english;

    public static string Format(string english, params object[] values) =>
        string.Format(Text(english), values);

    private static void TranslateScene(Scene scene, LoadSceneMode mode)
    {
        if (!IsRussian || (scene.name != "WinterPotionShop" && scene.name != "BrewingStation"))
            return;

        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (TMP_Text label in root.GetComponentsInChildren<TMP_Text>(true))
        {
            string translated = Text(label.text);
            if (translated == label.text)
                continue;

            label.enableAutoSizing = true;
            label.fontSizeMin = label.fontSize * 0.62f;
            label.fontSizeMax = label.fontSize;
            label.text = translated;
        }
    }
}
