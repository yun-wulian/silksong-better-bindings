using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using InControl;

namespace BetterBindings;

internal static class DirectionalSkillInput
{
    private delegate ToolItem ToolLookup(AttackToolBinding binding, ToolEquippedReadSource source, out AttackToolBinding used);
    private static PlayerAction? checkedButton;

    // A charging tool can recheck its slot after some other key has been pressed.
    internal static bool CanThrowFromListener(HeroController hero, bool reportFailure, ListenForToolThrow listener)
    {
        var previous = checkedButton;
        try
        {
            var input = ManagerSingleton<InputHandler>.Instance;
            checkedButton = BuiltInComboRuntime.FsmButton(input.inputActions.QuickCast, listener);
            return hero.GetWillThrowTool(reportFailure);
        }
        finally { checkedButton = previous; }
    }

    // Replace only lookups made to interpret a skill press. Loadout, HUD and inventory queries use the original API.
    internal static void Install(Harmony harmony)
    {
        var transpiler = new HarmonyMethod(typeof(DirectionalSkillInput), nameof(ReplaceInputLookups));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HeroController), nameof(HeroController.GetWillThrowTool)), transpiler: transpiler);

        PatchOptionalReaders("modcraft.silksong.cross-stitch-rework", "CrossStitchRework.CrossStitchRuntime", "GetSelectedQuickCastTool",
            "BeginSuccessfulGuard", "UpdateSuccessfulGuard", "ApplyCounterLanding", "UpdateCounterLandingInput", "HasHeldMovement", "CancelToMovement");
        PatchOptionalReaders("modcraft.silksong.combat-enhancements", "CombatEnhancements.BackflipAimRuntime", "CanAimSelectedTool", "ReadToolInput");

        void PatchOptionalReaders(string pluginId, string typeName, params string[] methods)
        {
            if (!Chainloader.PluginInfos.TryGetValue(pluginId, out var info) || info.Instance == null) return;
            var type = info.Instance.GetType().Assembly.GetType(typeName);
            foreach (string name in methods)
            {
                var reader = type?.GetMethod(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static);
                if (reader != null) harmony.Patch(reader, transpiler: transpiler);
            }
        }
    }

    private static IEnumerable<CodeInstruction> ReplaceInputLookups(IEnumerable<CodeInstruction> instructions)
    {
        ToolLookup native = ToolItemManager.GetBoundAttackTool, filtered = Lookup;
        Func<AttackToolBinding, ToolEquippedReadSource, ToolItem> simple = ToolItemManager.GetBoundAttackTool, filteredSimple = Lookup;
        var lookups = Transpilers.MethodReplacer(
            Transpilers.MethodReplacer(instructions, native.Method, filtered.Method), simple.Method, filteredSimple.Method);
        return ActionInputReaders.RouteButtons(lookups, fsm: false);
    }

    private static ToolItem Lookup(AttackToolBinding binding, ToolEquippedReadSource source) =>
        Lookup(binding, source, out _);

    private static ToolItem Lookup(AttackToolBinding binding, ToolEquippedReadSource source, out AttackToolBinding used)
    {
        if (source == ToolEquippedReadSource.Active)
        {
            var input = ManagerSingleton<InputHandler>.Instance;
            if (input != null && input.inputActions != null)
            {
                var button = checkedButton ?? BuiltInComboRuntime.GameplayButton(input.inputActions.QuickCast);
                var slot = checkedButton != null || button.IsPressed ? BuiltInComboRuntime.SkillSlot(button) : null;
                binding = slot ?? Plugin.Instance.Bindings.ResolveSkillSlot(binding, input.inputActions.QuickCast.LastInputType);
            }
        }
        return ToolItemManager.GetBoundAttackTool(binding, source, out used);
    }
}
