
using UnityEngine;
using System.Collections.Generic;

public class IngredientManager : MonoBehaviour
{
    [Header("Settings")]
    public int maxIngredients = 2;
    [SerializeField] private CauldronVisuals cauldronVisuals;

    private List<string> selectedIngredients =
        new List<string>();

    private List<string> addedToCauldron =
        new List<string>();

    private readonly Dictionary<string, Color> ingredientPigments = new Dictionary<string, Color>();

    internal bool HasWork => selectedIngredients.Count > 0;
    internal IReadOnlyList<string> SelectedIngredients => selectedIngredients;
    private SceneNavigation navigation;
    private CustomerHistory.Visit recipeVisit;
    private AlchemyCatalog.Recipe orderRecipe;
    private void Start() => navigation = FindFirstObjectByType<SceneNavigation>();

    internal AlchemyCatalog.Recipe OrderRecipe
    {
        get
        {
            var visit = CustomerHistory.Active;
            if (visit == null || !AlchemyCatalog.Data) return default;
            if (recipeVisit != visit)
            {
                recipeVisit = visit;
                if (!CustomerRequests.TryRecipe(visit.Request, out orderRecipe, out _))
                    orderRecipe = System.Array.Find(AlchemyCatalog.Data.recipes, recipe =>
                        recipe.main == visit.Request.Wants && !recipe.hasSide && recipe.first && recipe.second &&
                        (!visit.GreenhouseOrder || recipe.first.id == "RedBerry" || recipe.second.id == "RedBerry"));
            }
            return orderRecipe;
        }
    }

    public AlchemyBatch Batch { get; private set; }
    public string PotionName => Batch?.DisplayName ?? "";
    public int CauldronIngredientCount => addedToCauldron.Count;
    internal BrewingDiscardBin DiscardBin { get; set; }
    public Color FirstPigment { get; private set; }
    public Color MixedPigment { get; private set; }

    public bool TrySelectIngredient(string ingredientName, SpriteRenderer source = null)
    {
        IngredientData item = AlchemyCatalog.Find(ingredientName);
        if (item == null || !AlchemySession.Available(item) || selectedIngredients.Contains(ingredientName))
            return false;

        var recipe = OrderRecipe;
        var next = addedToCauldron.Count == 0 ? recipe.first : recipe.second;
        if (next && addedToCauldron.Count < 2 && (item != next || selectedIngredients.Count > addedToCauldron.Count))
        {
            var message = selectedIngredients.Count > addedToCauldron.Count
                ? new StoryText($"Prepare and add {next.DisplayName} to the cauldron first.",
                    $"Сначала обработайте и добавьте в котёл «{next.DisplayName}».")
                : new StoryText($"Next ingredient: {next.DisplayName}.", $"Следующий ингредиент — {next.DisplayName}.");
            navigation?.BrewingNotice(message);
            return false;
        }

        if (!HasSupply(item))
        {
            navigation?.BrewingNotice(new StoryText("Out of stock. Pick up more supplies in the greenhouse.",
                "Запас закончился. Пополните его в оранжерее."));
            return false;
        }

        if (selectedIngredients.Count >= maxIngredients)
        {
            navigation?.BrewingNotice(new StoryText("Both ingredient slots are full.", "Оба места для ингредиентов заняты."));
            return false;
        }

        foreach (string selected in selectedIngredients)
        {
            if (!IsOnWorkbench(selected)) continue;
            var other = AlchemyCatalog.Find(selected);
            if (other && SharesWorkArea(other.category, item.category))
            {
                navigation?.BrewingNotice(new StoryText("Clear this work surface before adding another ingredient.", "Сначала освободите эту рабочую поверхность."));
                return false;
            }
        }

        ingredientPigments[ingredientName] = item.pigment;
        selectedIngredients.Add(ingredientName);
        ShopActionAudio.Play(ShopActionAudio.Cue.IngredientPlaced);
        if (source) AlchemyMotif.Add(source, AlchemyCatalog.Describe(item.properties.Length > 0
            ? item.properties[0].effect : AlchemyEffect.Useless).tell, item.pigment, false);

        Debug.Log(
            "Selected: " + ingredientName +
            " (" + selectedIngredients.Count + "/2)"
        );

        return true;
    }

    internal int Reserved(IngredientData item)
    {
        int reserved = 0;
        foreach (string selected in selectedIngredients)
            if (AlchemyCatalog.Find(selected) == item) reserved++;
        return reserved;
    }

    internal bool HasSupply(IngredientData item) => ChapterTwo.CanUse(item.id, Reserved(item) + 1);

    private static bool SharesWorkArea(IngredientKind a, IngredientKind b)
    {
        bool aBoard = a == IngredientKind.Root || a == IngredientKind.Mushroom;
        bool bBoard = b == IngredientKind.Root || b == IngredientKind.Mushroom;
        return aBoard == bBoard;
    }

    internal bool IsNearest(string instanceName, Vector3 point)
    {
        IngredientData item = AlchemyCatalog.Find(instanceName);
        GameObject target = GameObject.Find(instanceName);
        if (!item || !target) return true;
        float distance = Vector2.SqrMagnitude(point - target.transform.position);
        foreach (string selected in selectedIngredients)
        {
            if (selected == instanceName || !IsOnWorkbench(selected)) continue;
            var other = AlchemyCatalog.Find(selected);
            if (!other || other.category != item.category) continue;
            GameObject candidate = GameObject.Find(selected);
            if (candidate && Vector2.SqrMagnitude(point - candidate.transform.position) < distance) return false;
        }
        return true;
    }

    public bool IsOnWorkbench(string ingredientName) =>
        selectedIngredients.Contains(ingredientName) && !addedToCauldron.Contains(ingredientName);

    internal bool WasAdded(string ingredientName) => addedToCauldron.Contains(ingredientName);

    public bool TryDropInBin(GameObject ingredient, Vector3 position) =>
        DiscardBin != null && DiscardBin.TryDrop(ingredient, position);

    public bool TryDiscard(string ingredientName)
    {
        if (!IsOnWorkbench(ingredientName))
            return false;

        selectedIngredients.Remove(ingredientName);
        ingredientPigments.Remove(ingredientName);
        return true;
    }

    internal void ShowCauldronDropTarget() => cauldronVisuals?.HintDrop();

    internal void SetBottleFilling(bool held)
    {
        if (cauldronVisuals) cauldronVisuals.FillingBottle = held;
    }

    public void AddIngredientToCauldron(string ingredientName, Vector3 dropPoint)
    {
        if (!selectedIngredients.Contains(ingredientName))
            return;

        if (addedToCauldron.Contains(ingredientName))
            return;

        addedToCauldron.Add(ingredientName);
        NarrativeManager.IngredientProcessed();
        ShopActionAudio.Play(ShopActionAudio.Cue.CauldronSplash);
        Color ingredientPigment = ingredientPigments[ingredientName];
        cauldronVisuals?.IngredientLanded(dropPoint, ingredientPigment, ingredientName == "Herb");
        if (addedToCauldron.Count == 1)
            FirstPigment = MixedPigment = ingredientPigment;
        else
            MixedPigment = IngredientPigment.Blend(MixedPigment, ingredientPigment, 1f / addedToCauldron.Count);

        Debug.Log(
            "Cauldron: " + addedToCauldron.Count +
            "/" + maxIngredients
        );

        if (IsReadyToStir() && addedToCauldron.Count >= 2)
        {
            Batch = AlchemyCatalog.Mix(AlchemyCatalog.Find(addedToCauldron[0]), AlchemyCatalog.Find(addedToCauldron[1]));
            MixedPigment = Batch.Color;
        }
    }

    public bool IsReadyToStir()
    {
        return addedToCauldron.Count == maxIngredients;
    }

    public bool HasTwoIngredients()
    {
        return selectedIngredients.Count == maxIngredients;
    }

    public List<string> GetSelectedIngredients()
    {
        return new List<string>(selectedIngredients);
    }

    public List<string> GetCauldronIngredients()
    {
        return new List<string>(addedToCauldron);
    }
}
