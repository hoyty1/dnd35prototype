using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The first screen (gameplay loop step 17): "New campaign", "Skirmish" and "Quit". It lies over character creation, which
/// follows the choice. It opens at program start, after a defeat and when a campaign is given up, and is the only door from
/// one way to play to the other. Whoever makes a party without a choice here (the scenario harness) plays the skirmish.
/// While a campaign waits at the encounter list or the screen between fights it also shows the button that ends the
/// campaign, with a question (the owner's decision W15: a practice fight ends the running campaign, after a warning).
/// Everything is put on the scene's one canvas: a canvas of its own could be taken for that one by the screens that look
/// for "the" canvas (EncounterSelectionUI).
/// </summary>
public class StartMenuUI : MonoBehaviour
{
    private GameManager _gm;
    private GameObject _panel;
    private Button _endCampaignButton;

    public bool IsOpen => _panel != null && _panel.activeSelf;

    public void BuildUI(Canvas canvas, GameManager gm)
    {
        _gm = gm;

        _panel = UIFactory.CreatePanel(canvas.transform, "StartMenu", new Color(0.07f, 0.07f, 0.11f, 1f));
        UIFactory.SetRectTransform(_panel.GetComponent<RectTransform>(), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

        AddText("Title", "D&D 3.5 TACTICAL COMBAT", 40, 230f, 60f, new Color(1f, 0.85f, 0.4f));
        AddMenuButton("NewCampaign", "New campaign", 90f, new Color(0.2f, 0.45f, 0.25f), () => Choose(SessionMode.Campaign));
        AddText("NewCampaignHint", "Four heroes of 1st level, from fight to fight.", 16, 42f, 26f, UITheme.TextNormal);
        AddMenuButton("Skirmish", "Skirmish (practice and test fights)", -30f, new Color(0.2f, 0.35f, 0.55f), () => Choose(SessionMode.Skirmish));
        AddText("SkirmishHint", "Single fights of your choice, and the test encounters.", 16, -78f, 26f, UITheme.TextNormal);
        AddMenuButton("Quit", "Quit", -160f, new Color(0.45f, 0.2f, 0.2f), () => _gm.ExitCombatLoopToMenu());
        _panel.SetActive(false);

        _endCampaignButton = UIFactory.CreateButton(canvas.transform, "End campaign", AskToEndCampaign, null, new Color(0.45f, 0.2f, 0.2f), "EndCampaign", null, 16);
        UIFactory.SetRectTransform(_endCampaignButton.GetComponent<RectTransform>(), Vector2.one, Vector2.one, Vector2.one, new Vector2(-24f, -20f), new Vector2(170f, 38f));
        _endCampaignButton.image.color = Color.white;
        _endCampaignButton.gameObject.SetActive(false);
    }

    /// <summary>Opens the menu over everything else on the canvas.</summary>
    public void Show()
    {
        if (_panel == null)
            return;
        _panel.SetActive(true);
        _panel.transform.SetAsLastSibling();
    }

    public void Close()
    {
        if (_panel != null)
            _panel.SetActive(false);
    }

    /// <summary>The mode is set and its session begins; the creation screen under the menu makes the party, of the session's level.</summary>
    private void Choose(SessionMode mode)
    {
        _gm.BeginSession(mode);
        if (_gm.CharacterCreationUI != null)
            _gm.CharacterCreationUI.MakeEmptyRecords();
        Close();
    }

    private void Update() => RefreshEndCampaignButton();

    /// <summary>The button is there while a campaign waits between fights, and never in the skirmish.</summary>
    internal void RefreshEndCampaignButton()
    {
        if (_endCampaignButton == null || _gm == null)
            return;
        bool offer = _gm.CanGiveUpCampaign;
        if (_endCampaignButton.gameObject.activeSelf == offer)
            return;
        _endCampaignButton.gameObject.SetActive(offer);
        if (offer)
            _endCampaignButton.transform.SetAsLastSibling();
    }

    /// <summary>
    /// For a screen that has just put itself on top while the button may be shown already. Not for every frame: the button
    /// would lie over the question it asks.
    /// </summary>
    internal void RaiseEndCampaignButton()
    {
        RefreshEndCampaignButton();
        if (_endCampaignButton != null)
            _endCampaignButton.transform.SetAsLastSibling();
    }

    private void AskToEndCampaign()
    {
        if (_gm.CombatUI == null)
            return;
        _gm.CombatUI.ShowConfirmationDialog(
            "End this campaign?",
            "The party, its gold and its stash are lost for good.\nThe start menu opens, with the practice fights and a new campaign.",
            "End campaign", "Keep playing",
            _gm.GiveUpCampaign, null);
    }

    private void AddMenuButton(string name, string label, float y, Color color, UnityEngine.Events.UnityAction onClick)
    {
        Button button = UIFactory.CreateButton(_panel.transform, label, onClick, null, color, name, null, 22);
        button.image.color = Color.white; // the button's own tint gives the color
        Place(button, y, new Vector2(460f, 60f));
    }

    private void AddText(string name, string text, int size, float y, float height, Color color)
        => Place(UIFactory.CreateLabel(_panel.transform, text, size, TextAnchor.MiddleCenter, color, name), y, new Vector2(900f, height));

    private static void Place(Component element, float y, Vector2 size)
    {
        var center = new Vector2(0.5f, 0.5f);
        UIFactory.SetRectTransform(element.GetComponent<RectTransform>(), center, center, center, new Vector2(0f, y), size);
    }
}
