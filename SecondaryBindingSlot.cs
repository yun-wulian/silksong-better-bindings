using GlobalEnums;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BetterBindings;

public sealed class SecondaryBindingSlot : Selectable, ISubmitHandler, IPointerClickHandler, ICancelHandler, IBindingCaptureTarget
{
    private UIButtonSkins skins = null!;

    private Image bindingImage = null!;

    private Text bindingText = null!;

    private HeroActionButton actionButton;

    private ColorBlock idleColors;

    private bool initialized;

    private bool listening;

    internal void Initialize(
        UIButtonSkins buttonSkins,
        HeroActionButton targetAction,
        Image image,
        Text text)
    {
        skins = buttonSkins;
        actionButton = targetAction;
        bindingImage = image;
        bindingText = text;
        initialized = true;

        targetGraphic = image;
        transition = Transition.ColorTint;
        colors = new ColorBlock
        {
            normalColor = Color.white,
            highlightedColor = new Color(1f, 0.9f, 0.65f, 1f),
            pressedColor = new Color(1f, 0.75f, 0.35f, 1f),
            selectedColor = new Color(1f, 0.9f, 0.65f, 1f),
            disabledColor = new Color(1f, 1f, 1f, 0.5f),
            colorMultiplier = 1f,
            fadeDuration = 0.08f,
        };
        idleColors = colors;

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
        if (interactable && initialized)
        {
            BindingCapture.Begin(this);
        }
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

    public void OnCancel(BaseEventData eventData)
    {
        if (listening)
        {
            BindingCapture.Cancel(this);
        }
        else
        {
            UIManager.instance?.UIGoBack();
        }
    }

    public void SetListening(bool value)
    {
        listening = value;
        colors = value ? BindingVisual.GetListeningColors(idleColors) : idleColors;
        Refresh();
    }

    public void SetBinding(BindingSpec spec)
    {
        Plugin.Instance.Bindings.SetSecondary(actionButton, spec);
        Refresh();
    }

    internal void Refresh()
    {
        if (!initialized)
        {
            return;
        }

        BindingVisual.Apply(
            skins,
            bindingImage,
            bindingText,
            Plugin.Instance.Bindings.GetSecondary(actionButton),
            listening);
    }
}
