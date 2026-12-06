using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BetterBindings;

public sealed class SkillInputOptionRow : AdvancedMenuRow, ISubmitHandler, IPointerClickHandler
{
    private Text label = null!;
    private Text value = null!;

    internal void Initialize(Text actionLabel, Image keycap, Text valueLabel)
    {
        label = actionLabel;
        value = valueLabel;
        keycap.enabled = false;
        value.rectTransform.SetParent(transform, false);
        value.rectTransform.anchorMin = Vector2.right;
        value.rectTransform.anchorMax = Vector2.one;
        value.rectTransform.offsetMin = new Vector2(-140f, 0f);
        value.rectTransform.offsetMax = new Vector2(-10f, 0f);
        value.font = label.font;
        value.fontSize = label.fontSize;
        value.color = label.color;
        value.alignment = TextAnchor.MiddleRight;
        value.resizeTextForBestFit = true;
        value.resizeTextMinSize = 18;
        value.resizeTextMaxSize = label.fontSize;
        HookUpAudioPlayer();
        HookUpEventTrigger();
        Refresh();
    }

    internal override void Refresh()
    {
        var option = MenuLocalizer.DirectionalSkillOption;
        label.text = option.label;
        value.text = Plugin.Instance.Bindings.ShortcutOnlySkills ? option.on : option.off;
        label.GetComponent<FixVerticalAlign>()?.AlignText();
    }

    public void OnSubmit(BaseEventData eventData)
    {
        if (!IsInteractable()) return;
        PlaySubmitSound();
        BindingCapture.Cancel();
        var bindings = Plugin.Instance.Bindings;
        bindings.ShortcutOnlySkills = !bindings.ShortcutOnlySkills;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) OnSubmit(eventData);
    }
}
