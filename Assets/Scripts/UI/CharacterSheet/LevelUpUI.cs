using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The level-up window: the summary with the class choice, and the ability score. The other choices have panels of their own
/// (<see cref="CharacterCreationManager"/>). <see cref="UiLevelUpDecider"/> opens it for each question, and it closes with the
/// answer; the order of the choices is in <see cref="LevelUpFlow"/>, every rule in <see cref="LevelUpRules"/>.
/// </summary>
public class LevelUpUI : MonoBehaviour
{
    private GameObject _panel;
    private LevelUpSession _session;
    private LevelUpData _currentLevelUp => _session?.Data;
    private List<string> _classes;
    private Action<string> _classAnswer;
    private Action<AbilityType> _abilityAnswer;

    private Transform _contentContainer;
    private CharacterCreationManager _characterCreationManager;

    /// <summary>What the level gives, and which of <paramref name="classes"/> it is taken in.</summary>
    public void ShowClassChoice(LevelUpSession session, List<string> classes, Action<string> answer)
    {
        Debug.Log($"[LevelUpUI] Showing level-up for {GetCharacterName(session.Character)}");
        _session = session;
        _classes = classes;
        _classAnswer = answer;
        Open();
        ShowSummary();
    }

    /// <summary>Which score is raised by 1.</summary>
    public void ShowAbilityChoice(LevelUpSession session, Action<AbilityType> answer)
    {
        _session = session;
        _abilityAnswer = answer;
        Open();
        ShowAbilityIncrease();
    }

    private void Open()
    {
        if (_panel == null)
            BuildUI();
        _panel.SetActive(true);
    }

    private void Close() => _panel.SetActive(false);

    private void AnswerClass(string className)
    {
        Close();
        _classAnswer(className);
    }

    private void ShowSummary()
    {
        ClearContent();

        CharacterStats stats = _currentLevelUp.Character != null ? _currentLevelUp.Character.Stats : null;
        string characterName = GetCharacterName(_currentLevelUp.Character);

        LevelUpRules.ChooseClass(_session, _session.ClassName);

        CreateTitle($"{characterName} - LEVEL {_currentLevelUp.NewLevel}!");
        CreateInfoText("You gained a level! Choose which class to advance.", true, new Color(0.85f, 0.95f, 1f));

        CreateInfoText($"Previous Level: {_currentLevelUp.OldLevel}");
        CreateInfoText($"New Level: {_currentLevelUp.NewLevel}", true, Color.yellow);
        if (stats != null)
            CreateInfoText($"Classes: {stats.ClassSummary}", true, new Color(0.75f, 0.9f, 1f));

        if (stats != null)
        {
            string favored = string.IsNullOrWhiteSpace(stats.FavoredClass) ? "None" : stats.FavoredClass;
            string penalty = MulticlassXpRules.Label(stats.XpPenaltyPercent);
            Color penaltyColor = stats.HasXPPenalty ? new Color(1f, 0.6f, 0.35f) : new Color(0.6f, 1f, 0.6f);
            CreateInfoText($"Favored Class: {favored} | {penalty}", true, penaltyColor);
        }

        CreateSeparator();
        CreateInfoText("Choose class to advance:", true, Color.cyan);
        CreateClassSelectionDropdown(_classes, _session.ClassName);
        CreateSeparator();

        CreateInfoText("GAINS:", true);
        CreateInfoText($"• Hit Points: +{Mathf.Max(1, _currentLevelUp.HPGained)}");

        if (_currentLevelUp.NewBAB > _currentLevelUp.OldBAB)
            CreateInfoText($"• Base Attack Bonus: {_currentLevelUp.OldBAB} → {_currentLevelUp.NewBAB}");

        if (_currentLevelUp.NewFortSave > _currentLevelUp.OldFortSave)
            CreateInfoText($"• Fortitude Save: {_currentLevelUp.OldFortSave} → {_currentLevelUp.NewFortSave}");

        if (_currentLevelUp.NewRefSave > _currentLevelUp.OldRefSave)
            CreateInfoText($"• Reflex Save: {_currentLevelUp.OldRefSave} → {_currentLevelUp.NewRefSave}");

        if (_currentLevelUp.NewWillSave > _currentLevelUp.OldWillSave)
            CreateInfoText($"• Will Save: {_currentLevelUp.OldWillSave} → {_currentLevelUp.NewWillSave}");

        if (_currentLevelUp.NeedsAbilityIncrease)
            CreateInfoText("• Ability Score: +1 to one ability", true, Color.green);

        if (_currentLevelUp.NeedsFeat)
        {
            int featCount = Mathf.Max(1, _currentLevelUp.TotalFeatsToSelect);
            string featText = featCount == 1 ? "• Feat: Choose 1 new feat" : $"• Feats: Choose {featCount} new feats";
            CreateInfoText(featText, true, Color.green);
        }

        if (_currentLevelUp.SkillPointsToAllocate > 0)
        {
            if (_currentLevelUp.SkillPointsFromClassPool > 0)
            {
                CreateInfoText(
                    $"• Skill Points: {_currentLevelUp.SkillPointsNew} (new) + {_currentLevelUp.SkillPointsFromClassPool} ({_session.ClassName} pool) = {_currentLevelUp.SkillPointsToAllocate} available",
                    true,
                    Color.green);
            }
            else
            {
                CreateInfoText($"• Skill Points: {_currentLevelUp.SkillPointsNew} available", true, Color.green);
            }
        }

        if (_currentLevelUp.NeedsSpellSelection)
            CreateInfoText($"• Spells: {GetSpellSummaryText(_session.ClassName)}", true, Color.green);

        CreateButton("Continue", () => AnswerClass(_session.ClassName));
    }

    private void CreateClassSelectionDropdown(List<string> availableClasses, string selectedClassName)
    {
        if (_contentContainer == null || availableClasses == null || availableClasses.Count == 0)
            return;

        // Root container for the dropdown row
        GameObject dropdownRoot = new GameObject("ClassDropdownRow", typeof(RectTransform), typeof(LayoutElement));
        dropdownRoot.transform.SetParent(_contentContainer, false);

        LayoutElement rootLayout = dropdownRoot.GetComponent<LayoutElement>();
        rootLayout.preferredHeight = 44f;
        rootLayout.minHeight = 44f;
        rootLayout.flexibleWidth = 1f;

        // Dropdown GameObject
        GameObject dropdownObj = new GameObject("ClassDropdown", typeof(RectTransform), typeof(Image), typeof(TMP_Dropdown), typeof(LayoutElement));
        dropdownObj.transform.SetParent(dropdownRoot.transform, false);

        RectTransform dropdownRect = dropdownObj.GetComponent<RectTransform>();
        dropdownRect.anchorMin = new Vector2(0.15f, 0f);
        dropdownRect.anchorMax = new Vector2(0.85f, 1f);
        dropdownRect.offsetMin = Vector2.zero;
        dropdownRect.offsetMax = Vector2.zero;

        Image dropdownBg = dropdownObj.GetComponent<Image>();
        dropdownBg.color = new Color(0.12f, 0.16f, 0.24f, 1f);

        // Caption text (shows selected value)
        GameObject captionObj = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        captionObj.transform.SetParent(dropdownObj.transform, false);

        RectTransform captionRect = captionObj.GetComponent<RectTransform>();
        captionRect.anchorMin = new Vector2(0f, 0f);
        captionRect.anchorMax = new Vector2(1f, 1f);
        captionRect.offsetMin = new Vector2(10f, 2f);
        captionRect.offsetMax = new Vector2(-30f, -2f);

        TextMeshProUGUI captionText = captionObj.GetComponent<TextMeshProUGUI>();
        EnsureTMPFontAsset(captionText);
        captionText.fontSize = 18;
        captionText.color = new Color(0.9f, 0.85f, 0.6f);
        captionText.alignment = TextAlignmentOptions.MidlineLeft;
        captionText.enableWordWrapping = false;
        captionText.overflowMode = TextOverflowModes.Ellipsis;

        // Arrow indicator
        GameObject arrowObj = new GameObject("Arrow", typeof(RectTransform), typeof(TextMeshProUGUI));
        arrowObj.transform.SetParent(dropdownObj.transform, false);

        RectTransform arrowRect = arrowObj.GetComponent<RectTransform>();
        arrowRect.anchorMin = new Vector2(1f, 0f);
        arrowRect.anchorMax = new Vector2(1f, 1f);
        arrowRect.pivot = new Vector2(1f, 0.5f);
        arrowRect.sizeDelta = new Vector2(30f, 0f);
        arrowRect.anchoredPosition = new Vector2(-4f, 0f);

        TextMeshProUGUI arrowText = arrowObj.GetComponent<TextMeshProUGUI>();
        EnsureTMPFontAsset(arrowText);
        arrowText.text = "▼";
        arrowText.fontSize = 14;
        arrowText.color = Color.white;
        arrowText.alignment = TextAlignmentOptions.Center;

        // Template (dropdown list that appears on click)
        GameObject templateObj = new GameObject("Template", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
        templateObj.transform.SetParent(dropdownObj.transform, false);

        RectTransform templateRect = templateObj.GetComponent<RectTransform>();
        templateRect.anchorMin = new Vector2(0f, 0f);
        templateRect.anchorMax = new Vector2(1f, 0f);
        templateRect.pivot = new Vector2(0.5f, 1f);
        templateRect.sizeDelta = new Vector2(0f, 280f); // ~8 visible items at 32px each

        Image templateBg = templateObj.GetComponent<Image>();
        templateBg.color = new Color(0.08f, 0.1f, 0.18f, 0.98f);

        // Viewport inside template
        GameObject tViewport = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
        tViewport.transform.SetParent(templateObj.transform, false);

        RectTransform tViewportRect = tViewport.GetComponent<RectTransform>();
        tViewportRect.anchorMin = Vector2.zero;
        tViewportRect.anchorMax = Vector2.one;
        tViewportRect.offsetMin = Vector2.zero;
        tViewportRect.offsetMax = Vector2.zero;

        Image tViewportImg = tViewport.GetComponent<Image>();
        tViewportImg.color = Color.white;
        tViewport.GetComponent<Mask>().showMaskGraphic = false;

        // Content inside viewport
        GameObject tContent = new GameObject("Content", typeof(RectTransform));
        tContent.transform.SetParent(tViewport.transform, false);

        RectTransform tContentRect = tContent.GetComponent<RectTransform>();
        tContentRect.anchorMin = new Vector2(0f, 1f);
        tContentRect.anchorMax = new Vector2(1f, 1f);
        tContentRect.pivot = new Vector2(0.5f, 1f);
        tContentRect.sizeDelta = new Vector2(0f, 28f);

        ScrollRect tScroll = templateObj.GetComponent<ScrollRect>();
        tScroll.content = tContentRect;
        tScroll.viewport = tViewportRect;
        tScroll.horizontal = false;
        tScroll.vertical = true;
        tScroll.movementType = ScrollRect.MovementType.Clamped;
        tScroll.scrollSensitivity = 30f;

        // Scrollbar for the dropdown template
        GameObject tScrollbarObj = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        tScrollbarObj.transform.SetParent(templateObj.transform, false);

        RectTransform tScrollbarRect = tScrollbarObj.GetComponent<RectTransform>();
        tScrollbarRect.anchorMin = new Vector2(1f, 0f);
        tScrollbarRect.anchorMax = new Vector2(1f, 1f);
        tScrollbarRect.pivot = new Vector2(1f, 0.5f);
        tScrollbarRect.sizeDelta = new Vector2(14f, 0f);
        tScrollbarRect.anchoredPosition = Vector2.zero;

        Image tScrollbarBg = tScrollbarObj.GetComponent<Image>();
        tScrollbarBg.color = new Color(0.06f, 0.08f, 0.12f, 0.8f);

        GameObject tHandleArea = new GameObject("SlidingArea", typeof(RectTransform));
        tHandleArea.transform.SetParent(tScrollbarObj.transform, false);
        RectTransform tHandleAreaRect = tHandleArea.GetComponent<RectTransform>();
        tHandleAreaRect.anchorMin = Vector2.zero;
        tHandleAreaRect.anchorMax = Vector2.one;
        tHandleAreaRect.offsetMin = Vector2.zero;
        tHandleAreaRect.offsetMax = Vector2.zero;

        GameObject tHandle = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        tHandle.transform.SetParent(tHandleArea.transform, false);
        RectTransform tHandleRect = tHandle.GetComponent<RectTransform>();
        tHandleRect.anchorMin = Vector2.zero;
        tHandleRect.anchorMax = new Vector2(1f, 0.2f);
        tHandleRect.offsetMin = Vector2.zero;
        tHandleRect.offsetMax = Vector2.zero;

        Image tHandleImg = tHandle.GetComponent<Image>();
        tHandleImg.color = new Color(0.5f, 0.5f, 0.6f, 0.9f);

        Scrollbar tScrollbar = tScrollbarObj.GetComponent<Scrollbar>();
        tScrollbar.handleRect = tHandleRect;
        tScrollbar.direction = Scrollbar.Direction.BottomToTop;
        tScrollbar.targetGraphic = tHandleImg;

        tScroll.verticalScrollbar = tScrollbar;
        tScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

        // Shrink viewport to leave room for scrollbar
        tViewportRect.offsetMax = new Vector2(-14f, 0f);

        // Item template (single option row)
        GameObject itemObj = new GameObject("Item", typeof(RectTransform), typeof(Toggle));
        itemObj.transform.SetParent(tContent.transform, false);

        RectTransform itemRect = itemObj.GetComponent<RectTransform>();
        itemRect.anchorMin = new Vector2(0f, 0.5f);
        itemRect.anchorMax = new Vector2(1f, 0.5f);
        itemRect.sizeDelta = new Vector2(0f, 32f);

        // Item background
        GameObject itemBgObj = new GameObject("Item Background", typeof(RectTransform), typeof(Image));
        itemBgObj.transform.SetParent(itemObj.transform, false);

        RectTransform itemBgRect = itemBgObj.GetComponent<RectTransform>();
        itemBgRect.anchorMin = Vector2.zero;
        itemBgRect.anchorMax = Vector2.one;
        itemBgRect.offsetMin = Vector2.zero;
        itemBgRect.offsetMax = Vector2.zero;

        Image itemBgImage = itemBgObj.GetComponent<Image>();
        itemBgImage.color = new Color(0.15f, 0.2f, 0.3f, 0.6f);

        // Item checkmark (highlight indicator)
        GameObject checkObj = new GameObject("Item Checkmark", typeof(RectTransform), typeof(Image));
        checkObj.transform.SetParent(itemObj.transform, false);

        RectTransform checkRect = checkObj.GetComponent<RectTransform>();
        checkRect.anchorMin = new Vector2(0f, 0.5f);
        checkRect.anchorMax = new Vector2(0f, 0.5f);
        checkRect.pivot = new Vector2(0f, 0.5f);
        checkRect.sizeDelta = new Vector2(20f, 20f);
        checkRect.anchoredPosition = new Vector2(4f, 0f);

        Image checkImg = checkObj.GetComponent<Image>();
        checkImg.color = new Color(0.9f, 0.8f, 0.5f);

        // Item label
        GameObject itemLabelObj = new GameObject("Item Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        itemLabelObj.transform.SetParent(itemObj.transform, false);

        RectTransform itemLabelRect = itemLabelObj.GetComponent<RectTransform>();
        itemLabelRect.anchorMin = Vector2.zero;
        itemLabelRect.anchorMax = Vector2.one;
        itemLabelRect.offsetMin = new Vector2(28f, 0f);
        itemLabelRect.offsetMax = new Vector2(-8f, 0f);

        TextMeshProUGUI itemLabelTMP = itemLabelObj.GetComponent<TextMeshProUGUI>();
        EnsureTMPFontAsset(itemLabelTMP);
        itemLabelTMP.fontSize = 16;
        itemLabelTMP.color = Color.white;
        itemLabelTMP.alignment = TextAlignmentOptions.MidlineLeft;

        // Configure toggle
        Toggle toggle = itemObj.GetComponent<Toggle>();
        toggle.targetGraphic = itemBgImage;
        toggle.graphic = checkImg;
        toggle.isOn = true;

        templateObj.SetActive(false);

        // Configure TMP_Dropdown
        TMP_Dropdown dropdown = dropdownObj.GetComponent<TMP_Dropdown>();
        dropdown.captionText = captionText;
        dropdown.itemText = itemLabelTMP;
        dropdown.template = templateRect;

        // Populate options
        dropdown.ClearOptions();
        List<string> options = new List<string>();
        int selectedIndex = 0;
        for (int i = 0; i < availableClasses.Count; i++)
        {
            options.Add(availableClasses[i]);
            if (string.Equals(availableClasses[i], selectedClassName, StringComparison.OrdinalIgnoreCase))
                selectedIndex = i;
        }
        dropdown.AddOptions(options);
        dropdown.value = selectedIndex;
        dropdown.RefreshShownValue();

        // On value changed handler
        dropdown.onValueChanged.AddListener((int index) =>
        {
            if (index >= 0 && index < availableClasses.Count)
            {
                _session.ClassName = availableClasses[index];
                ShowSummary();
            }
        });

        Debug.Log($"[LevelUpUI] Created class dropdown with {options.Count} PC classes, selected: {selectedClassName}");
    }

    private static GameObject CreateScrollbar(Transform parent)
    {
        GameObject scrollbarObj = new GameObject("Scrollbar", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
        scrollbarObj.transform.SetParent(parent, false);

        RectTransform scrollbarRect = scrollbarObj.GetComponent<RectTransform>();
        scrollbarRect.anchorMin = new Vector2(1f, 0f);
        scrollbarRect.anchorMax = new Vector2(1f, 1f);
        scrollbarRect.pivot = new Vector2(1f, 1f);
        scrollbarRect.offsetMin = new Vector2(-20f, 10f);
        scrollbarRect.offsetMax = new Vector2(-8f, -10f);

        Image scrollbarTrack = scrollbarObj.GetComponent<Image>();
        scrollbarTrack.color = new Color(0.15f, 0.2f, 0.3f, 0.95f);

        GameObject slidingArea = new GameObject("Sliding Area", typeof(RectTransform));
        slidingArea.transform.SetParent(scrollbarObj.transform, false);

        RectTransform slidingAreaRect = slidingArea.GetComponent<RectTransform>();
        slidingAreaRect.anchorMin = Vector2.zero;
        slidingAreaRect.anchorMax = Vector2.one;
        slidingAreaRect.offsetMin = new Vector2(2f, 2f);
        slidingAreaRect.offsetMax = new Vector2(-2f, -2f);

        GameObject handleObj = new GameObject("Handle", typeof(RectTransform), typeof(Image));
        handleObj.transform.SetParent(slidingArea.transform, false);

        RectTransform handleRect = handleObj.GetComponent<RectTransform>();
        handleRect.anchorMin = Vector2.zero;
        handleRect.anchorMax = Vector2.one;
        handleRect.offsetMin = Vector2.zero;
        handleRect.offsetMax = Vector2.zero;

        Image handleImage = handleObj.GetComponent<Image>();
        handleImage.color = new Color(0.36f, 0.56f, 0.92f, 1f);

        Scrollbar scrollbar = scrollbarObj.GetComponent<Scrollbar>();
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.targetGraphic = handleImage;
        scrollbar.handleRect = handleRect;
        scrollbar.size = 0.2f;

        return scrollbarObj;
    }

    private void ShowAbilityIncrease()
    {
        ClearContent();

        CreateTitle("Choose Ability Score Increase");
        CreateInfoText("Select one ability score to increase by +1:");

        CreateSeparator();

        CreateAbilityButton("Strength", AbilityType.STR);
        CreateAbilityButton("Dexterity", AbilityType.DEX);
        CreateAbilityButton("Constitution", AbilityType.CON);
        CreateAbilityButton("Intelligence", AbilityType.INT);
        CreateAbilityButton("Wisdom", AbilityType.WIS);
        CreateAbilityButton("Charisma", AbilityType.CHA);
    }

    /// <summary>"Strength: 15 (+2) → 16 (+3)": the level raises the character's own score, so that is shown, without a spell or a wild shape that still runs (PHB p.58).</summary>
    internal static string AbilityLabel(CharacterStats stats, string abilityName, AbilityType ability)
    {
        int currentValue = stats.OwnAbilityScore(ability);
        int oldModifier = GetModifier(currentValue);
        int newModifier = GetModifier(currentValue + 1);
        string oldModText = oldModifier >= 0 ? $"+{oldModifier}" : oldModifier.ToString();
        string newModText = newModifier >= 0 ? $"+{newModifier}" : newModifier.ToString();

        return $"{abilityName}: {currentValue} ({oldModText}) → {currentValue + 1} ({newModText})";
    }

    private void CreateAbilityButton(string abilityName, AbilityType ability)
    {
        CreateButton(AbilityLabel(_session.Stats, abilityName, ability), () =>
        {
            Close();
            _abilityAnswer(ability);
        });
    }

    private static int GetModifier(int score)
    {
        return Mathf.FloorToInt((score - 10) / 2f);
    }

    /// <summary>The panels of the other choices: the scene's, or a set built for this window; null without a canvas.</summary>
    internal CharacterCreationManager GetOrCreateCharacterCreationManager()
    {
        if (_characterCreationManager != null)
            return _characterCreationManager;

        _characterCreationManager = FindObjectOfType<CharacterCreationManager>();
        if (_characterCreationManager != null)
            return _characterCreationManager;

        Canvas canvas = FindObjectOfType<Canvas>();
        if (canvas == null)
            return null;

        GameObject managerObj = new GameObject("CharacterCreationManager", typeof(RectTransform));
        managerObj.transform.SetParent(canvas.transform, false);
        _characterCreationManager = managerObj.AddComponent<CharacterCreationManager>();
        return _characterCreationManager;
    }

    private static string GetSpellSummaryText(string className)
    {
        if (className == "Wizard")
            return "Learn wizard spell(s)";
        if (className == "Sorcerer")
            return "Learn sorcerer spell(s)";
        if (className == "Cleric" || className == "Druid" || className == "Adept")
            return "Access higher-level divine spells";
        return "Review spell progression";
    }

    private string GetCharacterName(CharacterController character)
    {
        if (character == null || character.Stats == null || string.IsNullOrWhiteSpace(character.Stats.CharacterName))
            return "Unknown";
        return character.Stats.CharacterName;
    }

    private void BuildUI()
    {
        _panel = new GameObject("LevelUpPanel");
        _panel.transform.SetParent(transform, false);

        RectTransform panelRect = _panel.AddComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;

        Image panelBg = _panel.AddComponent<Image>();
        panelBg.color = new Color(0.12f, 0.09f, 0.18f, 0.95f);

        Debug.Log("[LevelUp] Panel: (0,0) to (1,1) - FULLSCREEN");

        GameObject viewportObj = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(Mask));
        viewportObj.transform.SetParent(_panel.transform, false);

        RectTransform viewportRect = viewportObj.GetComponent<RectTransform>();
        viewportRect.anchorMin = new Vector2(0.06f, 0.06f);
        viewportRect.anchorMax = new Vector2(0.94f, 0.94f);
        viewportRect.offsetMin = Vector2.zero;
        viewportRect.offsetMax = Vector2.zero;

        Image viewportImage = viewportObj.GetComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.15f);

        Mask viewportMask = viewportObj.GetComponent<Mask>();
        viewportMask.showMaskGraphic = false;

        GameObject scrollObj = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollObj.transform.SetParent(_panel.transform, false);

        RectTransform scrollRect = scrollObj.GetComponent<RectTransform>();
        scrollRect.anchorMin = new Vector2(0.04f, 0.04f);
        scrollRect.anchorMax = new Vector2(0.96f, 0.96f);
        scrollRect.offsetMin = Vector2.zero;
        scrollRect.offsetMax = Vector2.zero;

        ScrollRect scroll = scrollObj.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.viewport = viewportRect;

        GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewportObj.transform, false);

        RectTransform contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = Vector2.zero;

        VerticalLayoutGroup contentLayout = content.GetComponent<VerticalLayoutGroup>();
        contentLayout.spacing = 8f;
        contentLayout.padding = new RectOffset(20, 20, 16, 16);
        contentLayout.childAlignment = TextAnchor.UpperCenter;
        contentLayout.childControlWidth = true;
        contentLayout.childControlHeight = false;
        contentLayout.childForceExpandWidth = true;

        ContentSizeFitter contentFitter = content.GetComponent<ContentSizeFitter>();
        contentFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.content = contentRect;
        _contentContainer = content.transform;

        _panel.SetActive(false);
    }

    private void ClearContent()
    {
        if (_contentContainer == null)
            return;

        for (int i = _contentContainer.childCount - 1; i >= 0; i--)
            Destroy(_contentContainer.GetChild(i).gameObject);
    }

    private void CreateTitle(string text)
    {
        CreateText(_contentContainer, "Title", text, 24, FontStyles.Bold, new Color(0.9f, 0.8f, 0.5f), TextAlignmentOptions.Center, 40f);
    }

    private void CreateInfoText(string text, bool bold = false, Color? color = null)
    {
        FontStyles style = bold ? FontStyles.Bold : FontStyles.Normal;
        CreateText(_contentContainer, "Info", text, 15, style, color ?? Color.white, TextAlignmentOptions.Center, 26f);
    }

    private void CreateText(
        Transform parent,
        string objectName,
        string text,
        int fontSize,
        FontStyles style,
        Color color,
        TextAlignmentOptions alignment,
        float preferredHeight)
    {
        GameObject textObj = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        textObj.transform.SetParent(parent, false);

        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 0.5f);
        textRect.anchorMax = new Vector2(1f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.anchoredPosition = Vector2.zero;
        textRect.sizeDelta = new Vector2(0f, preferredHeight);

        TextMeshProUGUI tmp = textObj.GetComponent<TextMeshProUGUI>();
        EnsureTMPFontAsset(tmp);
        tmp.text = text;
        tmp.fontSize = fontSize + 2;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.enableWordWrapping = true;
        tmp.overflowMode = TextOverflowModes.Ellipsis;
        tmp.margin = new Vector4(12f, 4f, 12f, 4f);

        LayoutElement layout = textObj.GetComponent<LayoutElement>();
        layout.preferredHeight = preferredHeight;
        layout.minHeight = preferredHeight;
        layout.flexibleWidth = 1f;

        Debug.Log($"[LevelUpUI] Created text: '{text}' with alignment {tmp.alignment}");
    }

    private void CreateSeparator()
    {
        GameObject sepObj = new GameObject("Separator", typeof(RectTransform));
        sepObj.transform.SetParent(_contentContainer, false);

        RectTransform sepRect = sepObj.GetComponent<RectTransform>();
        sepRect.sizeDelta = new Vector2(0f, 6f);
    }

    private void CreateButton(string label, Action onClick, float height = 40f, Transform parentOverride = null)
    {
        Transform parent = parentOverride != null ? parentOverride : _contentContainer;
        if (parent == null)
            return;

        GameObject btnObj = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnObj.transform.SetParent(parent, false);

        LayoutElement layout = btnObj.GetComponent<LayoutElement>();
        layout.preferredHeight = height;
        layout.minHeight = height;
        layout.flexibleHeight = 0f;

        Image btnBg = btnObj.GetComponent<Image>();
        btnBg.color = new Color(0.16f, 0.37f, 0.71f, 1f);

        Button btn = btnObj.GetComponent<Button>();
        btn.onClick.AddListener(() => onClick());

        GameObject textObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObj.transform.SetParent(btnObj.transform, false);

        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(10f, 5f);
        textRect.offsetMax = new Vector2(-10f, -5f);

        TextMeshProUGUI text = textObj.GetComponent<TextMeshProUGUI>();
        EnsureTMPFontAsset(text);
        text.text = label;
        text.fontSize = 16;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.enableWordWrapping = true;
    }

    private static TMP_FontAsset _cachedTMPFontAsset;

    private static void EnsureTMPFontAsset(TMP_Text text)
    {
        if (text == null || text.font != null)
            return;

        TMP_FontAsset fontAsset = ResolveTMPFontAsset();
        if (fontAsset != null)
            text.font = fontAsset;
    }

    private static TMP_FontAsset ResolveTMPFontAsset()
    {
        if (_cachedTMPFontAsset != null)
            return _cachedTMPFontAsset;

        _cachedTMPFontAsset = TMP_Settings.defaultFontAsset;
        if (_cachedTMPFontAsset != null)
            return _cachedTMPFontAsset;

        _cachedTMPFontAsset = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (_cachedTMPFontAsset != null)
            return _cachedTMPFontAsset;

        Font fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (fallbackFont == null)
            fallbackFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (fallbackFont == null)
            fallbackFont = Font.CreateDynamicFontFromOSFont("Arial", 16);

        if (fallbackFont != null)
            _cachedTMPFontAsset = TMP_FontAsset.CreateFontAsset(fallbackFont);

        return _cachedTMPFontAsset;
    }

#if UNITY_EDITOR
    /// <summary>Tests only (LevelUpGoldenTests): opens the panels of <paramref name="manager"/> instead of those of the manager found in the scene.</summary>
    internal void Harness_UseManager(CharacterCreationManager manager) => _characterCreationManager = manager;

    /// <summary>Tests only (PostFightFlowTests): whose level-up is on the screen, or null.</summary>
    internal CharacterController Harness_Shown => _panel != null && _panel.activeSelf && _currentLevelUp != null ? _currentLevelUp.Character : null;

    /// <summary>
    /// Tests only (PostFightFlowTests): answers the class choice of a character without a pending level, for whom it changes
    /// nothing, as if the level gave nothing else to choose.
    /// </summary>
    internal void Harness_SkipCharacter()
    {
        _session.Data = new LevelUpData { Character = _session.Character };
        AnswerClass(null);
    }
#endif
}
