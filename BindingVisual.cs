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
    internal static readonly Color ListeningColor = new(1f, 0.48f, 0.12f, 1f);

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
        if (listening)
        {
            skin = new ButtonSkin(
                skins.blankKey,
                MenuLocalizer.WaitingForInputLabel,
                ButtonSkinType.BLANK);
        }
        else if (spec.IsNone)
        {
            skin = new ButtonSkin(skins.squareKey, "...", ButtonSkinType.SQUARE);
        }
        else
        {
            skin = GetSkin(skins, spec);
        }

        image.sprite = skin.sprite != null ? skin.sprite : skins.blankKey;
        text.text = skin.symbol;

        switch (skin.skinType)
        {
            case ButtonSkinType.BLANK:
                text.fontSize = 46;
                text.alignment = TextAnchor.MiddleRight;
                text.resizeTextForBestFit = false;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                break;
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

    internal static ButtonSkin GetSkin(UIButtonSkins skins, BindingSpec spec)
    {
        ButtonSkin skin = (ButtonSkin)GetButtonSkinForName.Invoke(
            skins,
            new object[] { spec.ButtonName });
        ApplyOverrides(skins, spec, skin);
        return skin;
    }

    internal static ColorBlock GetListeningColors(ColorBlock idleColors)
    {
        idleColors.normalColor = ListeningColor;
        idleColors.highlightedColor = ListeningColor;
        idleColors.pressedColor = ListeningColor;
        idleColors.selectedColor = ListeningColor;
        idleColors.disabledColor = new Color(
            ListeningColor.r,
            ListeningColor.g,
            ListeningColor.b,
            0.65f);
        return idleColors;
    }

    internal static string GetCompactLabel(BindingSpec spec, ButtonSkin skin)
    {
        if (!string.IsNullOrWhiteSpace(skin.symbol))
        {
            return skin.symbol;
        }

        if (spec.Kind == BindingKind.Mouse)
        {
            return spec.Mouse switch
            {
                Mouse.LeftButton => "M1",
                Mouse.RightButton => "M2",
                Mouse.MiddleButton => "M3",
                Mouse.NegativeX => "MX-",
                Mouse.PositiveX => "MX+",
                Mouse.NegativeY => "MY-",
                Mouse.PositiveY => "MY+",
                Mouse.PositiveScrollWheel => "Wh+",
                Mouse.NegativeScrollWheel => "Wh-",
                Mouse.Button4 => "M4",
                Mouse.Button5 => "M5",
                Mouse.Button6 => "M6",
                Mouse.Button7 => "M7",
                _ => spec.ButtonName,
            };
        }

        if (spec.Kind == BindingKind.Key)
        {
            return spec.Key switch
            {
                Key.UpArrow => "↑",
                Key.DownArrow => "↓",
                Key.LeftArrow => "←",
                Key.RightArrow => "→",
                _ => spec.ButtonName,
            };
        }

        return spec.ButtonName;
    }

    private static void ApplyOverrides(UIButtonSkins skins, BindingSpec spec, ButtonSkin skin)
    {
        string? label = spec.Kind switch
        {
            BindingKind.Key when NumpadLabels.TryGet(spec.Key, out string numpadLabel) => numpadLabel,
            BindingKind.Mouse => spec.Mouse switch
            {
                Mouse.PositiveScrollWheel => "Wh+",
                Mouse.NegativeScrollWheel => "Wh-",
                Mouse.Button4 => "M4",
                Mouse.Button5 => "M5",
                Mouse.Button6 => "M6",
                Mouse.Button7 => "M7",
                _ => null,
            },
            _ => null,
        };
        if (label == null)
        {
            return;
        }

        bool wide = label.Length > 2;
        skin.sprite = wide ? (skins.rectangleKey != null ? skins.rectangleKey : skins.blankKey) : skins.squareKey;
        skin.symbol = label;
        skin.skinType = wide ? ButtonSkinType.WIDE : ButtonSkinType.SQUARE;
    }
}
