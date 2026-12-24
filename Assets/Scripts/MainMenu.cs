using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.InputSystem;

public sealed class MainMenu : MonoBehaviour
{
    private const string ShopScene = "WinterPotionShop";

    [SerializeField] private Button playButton;
    [SerializeField] private AudioClip openingWind;
    private readonly Dictionary<TMP_Text, string> labels = new Dictionary<TMP_Text, string>();
    private static readonly Color Gold = new Color32(204, 159, 85, 255);
    private static readonly Color Cream = new Color32(255, 234, 188, 255);
    private static readonly Color Panel = new Color32(29, 48, 40, 255);
    private GameObject settings;
    private GameObject languageChoices;
    [SerializeField] private TMP_Text title;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button quitButton;
    private GameObject newGamePrompt;
    private Button cancelNewGame;
    [SerializeField] private Button continueButton;
    private Button volumeDown;
    private Button languageButton;
    private Button russianButton;
    private Button englishButton;
    private TMP_Text languageLabel, volumeLabel;
    private TMP_FontAsset font;

    private void Awake()
    {
        font = GardenUI.Rules.font;
        title.font = ShopUi.SignFont;
        labels.Add(title, "Potion Shop");
        labels.Add(playButton.transform.Find("Play").GetComponent<TMP_Text>(), "New Game");
        labels.Add(continueButton.GetComponentInChildren<TMP_Text>(true), "Continue");
        labels.Add(settingsButton.GetComponentInChildren<TMP_Text>(), "Settings");
        labels.Add(quitButton.GetComponentInChildren<TMP_Text>(), "Quit");
        continueButton.onClick.AddListener(Continue);
        settingsButton.onClick.AddListener(() => ShowSettings(true));
        quitButton.onClick.AddListener(QuitGame);
        bool canContinue = ChapterSave.Read() != null;
        continueButton.gameObject.SetActive(canContinue);
        if (!canContinue)
        {
            foreach (var entry in new[] { playButton, settingsButton, quitButton })
                ((RectTransform)entry.transform).anchoredPosition += Vector2.up * 57;
            continueButton = null;
        }

        Image backdrop = ShopUi.Image(transform, "Settings Overlay", Vector2.zero, Vector2.zero,
            new Color(0.045f, 0.075f, 0.06f, 0.84f));
        backdrop.rectTransform.anchorMin = Vector2.zero;
        backdrop.rectTransform.anchorMax = Vector2.one;
        backdrop.raycastTarget = true;
        settings = backdrop.gameObject;
        var border = ShopUi.Image(backdrop.transform, "Settings Frame", new Vector2(614f, 570f), Vector2.zero, Gold);
        var surface = ShopUi.Image(border.transform, "Settings Panel", new Vector2(606f, 562f), Vector2.zero, Panel);
        MakeLabel(surface.transform, "Settings", new Vector2(440f, 76f), new Vector2(0, 212f), 55);
        if (Application.isEditor)
        {
            languageButton = MakeButton(surface.transform, "Language", new Vector2(0, 122f),
                new Vector2(392f, 62f), ToggleLanguageChoices);
            languageLabel = languageButton.GetComponentInChildren<TMP_Text>();
            languageChoices = ShopUi.Rect(surface.transform, "Language choices", Vector2.zero, Vector2.zero).gameObject;
            russianButton = MakeButton(languageChoices.transform, "Russian", new Vector2(-101f, 42f),
                new Vector2(190f, 60f), () => SelectLanguage(true));
            englishButton = MakeButton(languageChoices.transform, "English", new Vector2(101f, 42f),
                new Vector2(190f, 60f), () => SelectLanguage(false));
        }
        float volumeY = Application.isEditor ? -58f : 16f;
        var volume = ShopUi.Image(surface.transform, "Volume", new Vector2(244, 62), new Vector2(0, volumeY), Panel);
        volumeLabel = ShopUi.Text(volume.transform, "", new Vector2(240, 57), Vector2.zero, 30, Cream);
        volumeLabel.font = font;
        volumeLabel.enableAutoSizing = true;
        volumeLabel.fontSizeMax = 30;
        volumeLabel.fontSizeMin = 21;
        volumeDown = MakeButton(surface.transform, "-", new Vector2(-161, volumeY), new Vector2(70, 62), () => AdjustVolume(-10));
        MakeButton(surface.transform, "+", new Vector2(161, volumeY), new Vector2(70, 62), () => AdjustVolume(10));
        MakeButton(surface.transform, "Back", new Vector2(0, -184f), new Vector2(270f, 66f),
            () => ShowSettings(false));
        if (canContinue) BuildNewGamePrompt();
        ApplyLanguage();
        ShowSettings(false);
    }

    private void BuildNewGamePrompt()
    {
        Image overlay = ShopUi.Image(transform, "New Game Prompt", Vector2.zero, Vector2.zero,
            new Color(.045f, .075f, .06f, .86f));
        GardenUI.Stretch(overlay.rectTransform);
        overlay.raycastTarget = true;
        newGamePrompt = overlay.gameObject;
        var frame = ShopUi.Image(overlay.transform, "Frame", new Vector2(600, 292), Vector2.zero, Gold);
        var panel = ShopUi.Image(frame.transform, "Panel", new Vector2(592, 284), Vector2.zero, Panel);
        MakeLabel(panel.transform, "Start a new game?", new Vector2(530, 64), new Vector2(0, 86), 39);
        MakeLabel(panel.transform, "The next autosave will replace your current progress.",
            new Vector2(526, 80), new Vector2(0, 12), 28);
        cancelNewGame = MakeButton(panel.transform, "Back", new Vector2(-136, -80),
            new Vector2(248, 64), () => ShowNewGamePrompt(false));
        MakeButton(panel.transform, "New Game", new Vector2(136, -80),
            new Vector2(248, 64), () => StartGame(null));
        newGamePrompt.SetActive(false);
    }

    private void ShowNewGamePrompt(bool open)
    {
        newGamePrompt.SetActive(open);
        SetMenuEnabled(!open);
        EventSystem.current?.SetSelectedGameObject(open ? cancelNewGame.gameObject : playButton.gameObject);
    }

    private void Update()
    {
        if (starting || Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame) return;
        if (newGamePrompt && newGamePrompt.activeSelf) ShowNewGamePrompt(false);
        else if (languageChoices && languageChoices.activeSelf)
        {
            languageChoices.SetActive(false);
            EventSystem.current?.SetSelectedGameObject(languageButton.gameObject);
        }
        else ShowSettings(!settings.activeSelf);
    }

    private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.ExitPlaymode();
#else
        Application.Quit();
#endif
    }

    private void SetMenuEnabled(bool enabledState)
    {
        playButton.interactable = settingsButton.interactable = quitButton.interactable = enabledState;
        if (continueButton) continueButton.interactable = enabledState;
    }

    private void ShowSettings(bool open)
    {
        settings.SetActive(open);
        if (languageChoices) languageChoices.SetActive(false);
        SetMenuEnabled(!open);
        var selected = open ? (languageButton ? languageButton : volumeDown) : (continueButton ? continueButton : playButton);
        EventSystem.current?.SetSelectedGameObject(selected.gameObject);
    }

    private void ToggleLanguageChoices()
    {
        languageChoices.SetActive(!languageChoices.activeSelf);
        if (languageChoices.activeSelf)
            EventSystem.current?.SetSelectedGameObject((GameLanguage.IsRussian ? englishButton : russianButton).gameObject);
    }

    private void SelectLanguage(bool russian)
    {
        GameLanguage.Select(russian);
        ApplyLanguage();
        languageChoices.SetActive(false);
        EventSystem.current?.SetSelectedGameObject(languageButton.gameObject);
    }

    private void AdjustVolume(int step)
    {
        ShopActionAudio.SetVolume(ShopActionAudio.Volume + step);
        UpdateVolumeLabel();
    }

    private void UpdateVolumeLabel() =>
        volumeLabel.text = GameLanguage.Format("Volume: {0}%", ShopActionAudio.Volume);

    private void ApplyLanguage()
    {
        foreach (var pair in labels)
            pair.Key.text = GameLanguage.Text(pair.Value);
        UpdateVolumeLabel();
        if (!languageLabel) return;
        languageLabel.text = GameLanguage.Format("Language: {0}", GameLanguage.Text(GameLanguage.IsRussian ? "Russian" : "English"));
        russianButton.interactable = !GameLanguage.IsRussian;
        englishButton.interactable = GameLanguage.IsRussian;
    }

    private Button MakeButton(Transform parent, string title, Vector2 position, Vector2 size, UnityAction action)
    {
        Image frame = ShopUi.Image(parent, title, size, position, Gold);
        frame.raycastTarget = true;
        Image face = ShopUi.Image(frame.transform, "Button Face", size - Vector2.one * 4f, Vector2.zero, Panel);
        MakeLabel(face.transform, title, size - new Vector2(20f, 6f), Vector2.zero, size.y > 70f ? 40 : 32);
        var button = frame.gameObject.AddComponent<Button>();
        button.targetGraphic = face;
        ColorBlock colors = button.colors;
        colors.highlightedColor = colors.selectedColor = new Color(1.32f, 1.32f, 1.32f);
        colors.disabledColor = new Color(0.59f, 0.59f, 0.59f);
        button.colors = colors;
        button.onClick.AddListener(action);
        return button;
    }

    private void MakeLabel(Transform parent, string title, Vector2 size, Vector2 position, float points)
    {
        TMP_Text label = ShopUi.Text(parent, title, size, position, points, Cream);
        label.font = font;
        label.enableAutoSizing = true;
        label.fontSizeMin = points * 0.65f;
        label.fontSizeMax = points;
        labels.Add(label, title);
    }

    public void Play()
    {
        if (starting || !playButton.interactable) return;
        if (newGamePrompt) ShowNewGamePrompt(true);
        else StartGame(null);
    }

    private void Continue()
    {
        var saved = ChapterSave.Read();
        if (saved != null) StartGame(saved);
    }

    private bool starting;
    private void StartGame(ChapterSave.Checkpoint saved)
    {
        if (starting) return;
        starting = true;
        SetMenuEnabled(false);
        if (newGamePrompt) newGamePrompt.SetActive(false);
        NarrativeManager.Begin(font, openingWind, saved);
        SceneManager.LoadSceneAsync(ShopScene);
    }
}
