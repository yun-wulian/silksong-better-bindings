using System;
using System.Collections.Generic;
using GlobalEnums;
using HarmonyLib;
using InControl;

namespace BetterBindings;

internal static class BuiltInComboRuntime
{
    private static readonly Action<HeroController> DoAttack =
        AccessTools.MethodDelegate<Action<HeroController>>(
            AccessTools.DeclaredMethod(typeof(HeroController), "DoAttack"),
            virtualCall: false);

    private static readonly Action<HeroController> HeroDashPressed =
        AccessTools.MethodDelegate<Action<HeroController>>(
            AccessTools.DeclaredMethod(typeof(HeroController), "HeroDashPressed"),
            virtualCall: false);

    private static readonly Action<HeroController, bool> ThrowTool =
        AccessTools.MethodDelegate<Action<HeroController, bool>>(
            AccessTools.DeclaredMethod(typeof(HeroController), "ThrowTool"),
            virtualCall: false);

    private static readonly Dictionary<string, bool> WasPressed = new(StringComparer.Ordinal);

    private static DirectionOverride? directionOverride;

    internal static bool IsDispatchingShortcut => directionOverride.HasValue;

    internal static void Update()
    {
        if (BindingCapture.IsListening)
        {
            return;
        }

        foreach (ComboDefinition combo in BindingStore.ComboDefinitions)
        {
            BindingSpec binding = Plugin.Instance.Bindings.GetCombo(combo.Id);
            bool isPressed = !binding.IsNone && binding.IsPressed();
            bool wasPressed = WasPressed.TryGetValue(combo.Id, out bool previous) && previous;
            WasPressed[combo.Id] = isPressed;
            if (isPressed && !wasPressed)
            {
                Dispatch(combo.DirectAction);
            }
        }
    }

    internal static bool TryOverrideDirection(PlayerAction action, out bool value)
    {
        DirectionOverride? active = directionOverride;
        InputHandler inputHandler = ManagerSingleton<InputHandler>.Instance;
        if (!active.HasValue || inputHandler == null || inputHandler.inputActions == null)
        {
            value = false;
            return false;
        }

        HeroActions actions = inputHandler.inputActions;
        if (ReferenceEquals(action, actions.Up) && active.Value.Up.HasValue)
        {
            value = active.Value.Up.Value;
            return true;
        }
        if (ReferenceEquals(action, actions.Down) && active.Value.Down.HasValue)
        {
            value = active.Value.Down.Value;
            return true;
        }
        if (ReferenceEquals(action, actions.Left) && active.Value.Left.HasValue)
        {
            value = active.Value.Left.Value;
            return true;
        }
        if (ReferenceEquals(action, actions.Right) && active.Value.Right.HasValue)
        {
            value = active.Value.Right.Value;
            return true;
        }

        value = false;
        return false;
    }

    private static void Dispatch(BuiltInComboAction action)
    {
        HeroController hero = HeroController.instance;
        GameManager gameManager = GameManager.instance;
        if (hero == null || gameManager == null || gameManager.GameState != GameState.PLAYING)
        {
            return;
        }

        switch (action)
        {
            case BuiltInComboAction.UpAttack:
                DispatchAttack(hero, AttackDirection.upward, null);
                break;
            case BuiltInComboAction.DownAttack:
                DispatchAttack(hero, AttackDirection.downward, null);
                break;
            case BuiltInComboAction.LeftAttack:
                DispatchAttack(hero, AttackDirection.normal, -1f);
                break;
            case BuiltInComboAction.RightAttack:
                DispatchAttack(hero, AttackDirection.normal, 1f);
                break;
            case BuiltInComboAction.UpSkill:
                DispatchTool(hero, up: true);
                break;
            case BuiltInComboAction.DownSkill:
                DispatchTool(hero, up: false);
                break;
            case BuiltInComboAction.DownDash:
                DispatchDownDash(hero);
                break;
            case BuiltInComboAction.UpHeal:
                DispatchUpHeal(hero);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }
    }

    private static void DispatchAttack(
        HeroController hero,
        AttackDirection direction,
        float? moveDirection)
    {
        float previousMoveInput = hero.move_input;
        if (moveDirection.HasValue)
        {
            hero.move_input = moveDirection.Value;
        }

        try
        {
            RunWithDirection(
                direction == AttackDirection.upward,
                direction == AttackDirection.downward,
                moveDirection.HasValue ? moveDirection.Value < 0f : null,
                moveDirection.HasValue ? moveDirection.Value > 0f : null,
                () =>
                {
                    if (hero.CanAttack())
                    {
                        DoAttack(hero);
                    }
                });
        }
        finally
        {
            hero.move_input = previousMoveInput;
        }
    }

    private static void DispatchTool(HeroController hero, bool up)
    {
        RunWithDirection(
            up,
            !up,
            null,
            null,
            () =>
            {
                if (hero.CanThrowTool(checkGetWillThrow: false) &&
                    hero.GetWillThrowTool(reportFailure: true))
                {
                    ThrowTool(hero, false);
                }
            });
    }

    private static void DispatchDownDash(HeroController hero)
    {
        if (!hero.CanDash())
        {
            return;
        }

        RunWithDirection(
            up: false,
            down: true,
            left: false,
            right: false,
            () => HeroDashPressed(hero));
    }

    private static void DispatchUpHeal(HeroController hero)
    {
        if (hero.silkSpecialFSM == null || hero.silkSpecialFSM.ActiveStateName != "Idle")
        {
            return;
        }

        RunWithDirection(
            up: true,
            down: false,
            left: null,
            right: null,
            () => hero.silkSpecialFSM.SendEvent("BUTTON DOWN"));
    }

    private static void RunWithDirection(
        bool? up,
        bool? down,
        bool? left,
        bool? right,
        Action action)
    {
        if (directionOverride.HasValue)
        {
            throw new InvalidOperationException("A direct combo action is already being dispatched.");
        }

        directionOverride = new DirectionOverride(up, down, left, right);
        try
        {
            action();
        }
        finally
        {
            directionOverride = null;
        }
    }

    private readonly struct DirectionOverride
    {
        internal DirectionOverride(bool? up, bool? down, bool? left, bool? right)
        {
            Up = up;
            Down = down;
            Left = left;
            Right = right;
        }

        internal bool? Up { get; }
        internal bool? Down { get; }
        internal bool? Left { get; }
        internal bool? Right { get; }
    }
}

[HarmonyPatch(typeof(OneAxisInputControl), "get_IsPressed")]
internal static class DirectComboDirectionPatch
{
    private static void Postfix(OneAxisInputControl __instance, ref bool __result)
    {
        if (__instance is PlayerAction action &&
            BuiltInComboRuntime.TryOverrideDirection(action, out bool value))
        {
            __result = value;
        }
    }
}
