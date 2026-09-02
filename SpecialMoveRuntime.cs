using System;
using System.Reflection;
using GlobalEnums;
using HarmonyLib;
using HutongGames.PlayMaker;

namespace BetterBindings;

internal static class SpecialMoveRuntime
{
    private const string SprintAttackBindingId = "SprintAttack";

    private const string SprintAttackEntryState = "Dash Stab Dir";

    private static readonly FieldInfo SprintFsmField =
        AccessTools.Field(typeof(HeroController), "sprintFSM") ??
        throw new MissingFieldException(typeof(HeroController).FullName, "sprintFSM");

    private static bool wasPressed;

    internal static void Update()
    {
        BindingSpec binding = Plugin.Instance.Bindings.GetCombo(SprintAttackBindingId);
        bool isPressed = !binding.IsNone && binding.IsPressed();
        if (!isPressed)
        {
            wasPressed = false;
            return;
        }

        if (wasPressed)
        {
            return;
        }

        wasPressed = true;
        TryStartSprintAttack();
    }

    private static void TryStartSprintAttack()
    {
        GameManager gameManager = GameManager.instance;
        HeroController hero = HeroController.instance;
        if (gameManager == null || hero == null || gameManager.GameState != GameState.PLAYING)
        {
            return;
        }

        if (!hero.cState.onGround || !hero.CanAttack())
        {
            return;
        }

        PlayMakerFSM sprintFsm = (PlayMakerFSM)SprintFsmField.GetValue(hero);
        if (sprintFsm != null)
        {
            sprintFsm.SetState(SprintAttackEntryState);
        }
    }
}
