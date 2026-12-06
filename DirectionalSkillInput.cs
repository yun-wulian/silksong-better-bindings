using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using InControl;

namespace BetterBindings;

internal static class DirectionalSkillInput
{
    private delegate ToolItem ToolLookup(AttackToolBinding binding, ToolEquippedReadSource source, out AttackToolBinding used);

    // Replace only lookups made to interpret a skill press. Loadout, HUD and inventory queries use the original API.
    internal static void Install(Harmony harmony)
    {
        var transpiler = new HarmonyMethod(typeof(DirectionalSkillInput), nameof(ReplaceInputLookups));
        harmony.Patch(AccessTools.DeclaredMethod(typeof(HeroController), nameof(HeroController.GetWillThrowTool)), transpiler: transpiler);

        PatchOptionalReaders("modcraft.silksong.cross-stitch-rework", "CrossStitchRework.CrossStitchRuntime", "GetSelectedQuickCastTool");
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
        return Transpilers.MethodReplacer(
            Transpilers.MethodReplacer(instructions, native.Method, filtered.Method), simple.Method, filteredSimple.Method);
    }

    private static ToolItem Lookup(AttackToolBinding binding, ToolEquippedReadSource source) =>
        Lookup(binding, source, out _);

    private static ToolItem Lookup(AttackToolBinding binding, ToolEquippedReadSource source, out AttackToolBinding used)
    {
        if (binding != AttackToolBinding.Neutral && source == ToolEquippedReadSource.Active &&
            !BuiltInComboRuntime.IsDispatchingShortcut && Plugin.Instance.Bindings.ShortcutOnlySkills)
        {
            var input = ManagerSingleton<InputHandler>.Instance;
            if (input != null && input.inputActions != null)
                binding = Plugin.Instance.Bindings.ResolveSkillSlot(binding, input.inputActions.QuickCast.LastInputType);
        }
        return ToolItemManager.GetBoundAttackTool(binding, source, out used);
    }
}
