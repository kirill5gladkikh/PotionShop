using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class RecipeJournal
{
    private readonly Button[] tabs = new Button[3];
    private readonly Dictionary<int, Button> rows = new();
    private Button prevPage, nextPage, prevGroup, nextGroup, supplyAction;
    private RectTransform recipeCard;
    private IngredientData[] pageIngredients;
    private IngredientData guideItem;
    private CustomerHistory.Visit guidedVisit;
    private AlchemyCatalog.Recipe guideRecipe;
    private string guideKey;
    private Image guideLight, guideSpark;
    private RectTransform guideTarget;
    private float guideTime;

    private void ResetGuideTargets()
    {
        rows.Clear();
        prevPage = nextPage = prevGroup = nextGroup = supplyAction = null;
        recipeCard = null;
        pageIngredients = null;
        // The lights belong to the outgoing spread and are destroyed with it.
        if (guideTarget && guideTarget != coverButton.transform) PointTo(null);
    }

    private void UpdateBookGuide()
    {
        var visit = CustomerHistory.Active;
        var manager = brewingStation ? brewingStation.ingredientManager : null;
        guideItem = null;
        if (visit == null || !NarrativeManager.OrderAllowed || !CustomerHistory.CanServe ||
            (visit.WasServed && !CustomerHistory.IsReturning) || NarrativeManager.InputBlocked ||
            StreetPassage.Busy || StreetFade.ChangingRoom || SceneNavigation.BrewExitOpen || closing)
        {
            PointTo(null);
            return;
        }
        if (guidedVisit != visit || (manager && !guideRecipe.Matches(manager.OrderRecipe.first, manager.OrderRecipe.second)))
        {
            guidedVisit = visit;
            if (manager) guideRecipe = manager.OrderRecipe;
            else CustomerRequests.TryRecipe(visit.Request, out guideRecipe, out _);
            guideKey = guideRecipe.first && guideRecipe.second
                ? AlchemyBatch.RecipeKey(guideRecipe.first.id, guideRecipe.second.id) : null;
        }
        if (guideKey == null || (manager && (manager.HasTwoIngredients() || manager.Batch != null)))
        {
            PointTo(null);
            return;
        }

        bool firstBrew = visit.ViewedRecipe != guideKey && !AlchemySession.HasBrewed(guideKey);
        if (manager)
        {
            int used = manager.SelectedIngredients.Count;
            var next = used == 0 ? guideRecipe.first : guideRecipe.second;
            if (NeedsShelf(next, manager)) guideItem = next;
            // Only one spare shelf slot exists. Don't replace a specimen still needed for step one.
            else if (used == 0 && guideRecipe.second != next && station.StockedIngredient(next.id) is { } source &&
                source.name == next.id && NeedsShelf(guideRecipe.second, manager)) guideItem = guideRecipe.second;
        }

        if (!shade.gameObject.activeSelf)
        {
            PointTo(firstBrew || guideItem ? coverButton.transform : null);
            return;
        }
        if (showOrderHint) { PointTo(null); return; }
        if (firstBrew)
        {
            if (section != Section.Recipes) { PointTo(tabs[(int)Section.Recipes].transform); return; }
            int index = bookRecipes.FindIndex(r => r.Matches(guideRecipe.first, guideRecipe.second));
            if (index < 0) { PointTo(null); return; }
            if (GuidePage(index / RecipesPerPage)) return;
            if (GuideRow(index % RecipesPerPage)) return;
            PointTo(recipeCard);
            if (Time.unscaledTime - guideTime > 1.25f) visit.ViewedRecipe = guideKey;
            return;
        }
        if (!guideItem) { PointTo(null); return; }
        if (section != Section.Ingredients) { PointTo(tabs[(int)Section.Ingredients].transform); return; }
        if (GuidePage((int)guideItem.category)) return;
        int slot = Array.IndexOf(pageIngredients, guideItem);
        if (slot < 0) { PointTo(null); return; }
        if (GuideRow(slot)) return;
        PointTo(supplyAction ? supplyAction.transform : null);
    }

    private bool NeedsShelf(IngredientData item, IngredientManager manager) =>
        AlchemySession.Offered(item) && manager.HasSupply(item) &&
        (!AlchemySession.Available(item) || !station.StockedIngredient(item.id));

    private bool GuidePage(int target)
    {
        if (target == page) return false;
        PointTo((target > page ? nextPage : prevPage).transform);
        return true;
    }

    private bool GuideRow(int index)
    {
        if (index == selected) return false;
        if (!rows.TryGetValue(index, out var target)) target = index > selected ? nextGroup : prevGroup;
        PointTo(target ? target.transform : null);
        return true;
    }

    private void PointTo(Transform next)
    {
        if (guideTarget != next)
        {
            if (guideTarget) guideTarget.localScale = Vector3.one;
            if (guideLight) Destroy(guideLight.gameObject);
            if (guideSpark) Destroy(guideSpark.gameObject);
            guideTarget = next as RectTransform;
            if (!guideTarget) return;
            guideTime = Time.unscaledTime;
            var size = guideTarget.sizeDelta;
            guideLight = ShopUi.Image(next, "Handbook guidance", size + new Vector2(48, 32),
                Vector2.zero, Color.clear, MarketingCanvas.Glow);
            guideLight.preserveAspect = false;
            guideLight.transform.SetAsFirstSibling();
            guideSpark = ShopUi.Image(next, "Guide glint", Vector2.one * 23, Vector2.zero, Color.white, ShopJuice.Glint);
        }
        if (!guideTarget) return;
        float wave = .5f + .5f * Mathf.Sin((Time.unscaledTime - guideTime) * 3.7f);
        bool cover = guideTarget == coverButton.transform;
        var extent = guideTarget.sizeDelta * .5f;
        guideTarget.localScale = Vector3.one * (1 + (cover ? .06f : .023f) * wave);
        guideLight.color = new Color(1, .73f, .17f, (cover ? .22f : .11f) + wave * .19f);
        float inset = guideTarget == recipeCard ? 20 : cover ? 10 : 5;
        guideSpark.rectTransform.anchoredPosition = new Vector2(extent.x - inset, extent.y - inset + wave * 5);
        guideSpark.rectTransform.localScale = Vector3.one * (.65f + .55f * wave);
        guideSpark.color = new Color(1, .82f, .23f, .72f + wave * .28f);
    }
}
