using System;
using GlobalEnums;
using HarmonyLib;
using InControl;

namespace BetterBindings;

[HarmonyPatch(typeof(UIButtonSkins), nameof(UIButtonSkins.GetKeyboardSkinFor))]
internal static class KeyboardBindingSkinPatch
{
    private static void Postfix(
        UIButtonSkins __instance,
        PlayerAction action,
        ref ButtonSkin __result)
    {
        InGameBindingVisual.ApplyPrimaryKeyboardSkin(__instance, action, __result);
    }
}

[HarmonyPatch(
    typeof(UIButtonSkins),
    nameof(UIButtonSkins.GetButtonSkinFor),
    new Type[] { typeof(PlayerAction) })]
internal static class InGameActionBindingSkinPatch
{
    private static void Postfix(
        UIButtonSkins __instance,
        PlayerAction action,
        ref ButtonSkin __result)
    {
        InGameBindingVisual.ApplyActionPromptSkin(__instance, action, __result);
    }
}

internal static class InGameBindingVisual
{
    internal static void ApplyPrimaryKeyboardSkin(
        UIButtonSkins skins,
        PlayerAction action,
        ButtonSkin result)
    {
        if (result == null ||
            !TryGetPrimaryBinding(action, out BindingSpec primary))
        {
            return;
        }

        CopySkin(BindingVisual.GetSkin(skins, primary), result);
    }

    internal static void ApplyActionPromptSkin(
        UIButtonSkins skins,
        PlayerAction action,
        ButtonSkin result)
    {
        if (result == null || result.skinType == ButtonSkinType.CONTROLLER)
        {
            return;
        }

        if (!TryGetPrimaryBinding(action, out BindingSpec primary))
        {
            return;
        }

        ButtonSkin primarySkin = BindingVisual.GetSkin(skins, primary);
        CopySkin(primarySkin, result);

        if (!Plugin.Instance.Bindings.TryGetSecondary(action, out BindingSpec secondary) ||
            secondary.SameAs(primary))
        {
            return;
        }

        ButtonSkin secondarySkin = BindingVisual.GetSkin(skins, secondary);
        string primaryLabel = BindingVisual.GetCompactLabel(primary, primarySkin);
        string secondaryLabel = BindingVisual.GetCompactLabel(secondary, secondarySkin);
        result.sprite = skins.rectangleKey != null ? skins.rectangleKey : skins.blankKey;
        result.symbol = $"{primaryLabel} / {secondaryLabel}";
        result.skinType = ButtonSkinType.WIDE;
    }

    private static bool TryGetPrimaryBinding(PlayerAction action, out BindingSpec spec)
    {
        InputHandler inputHandler = ManagerSingleton<InputHandler>.Instance;
        if (inputHandler == null || action == null)
        {
            spec = BindingSpec.None;
            return false;
        }

        return BindingSpec.TryFromKeyOrMouseBinding(
            inputHandler.GetKeyBindingForAction(action),
            out spec);
    }

    private static void CopySkin(ButtonSkin source, ButtonSkin destination)
    {
        destination.sprite = source.sprite;
        destination.symbol = source.symbol;
        destination.skinType = source.skinType;
    }
}

internal static class NumpadLabels
{
    internal static bool TryGet(Key key, out string label)
    {
        label = key switch
        {
            Key.Pad0 => "KP0",
            Key.Pad1 => "KP1",
            Key.Pad2 => "KP2",
            Key.Pad3 => "KP3",
            Key.Pad4 => "KP4",
            Key.Pad5 => "KP5",
            Key.Pad6 => "KP6",
            Key.Pad7 => "KP7",
            Key.Pad8 => "KP8",
            Key.Pad9 => "KP9",
            Key.PadDivide => "KP/",
            Key.PadMultiply => "KP*",
            Key.PadMinus => "KP-",
            Key.PadPlus => "KP+",
            Key.PadEnter => "KPEn",
            Key.PadPeriod => "KP.",
            Key.PadEquals => "KP=",
            _ => string.Empty,
        };

        return label.Length != 0;
    }
}
