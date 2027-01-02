using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>When a campaign's screen between fights is open: the morning, the time between two fights of a day, the day off.</summary>
public enum CampKind { Morning, Break, DayOff }

/// <summary>What the screen between fights is about. It has no part of the encounter to come but what the party knows of it.</summary>
public sealed class CampContext
{
    public CampKind Kind;
    /// <summary>The time of the campaign's clock at which the next fight begins at the latest.</summary>
    public long EndsAt;
    /// <summary>What the party has learned about the next fight (HeldEncounter.Known).</summary>
    public PartyIntel NextFight;
    /// <summary>The next fight is this one, from 1, of that many on its day.</summary>
    public int FightNumber, FightsToday;

    private readonly CampaignClock _clock;

    public CampContext(CampaignClock clock) => _clock = clock;

    /// <summary>Rounds until <see cref="EndsAt"/>: read off the clock, never counted down.</summary>
    public long TimeLeft => Math.Max(0, EndsAt - _clock.Now);

    /// <summary>Why something that takes <paramref name="rounds"/> cannot be done any more, or null: an entry's refusal asks it.</summary>
    public string RefusalForTime(long rounds) => rounds <= TimeLeft ? null : $"Takes {Words(rounds)}, and there is {Words(TimeLeft)} left.";

    public string ClockLine => $"Day {_clock.Day}, {_clock.HourOfDay}:{_clock.MinuteOfHour:00}   |   Time left: {Words(TimeLeft)}";

    public string NextFightLine
    {
        get
        {
            string which = FightsToday > 0 ? $" (fight {FightNumber} of {FightsToday})" : "";
            bool known = NextFight != null && NextFight.Facts.Count > 0;
            return $"The next fight{which}: " + (known ? string.Join("; ", NextFight.Facts) : "Nothing is known.");
        }
    }

    /// <summary>"1 h 36 min", in whole minutes; "less than a minute" and "no time" below one.</summary>
    public static string Words(long rounds)
    {
        if (rounds <= 0)
            return "no time";
        long hours = rounds / SpellDurationRules.RoundsPerHour, minutes = rounds % SpellDurationRules.RoundsPerHour / SpellDurationRules.RoundsPerMinute;
        if (hours == 0 && minutes == 0)
            return "less than a minute";
        return string.Join(" ", new[] { hours > 0 ? hours + " h" : null, minutes > 0 ? minutes + " min" : null }.Where(s => s != null));
    }
}

/// <summary>One thing the player can do between fights, a button of <see cref="CampUI"/>.</summary>
public interface ICampEntry
{
    string Id { get; }
    string Label(CampContext c);
    /// <summary>Why it cannot be done now, shown on its button; null: it can.</summary>
    string Refusal(CampContext c);
    /// <summary>Opens it. <paramref name="back"/> is to be called when it is over: it shows the screen again, with everything read anew.</summary>
    void Open(CampContext c, Action back);
}

/// <summary>
/// The screen between the fights of a campaign (gameplay loop steps 23 and 32): the time and what is left of it, the next fight as far
/// as it is known, the party's cards, the log, a list of <see cref="ICampEntry"/> and one fixed button that goes on. A second one,
/// "Wait", offers the three lengths of <see cref="CampaignLoop.Waits"/> in a break and waits to the last minute of a morning. An
/// entry may put rows to choose from in the place of the list (<see cref="OpenPicker"/>). It has no rule and decides nothing:
/// GameManager.OpenCamp and CampPicker give it all it shows. The skirmish keeps PreCombatHubUI.
/// </summary>
public sealed class CampUI : MonoBehaviour
{
    private GameObject _root;
    private Text _title, _clock, _nextFight, _party, _log, _goOnText, _pickTitle, _message, _askText, _askYesText;
    private ScrollRect _logScroll;
    private Button _wait;
    private readonly List<Button> _waits = new List<Button>();
    private Transform _list, _pickList;
    private GameObject _picker, _ask;
    private Action _askYes;

    private CampContext _context;
    private readonly List<(ICampEntry Entry, Button Button, Text Text)> _rows = new List<(ICampEntry Entry, Button Button, Text Text)>();
    private Func<string> _partyText, _logText;
    private Action _goOn;
    private Action<long, Action> _letPass;

    /// <summary>The lists of rows that are open, the last one shown, each read anew whenever it is.</summary>
    private readonly List<(string Title, Func<List<CampPick>> Rows)> _levels = new List<(string Title, Func<List<CampPick>> Rows)>();
    private readonly List<GameObject> _pickRows = new List<GameObject>();

    /// <summary>Shown now; not while a window opened from it covers it.</summary>
    public bool IsOpen => _root != null && _root.activeSelf;

    /// <summary>Opens the screen as the topmost child of <paramref name="parent"/>, which it fills.</summary>
    /// <param name="letPass">Lets that many rounds pass, perhaps after a question, and then calls its second argument; not needed on the day off.</param>
    public void Open(Transform parent, CampContext context, IEnumerable<ICampEntry> entries, Func<string> partyText, Action goOn, Action<long, Action> letPass = null, Func<string> logText = null)
    {
        if (_root == null)
            Build(parent);
        _root.transform.SetParent(parent, false);
        _root.transform.SetAsLastSibling();
        _root.SetActive(true); // a button made on a hidden panel has no image yet
        _list.gameObject.SetActive(true); // the player may have gone on from a picker

        _context = context;
        _partyText = partyText;
        _logText = logText;
        _goOn = goOn;
        _letPass = letPass;
        _levels.Clear();
        _message.text = "";
        foreach ((ICampEntry Entry, Button Button, Text Text) row in _rows)
        {
            row.Button.gameObject.SetActive(false); // Destroy waits for the frame's end
            Destroy(row.Button.gameObject);
        }
        _rows.Clear();
        foreach (ICampEntry entry in entries)
            AddRow(entry);
        Show();
    }

    /// <summary>Shows the screen, again too, with everything read anew. It stays in its layer: what lay over it is shut by now.</summary>
    public void Show()
    {
        if (_context == null)
            return;
        _root.SetActive(true);
        _title.text = _context.Kind switch { CampKind.Morning => "MORNING", CampKind.Break => "BETWEEN TWO FIGHTS", _ => "DAY OFF" };
        _clock.text = _context.ClockLine;
        _nextFight.text = _context.NextFightLine;
        _party.text = _partyText();
        _log.text = _logText?.Invoke() ?? "";
        foreach ((ICampEntry Entry, Button Button, Text Text) row in _rows)
        {
            string refusal = row.Entry.Refusal(_context);
            row.Button.interactable = refusal == null;
            row.Text.text = row.Entry.Label(_context) + (refusal == null ? "" : $"\n<size=14>{refusal}</size>");
        }
        _goOnText.text = _context.Kind == CampKind.DayOff ? "Rest until the next fight day" : "To the fight";
        _wait.gameObject.SetActive(_context.Kind != CampKind.DayOff);
        _wait.interactable = CampaignLoop.Waits(_context.TimeLeft).Any(CanWait);
        ShowWaits(false);
        ShowPicker();
        _ask.SetActive(false);
        Canvas.ForceUpdateCanvases(); // the log has its height only then
        _logScroll.verticalNormalizedPosition = 0f;
    }

    /// <summary>
    /// Asks over the screen: <paramref name="yes"/> follows its button, "Not yet" only shuts the question. It has room for a long list,
    /// which the dialog of the fight's windows has not.
    /// </summary>
    public void Ask(string text, string yesLabel, Action yes)
    {
        _askText.text = text;
        _askYesText.text = yesLabel;
        _askYes = yes;
        _ask.SetActive(true);
        _ask.transform.SetAsLastSibling();
    }

    private void AnswerYes()
    {
        _ask.SetActive(false);
        _askYes();
    }

    // ── The picker ──────────────────────────────────────────────────────

    /// <summary>Puts <paramref name="rows"/> in the place of the entries: each leads on to others or is an action, and "Back" leads back.</summary>
    public void OpenPicker(string title, Func<List<CampPick>> rows)
    {
        _levels.Clear();
        _levels.Add((title, rows));
        _message.text = "";
        Show();
    }

    private void ShowPicker()
    {
        bool open = _levels.Count > 0;
        _picker.SetActive(open);
        _list.gameObject.SetActive(!open);
        foreach (GameObject row in _pickRows)
        {
            row.SetActive(false); // Destroy waits for the frame's end
            Destroy(row);
        }
        _pickRows.Clear();
        if (!open)
            return;
        _pickTitle.text = string.Join(" > ", _levels.Select(l => l.Title));
        List<CampPick> rows = _levels[_levels.Count - 1].Rows();
        foreach (CampPick pick in rows)
        {
            string second = pick.Refusal ?? pick.Note;
            Button button = UIFactory.CreateButton(_pickList, pick.Label + (second == null ? "" : $"\n<size=13>{second}</size>"), () => Pick(pick), null,
                new Color(0.23f, 0.38f, 0.63f), "CampPick", null, 17);
            button.image.color = Color.white; // the button's own tint gives the color
            button.interactable = pick.Refusal == null;
            LayoutElement size = button.gameObject.AddComponent<LayoutElement>();
            size.minHeight = size.preferredHeight = second == null ? 38f : 48f;
            _pickRows.Add(button.gameObject);
        }
        if (rows.Count == 0 && _message.text.Length == 0)
            _message.text = "There is nothing to choose here.";
    }

    private void Pick(CampPick pick)
    {
        _message.text = "";
        if (pick.Next != null)
        {
            _levels.Add((pick.Title ?? pick.Label, pick.Next));
            Show();
            return;
        }
        OutOfFightAction done = pick.Do();
        if (done == null)
        {
            _levels.RemoveRange(1, _levels.Count - 1); // only a plan, for somebody else may join in
            Show();
            return;
        }
        string took = done.RoundsTaken > 0 ? "It took " + PartyCards.Time(done.RoundsTaken) + "." : "It took no time.";
        _message.text = done.Refusal == null ? took : done.RoundsTaken > 0 ? done.Refusal + " " + took : done.Refusal;
        while (_levels.Count > 2)
            _levels.RemoveAt(_levels.Count - 1); // the same one may act again
        Show();
    }

    private void PickBack()
    {
        _message.text = "";
        _levels.RemoveAt(_levels.Count - 1);
        Show();
    }

    public void Hide()
    {
        if (_root != null)
            _root.SetActive(false);
    }

    public void Close()
    {
        Hide();
        _context = null;
        _goOn = null;
        _letPass = null;
        _levels.Clear();
        _askYes = null;
    }

    private bool CanWait((string Label, long Rounds) wait) => CampaignLoop.CanWait(wait.Rounds, _context.TimeLeft);

    private void ShowWaits(bool shown)
    {
        IReadOnlyList<(string Label, long Rounds)> waits = CampaignLoop.Waits(_context.TimeLeft);
        for (int i = 0; i < _waits.Count; i++)
        {
            _waits[i].gameObject.SetActive(shown);
            _waits[i].interactable = CanWait(waits[i]);
        }
    }

    private void Wait(int choice)
    {
        _message.text = "";
        _letPass(CampaignLoop.Waits(_context.TimeLeft)[choice].Rounds, Show);
    }

    /// <summary>A break offers its lengths, a morning waits to its last minute at once.</summary>
    private void PressWait()
    {
        if (_context.Kind == CampKind.Morning)
            Wait(_waits.Count - 1);
        else
            ShowWaits(!_waits[0].gameObject.activeSelf);
    }

    private void Build(Transform parent)
    {
        _root = UIFactory.CreatePanel(parent, "CampRoot", new Color(0.08f, 0.09f, 0.14f, 1f));
        Place(_root, 0f, 0f, 1f, 1f);
        _title = AddText("CampTitle", 40, TextAnchor.MiddleCenter, new Color(0.97f, 0.87f, 0.45f), 0.2f, 0.91f, 0.8f, 0.98f);
        _clock = AddText("CampClock", 22, TextAnchor.MiddleCenter, UITheme.TextNormal, 0.1f, 0.86f, 0.9f, 0.91f);
        _nextFight = AddText("CampNextFight", 20, TextAnchor.MiddleCenter, new Color(0.8f, 0.87f, 1f), 0.1f, 0.8f, 0.9f, 0.86f);

        ScrollRect party = AddScroll(_root.transform, "CampPartyBox", 0.03f, 0.37f, 0.5f, 0.79f);
        _party = FillWithText(party, "CampParty", 17);
        _logScroll = AddScroll(_root.transform, "CampLogBox", 0.03f, 0.14f, 0.5f, 0.35f);
        _log = FillWithText(_logScroll, "CampLog", 15);

        var list = new GameObject("CampEntries", typeof(RectTransform), typeof(VerticalLayoutGroup));
        list.transform.SetParent(_root.transform, false);
        Place(list, 0.53f, 0.18f, 0.97f, 0.79f);
        Stack(list.GetComponent<VerticalLayoutGroup>(), 10f);
        _list = list.transform;

        _picker = UIFactory.CreatePanel(_root.transform, "CampPicker", new Color(0.06f, 0.08f, 0.14f, 0.85f));
        Place(_picker, 0.53f, 0.18f, 0.97f, 0.79f);
        _pickTitle = UIFactory.CreateLabel(_picker.transform, "", 18, TextAnchor.MiddleLeft, new Color(0.97f, 0.87f, 0.45f), "CampPickTitle");
        Place(_pickTitle.gameObject, 0.17f, 0.9f, 0.98f, 1f);
        _pickTitle.resizeTextForBestFit = true;
        _pickTitle.resizeTextMinSize = 10;
        _pickTitle.resizeTextMaxSize = 18;
        Button back = UIFactory.CreateButton(_picker.transform, "Back", PickBack, null, new Color(0.35f, 0.35f, 0.42f), "CampPickBack", null, 17);
        back.image.color = Color.white;
        Place(back.gameObject, 0.02f, 0.915f, 0.15f, 0.985f);
        ScrollRect picks = AddScroll(_picker.transform, "CampPicks", 0.02f, 0.02f, 0.98f, 0.89f);
        Stack(picks.content.gameObject.AddComponent<VerticalLayoutGroup>(), 5f);
        _pickList = picks.content;
        _message = AddText("CampMessage", 17, TextAnchor.MiddleLeft, new Color(1f, 0.75f, 0.45f), 0.53f, 0.125f, 0.97f, 0.175f);

        Button goOn = AddButton("CampGoOn", "", () => _goOn?.Invoke(), new Color(0.19f, 0.58f, 0.27f), 22, 0.35f, 0.65f);
        _goOnText = goOn.GetComponentInChildren<Text>();
        _wait = AddButton("CampWait", "Wait", PressWait, new Color(0.23f, 0.38f, 0.63f), 20, 0.67f, 0.75f);
        _waits.Clear();
        foreach ((string label, long _) in CampaignLoop.Waits(0))
        {
            int choice = _waits.Count;
            float left = 0.76f + 0.07f * choice;
            _waits.Add(AddButton("CampWait" + choice, label, () => Wait(choice), new Color(0.23f, 0.38f, 0.63f), 15, left, left + 0.065f));
        }

        _ask = UIFactory.CreatePanel(_root.transform, "CampAsk", new Color(0f, 0f, 0f, 0.72f));
        Place(_ask, 0f, 0f, 1f, 1f);
        GameObject box = UIFactory.CreatePanel(_ask.transform, "CampAskBox", new Color(0.15f, 0.14f, 0.2f, 1f));
        Place(box, 0.3f, 0.25f, 0.7f, 0.75f);
        _askText = FillWithText(AddScroll(box.transform, "CampAskScroll", 0.04f, 0.2f, 0.96f, 0.96f), "CampAskText", 18);
        Button yes = UIFactory.CreateButton(box.transform, "", AnswerYes, null, new Color(0.19f, 0.58f, 0.27f), "CampAskYes", null, 18);
        Button no = UIFactory.CreateButton(box.transform, "Not yet", () => _ask.SetActive(false), null, new Color(0.45f, 0.25f, 0.25f), "CampAskNo", null, 18);
        yes.image.color = no.image.color = Color.white;
        _askYesText = yes.GetComponentInChildren<Text>();
        Place(yes.gameObject, 0.1f, 0.05f, 0.45f, 0.16f);
        Place(no.gameObject, 0.55f, 0.05f, 0.9f, 0.16f);
    }

    private static void Stack(VerticalLayoutGroup layout, float spacing)
    {
        layout.spacing = spacing;
        layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
    }

    /// <summary>A box that scrolls up and down, as high inside as what it holds.</summary>
    private static ScrollRect AddScroll(Transform parent, string name, float left, float bottom, float right, float top)
    {
        ScrollRect scroll = UIFactory.CreateScrollPanel(parent, name);
        Place(scroll.gameObject, left, bottom, right, top);
        scroll.GetComponent<Image>().color = new Color(0.06f, 0.08f, 0.14f, 0.85f);
        scroll.scrollSensitivity = 30f;
        scroll.viewport.GetComponent<Image>().color = Color.white; // a transparent mask hides what it should show
        scroll.content.sizeDelta = scroll.content.anchoredPosition = Vector2.zero;
        scroll.content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return scroll;
    }

    private static Text FillWithText(ScrollRect scroll, string name, int size)
    {
        VerticalLayoutGroup layout = scroll.content.gameObject.AddComponent<VerticalLayoutGroup>();
        Stack(layout, 0f);
        layout.padding = new RectOffset(12, 12, 8, 8);
        Text text = UIFactory.CreateLabel(scroll.content, "", size, TextAnchor.UpperLeft, UITheme.TextNormal, name);
        text.supportRichText = true;
        return text;
    }

    /// <summary>A button in the row at the bottom.</summary>
    private Button AddButton(string name, string label, UnityEngine.Events.UnityAction onClick, Color color, int size, float left, float right)
    {
        Button button = UIFactory.CreateButton(_root.transform, label, onClick, null, color, name, null, size);
        button.image.color = Color.white; // the button's own tint gives the color
        Place(button.gameObject, left, 0.05f, right, 0.12f);
        return button;
    }

    private void AddRow(ICampEntry entry)
    {
        Button button = UIFactory.CreateButton(_list, "", () => entry.Open(_context, Show), null, new Color(0.23f, 0.38f, 0.63f), "Camp_" + entry.Id, null, 20);
        button.image.color = Color.white;
        LayoutElement size = button.gameObject.AddComponent<LayoutElement>();
        size.minHeight = 36f; // a long list may squeeze the rows
        size.preferredHeight = 64f;
        _rows.Add((entry, button, button.GetComponentInChildren<Text>()));
    }

    private Text AddText(string name, int size, TextAnchor anchor, Color color, float left, float bottom, float right, float top)
    {
        Text text = UIFactory.CreateLabel(_root.transform, "", size, anchor, color, name);
        Place(text.gameObject, left, bottom, right, top);
        return text;
    }

#if UNITY_EDITOR
    /// <summary>For a test's own screen: it lies under the canvas and does not go with this component's object.</summary>
    internal void Harness_DestroyScreen() => DestroyImmediate(_root);
#endif

    /// <summary>Fills that part of its parent.</summary>
    private static void Place(GameObject element, float left, float bottom, float right, float top)
        => UIFactory.SetRectTransform(element.GetComponent<RectTransform>(), new Vector2(left, bottom), new Vector2(right, top), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
}
