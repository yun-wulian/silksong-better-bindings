using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using InControl;

namespace BetterBindings;

[HarmonyPatch]
internal static class ActionInputReaders
{
    private static IEnumerable<MethodBase> TargetMethods()
    {
        foreach (var name in new[] { "Update", "FixedUpdate", "Dash", "LookForInput", "LookForQueueInput", "ThrowTool" })
            yield return AccessTools.DeclaredMethod(typeof(HeroController), name);
        yield return AccessTools.DeclaredMethod(typeof(ListenForToolThrow), "OnUpdate");
        yield return AccessTools.DeclaredMethod(typeof(ListenForToolThrow), "CanDo");
        yield return AccessTools.DeclaredMethod(typeof(ListenForQuickCast), "OnUpdate");
        yield return AccessTools.DeclaredMethod(typeof(ListenForQuickCastV2), "OnUpdate");
        yield return AccessTools.DeclaredMethod(typeof(ListenForCast), "CheckForInput");
        yield return AccessTools.DeclaredMethod(typeof(ListenForAttack), "OnUpdate");
        yield return AccessTools.DeclaredMethod(typeof(ListenForAttackV2), "OnUpdate");
        yield return AccessTools.DeclaredMethod(typeof(ListenForDash), "CheckInput");
        yield return AccessTools.DeclaredMethod(typeof(ListenForDashV2), "CheckInput");
        yield return AccessTools.DeclaredMethod(typeof(ListenForDashV3), "CheckInput");
        yield return AccessTools.DeclaredMethod(typeof(ListenForDashReleased), "CheckInput");
    }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        if (__originalMethod.DeclaringType == typeof(ListenForToolThrow) && __originalMethod.Name == "CanDo")
            return AttachListener(instructions);
        if (__originalMethod.DeclaringType == typeof(HeroController) && __originalMethod.Name == "ThrowTool")
        {
            // The native cast has passed its cost/cooldown checks when it sends its actual tool or skill event.
            var send = AccessTools.Method(typeof(PlayMakerFSM), nameof(PlayMakerFSM.SendEvent), new[] { typeof(string) });
            instructions = Transpilers.MethodReplacer(instructions, send,
                AccessTools.Method(typeof(BuiltInComboRuntime), nameof(BuiltInComboRuntime.SendToolEvent)));
            instructions = Transpilers.MethodReplacer(instructions, AccessTools.Method(typeof(Extensions), nameof(Extensions.SendEventSafe),
                new[] { typeof(PlayMakerFSM), typeof(string) }),
                AccessTools.Method(typeof(BuiltInComboRuntime), nameof(BuiltInComboRuntime.SendOptionalToolEvent)));
        }
        return RouteButtons(instructions, typeof(FsmStateAction).IsAssignableFrom(__originalMethod.DeclaringType));
    }

    private static IEnumerable<CodeInstruction> AttachListener(IEnumerable<CodeInstruction> instructions)
    {
        var check = AccessTools.Method(typeof(HeroController), nameof(HeroController.GetWillThrowTool));
        foreach (var instruction in instructions)
        {
            if (!instruction.Calls(check)) { yield return instruction; continue; }
            yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
            yield return CodeInstruction.Call(typeof(DirectionalSkillInput), nameof(DirectionalSkillInput.CanThrowFromListener));
        }
    }

    internal static IEnumerable<CodeInstruction> RouteButtons(IEnumerable<CodeInstruction> instructions, bool fsm)
    {
        var select = AccessTools.Method(typeof(BuiltInComboRuntime),
            fsm ? nameof(BuiltInComboRuntime.FsmButton) : nameof(BuiltInComboRuntime.GameplayButton));
        foreach (var instruction in instructions)
        {
            yield return instruction;
            if (instruction.opcode != OpCodes.Ldfld || instruction.operand is not FieldInfo field ||
                field.DeclaringType != typeof(HeroActions) || field.FieldType != typeof(PlayerAction) ||
                field.Name is not ("QuickCast" or "Attack" or "Cast" or "Dash")) continue;
            if (fsm) yield return new CodeInstruction(OpCodes.Ldarg_0);
            yield return new CodeInstruction(OpCodes.Call, select);
        }
    }
}
