using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using GlobalEnums;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;

namespace BetterBindings;

[HarmonyPatch(typeof(HeroController), "DoAttack")]
internal static class DirectionalAttack
{
    private static readonly MethodInfo NativeAttack = AccessTools.DeclaredMethod(typeof(HeroController), "Attack", new[] { typeof(AttackDirection) });
    private static readonly Action<HeroController, AttackDirection> Attack =
        AccessTools.MethodDelegate<Action<HeroController, AttackDirection>>(NativeAttack, virtualCall: false);
    private static readonly AccessTools.FieldRef<HeroController, bool> CanCancelDownRecovery =
        AccessTools.FieldRefAccess<HeroController, bool>("allowAttackCancellingDownspikeRecovery");
    internal static int Facing { get; private set; }

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
        Transpilers.MethodReplacer(instructions, NativeAttack, AccessTools.Method(typeof(DirectionalAttack), nameof(Dispatch)));

    private static void Dispatch(HeroController hero, AttackDirection direction)
    {
        int previous = Facing;
        try
        {
            Facing = 0;
            if (BuiltInComboRuntime.Requested(BuiltInComboAction.UpAttack)) direction = AttackDirection.upward;
            else if (BuiltInComboRuntime.Requested(BuiltInComboAction.DownAttack))
                direction = !hero.cState.onGround || CanCancelDownRecovery(hero) ? AttackDirection.downward : AttackDirection.normal;
            else if (BuiltInComboRuntime.Requested(BuiltInComboAction.LeftAttack)) Facing = -1;
            else if (BuiltInComboRuntime.Requested(BuiltInComboAction.RightAttack)) Facing = 1;
            Attack(hero, Facing == 0 ? direction : AttackDirection.normal);
        }
        finally { Facing = previous; }
    }
}

[HarmonyPatch(typeof(HeroController), "Attack")]
internal static class AttackFacing
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions) =>
        Transpilers.MethodReplacer(instructions, AccessTools.Method(typeof(HeroController), nameof(HeroController.TrySetCorrectFacing)),
            AccessTools.Method(typeof(AttackFacing), nameof(Face)));

    private static bool Face(HeroController hero, bool force)
    {
        if (DirectionalAttack.Facing == 0) return hero.TrySetCorrectFacing(force);
        bool wasRight = hero.cState.facingRight;
        if (DirectionalAttack.Facing > 0) hero.FaceRight(); else hero.FaceLeft();
        return hero.cState.facingRight != wasRight;
    }
}

[HarmonyPatch(typeof(HeroController), "HeroDashPressed")]
internal static class DownDashCommand
{
    internal static bool Active { get; private set; }
    private static void Prefix(out bool __state)
    {
        __state = Active;
        Active = BuiltInComboRuntime.Requested(BuiltInComboAction.DownDash);
    }
    private static void Finalizer(bool __state) => Active = __state;

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        // An explicit down dash uses the native Scuttle equipment check and action, including its normal fallback.
        var code = instructions.ToList();
        int down = code.FindIndex(i => i.LoadsField(AccessTools.Field(typeof(HeroActions), nameof(HeroActions.Down))));
        int right = code.FindIndex(i => i.LoadsField(AccessTools.Field(typeof(HeroActions), nameof(HeroActions.Right))));
        if (down < 0 || right <= down || right + 2 >= code.Count ||
            (code[down + 2].opcode != OpCodes.Brfalse && code[down + 2].opcode != OpCodes.Brfalse_S) ||
            (code[right + 2].opcode != OpCodes.Brtrue && code[right + 2].opcode != OpCodes.Brtrue_S))
            throw new InvalidOperationException("Could not locate the native Scuttle dash decision.");
        code[down] = CodeInstruction.Call(typeof(DownDashCommand), nameof(WantsScuttle)).MoveLabelsFrom(code[down]);
        var skip = code[down + 2];
        code.RemoveRange(down + 1, right + 2 - down);
        code.Insert(down + 1, skip);
        return code;
    }

    private static bool WantsScuttle(HeroActions actions) =>
        Active || (actions.Down.IsPressed && !actions.Left.IsPressed && !actions.Right.IsPressed);
}

[HarmonyPatch(typeof(HeroController), "HeroDash")]
internal static class DownDashDirection
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var direction = AccessTools.Field(typeof(HeroController), "dashingDown");
        var facing = AccessTools.Field(typeof(HeroController), "dashCurrentFacing");
        bool initialDirection = true;
        foreach (var instruction in instructions)
        {
            if (initialDirection && instruction.StoresField(direction))
            {
                initialDirection = false;
                yield return new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(instruction);
                yield return CodeInstruction.Call(typeof(DownDashDirection), nameof(SelectDirection));
            }
            yield return instruction;
            if (instruction.LoadsField(facing))
            {
                yield return new CodeInstruction(OpCodes.Call, AccessTools.PropertyGetter(typeof(DownDashCommand), nameof(DownDashCommand.Active)));
                yield return new CodeInstruction(OpCodes.Or);
            }
        }
        if (initialDirection) throw new InvalidOperationException("Could not locate the native down dash direction.");
    }

    private static bool SelectDirection(bool native, HeroController hero) => native || (DownDashCommand.Active && !hero.cState.onGround);
}

[HarmonyPatch(typeof(ListenForUp), nameof(ListenForUp.CheckForInput))]
internal static class QuickCraftIntent
{
    private static void Postfix(ListenForUp __instance)
    {
        if (!BuiltInComboRuntime.Requested(BuiltInComboAction.UpHeal) || __instance.State?.Name != "Can Quick Craft?") return;
        var hero = HeroController.SilentInstance;
        if (hero && hero.spellControl && ReferenceEquals(__instance.Fsm, hero.spellControl.Fsm) && !__instance.isPressedBool.IsNone)
            __instance.isPressedBool.Value = true;
    }
}
