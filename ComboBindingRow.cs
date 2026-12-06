using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BetterBindings;

public abstract class AdvancedMenuRow : MenuSelectable
{
    internal abstract void Refresh();
}

public sealed class ComboBindingRow : AdvancedMenuRow, ISubmitHandler, IPointerClickHandler, ICancelHandler, IBindingCaptureTarget
{
    private UIButtonSkins skins = null!;

    private System.Func<string> labelProvider = null!;

    private System.Func<BindingSpec> bindingProvider = null!;

    private System.Action<BindingSpec> bindingSetter = null!;

    private Image bindingImage = null!;

    private Text bindingText = null!;

    private Text actionText = null!;

    private Color idleBindingColor;

    private bool initialized;

    private bool listening;

    internal void Initialize(
        UIButtonSkins buttonSkins,
        ComboDefinition comboDefinition,
        Text actionLabel,
        Image image,
        Text text)
    {
        Initialize(
            buttonSkins,
            () => MenuLocalizer.GetAdvancedBindingLabel(comboDefinition),
            () => Plugin.Instance.Bindings.GetCombo(comboDefinition.Id),
            spec => Plugin.Instance.Bindings.SetCombo(comboDefinition.Id, spec),
            actionLabel,
            image,
            text);
    }

    internal void Initialize(
        UIButtonSkins buttonSkins,
        ShortcutRegistration registration,
        Text actionLabel,
        Image image,
        Text text)
    {
        Initialize(
            buttonSkins,
            registration.GetDisplayName,
            () => Plugin.Instance.Bindings.GetExternal(registration.StorageKey),
            spec => Plugin.Instance.Bindings.SetExternal(registration.StorageKey, spec),
            actionLabel,
            image,
            text);
    }

    private void Initialize(
        UIButtonSkins buttonSkins,
        System.Func<string> getLabel,
        System.Func<BindingSpec> getBinding,
        System.Action<BindingSpec> setBinding,
        Text actionLabel,
        Image image,
        Text text)
    {
        skins = buttonSkins;
        labelProvider = getLabel;
        bindingProvider = getBinding;
        bindingSetter = setBinding;
        actionText = actionLabel;
        bindingImage = image;
        bindingText = text;
        idleBindingColor = image.color;
        initialized = true;
        HookUpAudioPlayer();
        HookUpEventTrigger();
        Refresh();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        if (initialized)
        {
            Refresh();
        }
    }

    protected override void OnDisable()
    {
        BindingCapture.Cancel(this);
        base.OnDisable();
    }

    public void OnSubmit(BaseEventData eventData)
    {
        if (!interactable || !initialized)
        {
            return;
        }

        PlaySubmitSound();
        BindingCapture.Begin(this);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Right)
        {
            SetBinding(BindingSpec.None);
            return;
        }

        if (eventData.button == PointerEventData.InputButton.Left)
        {
            OnSubmit(eventData);
        }
    }

    public new void OnCancel(BaseEventData eventData)
    {
        if (!BindingCapture.HandleMenuCancel(this))
        {
            base.OnCancel(eventData);
        }
    }

    public void SetListening(bool value)
    {
        listening = value;
        bindingImage.color = value ? BindingVisual.ListeningColor : idleBindingColor;
        Refresh();
    }

    public void SetBinding(BindingSpec spec)
    {
        bindingSetter(spec);
        Refresh();
    }

    internal override void Refresh()
    {
        if (!initialized)
        {
            return;
        }

        BindingVisual.Apply(
            skins,
            bindingImage,
            bindingText,
            bindingProvider(),
            listening);
        actionText.text = labelProvider();
        actionText.GetComponent<FixVerticalAlign>()?.AlignText();
    }
}
