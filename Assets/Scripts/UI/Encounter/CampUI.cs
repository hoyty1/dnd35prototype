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
/// The screen between the fights of a campaign (gameplay loop step 23): the time and what is left of it, the next fight as far
/// as it is known, the party, a list of <see cref="ICampEntry"/> and one fixed button that goes on. In a break a second one,
/// "Wait", offers the three lengths of <see cref="CampaignLoop.Waits"/>. It has no rule and decides nothing:
/// GameManager.OpenCamp gives it all it shows. The skirmish keeps PreCombatHubUI.
/// </summary>
public sealed class CampUI : MonoBehaviour
{
    private GameObject _root;
    private Text _title, _clock, _nextFight, _party, _goOnText;
    private Button _wait;
    private readonly List<Button> _waits = new List<Button>();
    private Transform _list;

    private CampContext _context;
    private readonly List<(ICampEntry Entry, Button Button, Text Text)> _rows = new List<(ICampEntry Entry, Button Button, Text Text)>();
    private Func<string> _partyText;
    private Action _goOn;
    private Action<long> _letPass;

    /// <summary>Shown now; not while a window opened from it covers it.</summary>
    public bool IsOpen => _root != null && _root.activeSelf;

    /// <summary>Opens the screen as the topmost child of <paramref name="parent"/>, which it fills.</summary>
    /// <param name="letPass">Lets that many rounds pass; needed for a break only.</param>
    public void Open(Transform parent, CampContext context, IEnumerable<ICampEntry> entries, Func<string> partyText, Action goOn, Action<long> letPass = null)
    {
        if (_root == null)
            Build(parent);
        _root.transform.SetParent(parent, false);
        _root.transform.SetAsLastSibling();
        _root.SetActive(true); // a button made on a hidden panel has no image yet

        _context = context;
        _partyText = partyText;
        _goOn = goOn;
        _letPass = letPass;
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
        _title.text = _context.Kind switch { CampKind.Morning => "MORNING", CampKind.Break => "BETWEEN TWO FIGHTS", _ => "DAY OFF" };
        _clock.text = _context.ClockLine;
        _nextFight.text = _context.NextFightLine;
        _party.text = _partyText();
        foreach ((ICampEntry Entry, Button Button, Text Text) row in _rows)
        {
            string refusal = row.Entry.Refusal(_context);
            row.Button.interactable = refusal == null;
            row.Text.text = row.Entry.Label(_context) + (refusal == null ? "" : $"\n<size=14>{refusal}</size>");
        }
        _goOnText.text = _context.Kind switch { CampKind.Morning => "Go on", CampKind.Break => "To the fight", _ => "Rest until the next fight day" };
        _wait.gameObject.SetActive(_context.Kind == CampKind.Break);
        _wait.interactable = CampaignLoop.Waits(_context.TimeLeft).Any(CanWait);
        ShowWaits(false);
        _root.SetActive(true);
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
        _letPass(CampaignLoop.Waits(_context.TimeLeft)[choice].Rounds);
        Show();
    }

    private void Build(Transform parent)
    {
        _root = UIFactory.CreatePanel(parent, "CampRoot", new Color(0.08f, 0.09f, 0.14f, 1f));
        Place(_root, 0f, 0f, 1f, 1f);
        _title = AddText("CampTitle", 40, TextAnchor.MiddleCenter, new Color(0.97f, 0.87f, 0.45f), 0.2f, 0.91f, 0.8f, 0.98f);
        _clock = AddText("CampClock", 22, TextAnchor.MiddleCenter, UITheme.TextNormal, 0.1f, 0.86f, 0.9f, 0.91f);
        _nextFight = AddText("CampNextFight", 20, TextAnchor.MiddleCenter, new Color(0.8f, 0.87f, 1f), 0.1f, 0.8f, 0.9f, 0.86f);

        GameObject box = UIFactory.CreatePanel(_root.transform, "CampPartyBox", new Color(0.06f, 0.08f, 0.14f, 0.85f));
        Place(box, 0.05f, 0.16f, 0.47f, 0.78f);
        _party = AddText("CampParty", 20, TextAnchor.UpperLeft, UITheme.TextNormal, 0.07f, 0.18f, 0.45f, 0.76f);
        _party.resizeTextForBestFit = true;
        _party.resizeTextMinSize = 10;
        _party.resizeTextMaxSize = 20;

        var list = new GameObject("CampEntries", typeof(RectTransform), typeof(VerticalLayoutGroup));
        list.transform.SetParent(_root.transform, false);
        Place(list, 0.53f, 0.16f, 0.95f, 0.78f);
        VerticalLayoutGroup layout = list.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        _list = list.transform;

        Button goOn = AddButton("CampGoOn", "", () => _goOn?.Invoke(), new Color(0.19f, 0.58f, 0.27f), 22, 0.35f, 0.65f);
        _goOnText = goOn.GetComponentInChildren<Text>();
        _wait = AddButton("CampWait", "Wait", () => ShowWaits(!_waits[0].gameObject.activeSelf), new Color(0.23f, 0.38f, 0.63f), 20, 0.67f, 0.75f);
        _waits.Clear();
        foreach ((string label, long _) in CampaignLoop.Waits(0))
        {
            int choice = _waits.Count;
            float left = 0.76f + 0.07f * choice;
            _waits.Add(AddButton("CampWait" + choice, label, () => Wait(choice), new Color(0.23f, 0.38f, 0.63f), 15, left, left + 0.065f));
        }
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
