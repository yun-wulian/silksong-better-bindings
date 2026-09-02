using System;
using System.Reflection;
using GlobalEnums;
using HarmonyLib;
using InControl;
using UnityEngine;
using UnityEngine.UI;

namespace BetterBindings;

internal static class BindingVisual
{
    private static readonly MethodInfo GetButtonSkinForName =
        AccessTools.Method(typeof(UIButtonSkins), "GetButtonSkinFor", new[] { typeof(string) }) ??
        throw new MissingMethodException(typeof(UIButtonSkins).FullName, "GetButtonSkinFor(string)");

    internal static void Apply(
        UIButtonSkins skins,
        Image image,
        Text text,
        BindingSpec spec,
        bool listening)
    {
        ButtonSkin skin;
        if (listening || spec.IsNone)
        {
            skin = new ButtonSkin(skins.squareKey, "...", ButtonSkinType.SQUARE);
        }
        else
        {
            skin = (ButtonSkin)GetButtonSkinForName.Invoke(skins, new object[] { spec.ButtonName });
            ApplyOverrides(skins, spec, skin);
        }

        image.sprite = skin.sprite != null ? skin.sprite : skins.blankKey;
        text.text = skin.symbol;

        switch (skin.skinType)
        {
            case ButtonSkinType.SQUARE:
                text.fontSize = 46;
                text.alignment = TextAnchor.MiddleCenter;
                text.rectTransform.anchoredPosition = new Vector2(32f, text.rectTransform.anchoredPosition.y);
                text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 65f);
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 20;
                text.resizeTextMaxSize = 46;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                break;
            case ButtonSkinType.WIDE:
                text.fontSize = 40;
                text.alignment = TextAnchor.MiddleCenter;
                text.rectTransform.anchoredPosition = new Vector2(4f, text.rectTransform.anchoredPosition.y);
                text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 137f);
                text.resizeTextForBestFit = false;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                break;
            default:
                text.fontSize = skins.labelFontSize;
                text.alignment = skins.labelAlignment;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 20;
                text.resizeTextMaxSize = 40;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                break;
        }

        text.GetComponent<FixVerticalAlign>()?.AlignTextKeymap();
    }

    private static void ApplyOverrides(UIButtonSkins skins, BindingSpec spec, ButtonSkin skin)
    {
        if (spec.Kind == BindingKind.Key && NumpadLabels.TryGet(spec.Key, out string numpadLabel))
        {
            skin.sprite = skins.squareKey;
            skin.symbol = numpadLabel;
            skin.skinType = ButtonSkinType.SQUARE;
            return;
        }

        if (spec.Kind != BindingKind.Mouse)
        {
            return;
        }

        string? label = spec.Mouse switch
        {
            Mouse.PositiveScrollWheel => "Wh+",
            Mouse.NegativeScrollWheel => "Wh-",
            Mouse.Button4 => "M4",
            Mouse.Button5 => "M5",
            Mouse.Button6 => "M6",
            Mouse.Button7 => "M7",
            _ => null,
        };

        if (label != null)
        {
            skin.sprite = skins.squareKey;
            skin.symbol = label;
            skin.skinType = ButtonSkinType.SQUARE;
        }
    }
}
