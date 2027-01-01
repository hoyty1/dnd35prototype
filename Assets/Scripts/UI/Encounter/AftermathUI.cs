using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The window of the minute after a fight (gameplay loop step 31): who needs help, a button for each thing a member who is on his feet can do
/// for him in this round, "Next round" and "Help until everyone is stable". It decides nothing and holds no rule: the choices
/// are UiAftermathDecider's, the action is AftermathRound.Act.
/// </summary>
public sealed class AftermathUI : MonoBehaviour
{
    private Text _title, _need, _message;
    private RectTransform _list;
    private readonly List<GameObject> _rows = new List<GameObject>();

    private AftermathRound _round;
    private Action _done, _leaveToThem;

    public bool IsOpen => _round != null && gameObject.activeSelf;

    /// <summary>Shows <paramref name="round"/>. One of the two actions is called once, when the player goes on.</summary>
    public void Open(AftermathRound round, Action done, Action leaveToThem)
    {
        if (_title == null)
            Build();
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        _round = round;
        _done = done;
        _leaveToThem = leaveToThem;
        _message.text = "";
        Show();
    }

    private void Show()
    {
        _title.text = $"AFTER THE FIGHT: round {_round.Number} of the minute";
        _need.text = string.Join("\n", _round.InNeed.Select(Describe));
        foreach (GameObject row in _rows)
        {
            row.SetActive(false); // Destroy waits for the frame's end
            Destroy(row);
        }
        _rows.Clear();
        foreach ((string label, Func<ActionContext> action) in UiAftermathDecider.Choices(_round))
            AddRow(label, action);
    }

    private static string Describe(CharacterController c)
    {
        string state = c.CurrentHPState == HPState.Dying ? "is dying" : RecoveryRules.NeedsFirstAid(c) ? "is stable, but nobody has tended him" : "";
        string bleeds = BleedingRules.IsBleeding(c) ? "bleeds" : "";
        return $"{c.Stats.CharacterName} {string.Join(" and ", new[] { state, bleeds }.Where(s => s.Length > 0))} ({c.Stats.CurrentHP} hp)";
    }

    private void Choose(Func<ActionContext> action)
    {
        _message.text = _round.Act(action()) ?? "";
        if (_round.InNeed.Count == 0 || _round.Free.Count == 0)
            GoOn(_done);
        else
            Show();
    }

    /// <summary>Shut first: the next round may open the window again.</summary>
    private void GoOn(Action way)
    {
        _round = null;
        _done = _leaveToThem = null;
        gameObject.SetActive(false);
        way();
    }

    // ── Building ────────────────────────────────────────────────────────

    private void Build()
    {
        GameObject box = UIFactory.CreatePanel(transform, "AftermathBox", new Color(0.08f, 0.09f, 0.14f, 0.97f));
        Place(box, 0.25f, 0.15f, 0.75f, 0.85f);
        _title = AddText(box, "AftermathTitle", 26, TextAnchor.MiddleCenter, new Color(0.97f, 0.87f, 0.45f), 0.03f, 0.9f, 0.97f, 0.99f);
        _need = AddText(box, "AftermathNeed", 18, TextAnchor.UpperLeft, UITheme.TextNormal, 0.05f, 0.72f, 0.95f, 0.9f);
        _message = AddText(box, "AftermathMessage", 16, TextAnchor.MiddleLeft, new Color(0.95f, 0.6f, 0.5f), 0.05f, 0.12f, 0.95f, 0.18f);

        ScrollRect scroll = UIFactory.CreateScrollPanel(box.transform, "AftermathChoices");
        Place(scroll.gameObject, 0.05f, 0.19f, 0.95f, 0.71f);
        scroll.viewport.GetComponent<Image>().color = Color.white; // a transparent mask hides what it should show
        _list = scroll.content;
        _list.sizeDelta = _list.anchoredPosition = Vector2.zero;
        UIFactory.AddVerticalLayout(_list.gameObject);
        VerticalLayoutGroup layout = _list.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 6f;
        layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        ContentSizeFitter fitter = _list.GetComponent<ContentSizeFitter>();
        if (fitter == null)
            fitter = _list.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        AddButton(box, "AftermathNext", "Next round", () => GoOn(_done), new Color(0.23f, 0.38f, 0.63f), 0.05f, 0.4f);
        AddButton(box, "AftermathLeave", "Help until everyone is stable", () => GoOn(_leaveToThem), new Color(0.19f, 0.58f, 0.27f), 0.43f, 0.95f);
    }

    private void AddRow(string label, Func<ActionContext> action)
    {
        Button button = UIFactory.CreateButton(_list, label, () => Choose(action), null, new Color(0.23f, 0.38f, 0.63f), "AftermathChoice", null, 17);
        button.image.color = Color.white; // the button's own tint gives the color
        LayoutElement size = button.gameObject.AddComponent<LayoutElement>();
        size.minHeight = size.preferredHeight = 38f;
        _rows.Add(button.gameObject);
    }

    private static void AddButton(GameObject box, string name, string label, UnityEngine.Events.UnityAction onClick, Color color, float left, float right)
    {
        Button button = UIFactory.CreateButton(box.transform, label, onClick, null, color, name, null, 18);
        button.image.color = Color.white;
        Place(button.gameObject, left, 0.03f, right, 0.11f);
    }

    private static Text AddText(GameObject box, string name, int size, TextAnchor anchor, Color color, float left, float bottom, float right, float top)
    {
        Text text = UIFactory.CreateLabel(box.transform, "", size, anchor, color, name);
        Place(text.gameObject, left, bottom, right, top);
        return text;
    }

    private static void Place(GameObject element, float left, float bottom, float right, float top)
        => UIFactory.SetRectTransform(element.GetComponent<RectTransform>(), new Vector2(left, bottom), new Vector2(right, top), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
}
