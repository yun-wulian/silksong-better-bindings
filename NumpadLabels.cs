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
        if (action is null || __result is null)
        {
            return;
        }

        foreach (BindingSource binding in action.Bindings)
        {
            if (binding is MouseBindingSource)
            {
                return;
            }

            if (binding is not KeyBindingSource keyBinding || keyBinding.Control.IncludeCount != 1)
            {
                continue;
            }

            if (NumpadLabels.TryGet(keyBinding.Control.GetInclude(0), out string label))
            {
                __result.sprite = __instance.squareKey;
                __result.symbol = label;
                __result.skinType = ButtonSkinType.SQUARE;
            }

            return;
        }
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
