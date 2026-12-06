using System.Collections.Generic;
using GlobalEnums;
using HutongGames.PlayMaker;
using InControl;
using UnityEngine;

namespace BetterBindings;

// These are distinct physical actions. No shortcut binds or presses a movement key.
internal sealed class BuiltInComboRuntime : PlayerActionSet
{
    internal static BuiltInComboRuntime? Current { get; private set; }
    private readonly BindingStore store;
    private readonly Dictionary<BuiltInComboAction, PlayerAction> buttons = new();
    private readonly Dictionary<BuiltInComboAction, BindingSpec> bindings = new();
    private readonly HashSet<PlayerAction> waitForRelease = new();
    private readonly Channel skill, attack, dash, bind;
    private HeroActions? heroActions;
    private HeroController? hero;
    private Fsm? castingFsm;
    private PlayerAction? castingButton;
    private bool playing;

    private BuiltInComboRuntime(BindingStore store)
    {
        this.store = store;
        foreach (var combo in BindingStore.ComboDefinitions)
            buttons.Add(combo.DirectAction, CreatePlayerAction(combo.Id));
        skill = new Channel(Button(BuiltInComboAction.UpSkill), Button(BuiltInComboAction.DownSkill));
        attack = new Channel(Button(BuiltInComboAction.UpAttack), Button(BuiltInComboAction.DownAttack),
            Button(BuiltInComboAction.LeftAttack), Button(BuiltInComboAction.RightAttack));
        dash = new Channel(Button(BuiltInComboAction.DownDash));
        bind = new Channel(Button(BuiltInComboAction.UpHeal));
        RefreshBindings();
        store.Changed += RefreshBindings;
        InputManager.OnUpdate += ReadInputs;
        InputManager.OnReset += Shutdown;
    }

    internal static void Ensure(BindingStore store)
    {
        if (Current == null && InputManager.IsSetup) Current = new BuiltInComboRuntime(store);
    }

    internal static void Shutdown()
    {
        if (Current is not { } current) return;
        Current = null;
        current.ResetGestures();
        InputManager.OnReset -= Shutdown;
        InputManager.OnUpdate -= current.ReadInputs;
        current.store.Changed -= current.RefreshBindings;
        current.Destroy();
    }

    private PlayerAction Button(BuiltInComboAction id) => buttons[id];

    private void RefreshBindings()
    {
        foreach (var combo in BindingStore.ComboDefinitions)
        {
            var id = combo.DirectAction;
            var next = store.GetCombo(combo.Id);
            if (bindings.TryGetValue(id, out var old) && old.SameAs(next)) continue;
            var button = Button(id);
            if (ReferenceEquals(button, castingButton)) ForgetCast();
            skill.Unselect(button); attack.Unselect(button); dash.Unselect(button); bind.Unselect(button);
            button.ClearBindings();
            button.ClearInputState();
            if (!next.IsNone) button.AddBinding(next.CreateStandardBindingSource());
            bindings[id] = next;
            waitForRelease.Add(button);
        }
    }

    internal void ResetGestures()
    {
        ForgetCast();
        SuspendInput();
    }

    internal void SuspendInput()
    {
        playing = false;
        skill.Reset(); attack.Reset(); dash.Reset(); bind.Reset();
        foreach (var button in buttons.Values) waitForRelease.Add(button);
    }

    private void ReadInputs(ulong tick, float delta)
    {
        var gm = GameManager.UnsafeInstance;
        if (!gm || gm.GameState == GameState.MAIN_MENU || gm.IsInSceneTransition)
        {
            if (playing || castingFsm != null) ResetGestures();
            return;
        }
        var currentHero = HeroController.SilentInstance;
        var actions = gm.inputHandler ? gm.inputHandler.inputActions : null;
        if (!currentHero || !ReferenceEquals(hero, currentHero) || !ReferenceEquals(heroActions, actions))
        {
            if (playing || castingFsm != null) ResetGestures();
        }
        if (!currentHero || gm.GameState != GameState.PLAYING || gm.isPaused || gm.playerData?.isInventoryOpen == true ||
            !Application.isFocused || BindingCapture.SuppressShortcuts || actions == null || !actions.Enabled)
        {
            if (playing) SuspendInput();
            return;
        }
        Sample(currentHero, actions);
    }

    private void Sample(HeroController currentHero, HeroActions actions)
    {
        if (!ReferenceEquals(hero, currentHero) || !ReferenceEquals(heroActions, actions))
        {
            ResetGestures();
            hero = currentHero;
            heroActions = actions;
        }
        playing = true;
        foreach (var button in buttons.Values)
            if (!button.IsPressed) waitForRelease.Remove(button);
        skill.Read(actions.QuickCast, waitForRelease);
        attack.Read(actions.Attack, waitForRelease);
        dash.Read(actions.Dash, waitForRelease);
        bind.Read(actions.Cast, waitForRelease);
    }

    private sealed class Channel(params PlayerAction[] shortcuts)
    {
        internal PlayerAction? Selected { get; private set; }
        internal void Reset() => Selected = null;
        internal void Unselect(PlayerAction button)
        {
            if (ReferenceEquals(Selected, button)) Reset();
        }

        internal void Read(PlayerAction native, HashSet<PlayerAction> blocked)
        {
            if (native.WasPressed) { Selected = native; return; }
            foreach (var button in shortcuts)
            {
                if (!blocked.Contains(button) && button.WasPressed) { Selected = button; return; }
            }
            // Keep the release on its originating action, even if another binding is still held.
        }
    }

    internal static PlayerAction GameplayButton(PlayerAction native)
    {
        if (Current is not { playing: true } self || !ReferenceEquals(native.Owner, self.heroActions)) return native;
        var actions = self.heroActions!;
        if (ReferenceEquals(native, actions.QuickCast)) return self.skill.Selected ?? native;
        if (ReferenceEquals(native, actions.Attack)) return self.attack.Selected ?? native;
        if (ReferenceEquals(native, actions.Dash)) return self.dash.Selected ?? native;
        if (ReferenceEquals(native, actions.Cast)) return self.bind.Selected ?? native;
        return native;
    }

    internal static PlayerAction FsmButton(PlayerAction native, FsmStateAction reader)
    {
        if (Current is not { playing: true } self || !self.hero || !ReferenceEquals(native.Owner, self.heroActions)) return native;
        if (ReferenceEquals(native, self.heroActions!.QuickCast) && ReferenceEquals(reader.Fsm, self.castingFsm))
            return self.castingButton ?? native;
        var selected = GameplayButton(native);
        if (ReferenceEquals(selected, native)) return native;
        var owner = reader.Fsm?.GameObject;
        return owner && owner.transform.IsChildOf(self.hero!.transform) ? selected : native;
    }

    internal static void SendToolEvent(PlayMakerFSM target, string name)
    {
        if (Current is { playing: true } self)
        {
            self.ForgetCast();
            self.castingFsm = target.Fsm;
            self.castingButton = GameplayButton(self.heroActions!.QuickCast);
            self.castingFsm.StateChanged += self.OnCastStateChanged;
        }
        target.SendEvent(name);
    }

    internal static void SendOptionalToolEvent(PlayMakerFSM target, string name)
    {
        if (!target) return;
        if (name == "TAKE CONTROL") target.SendEvent(name);
        else SendToolEvent(target, name);
    }

    private void OnCastStateChanged(FsmState state)
    {
        if (state.Name == "Idle" || state.Name == "Init") ForgetCast();
    }

    private void ForgetCast()
    {
        if (castingFsm != null) castingFsm.StateChanged -= OnCastStateChanged;
        castingFsm = null;
        castingButton = null;
    }

    internal static bool Requested(BuiltInComboAction action)
    {
        if (Current is not { playing: true } self) return false;
        var button = self.Button(action);
        if (!button.IsPressed) return false;
        return ReferenceEquals(button, self.skill.Selected) || ReferenceEquals(button, self.attack.Selected) ||
            ReferenceEquals(button, self.dash.Selected) || ReferenceEquals(button, self.bind.Selected);
    }

    internal static AttackToolBinding? SkillSlot(PlayerAction source)
    {
        if (Current is not { playing: true } self) return null;
        if (ReferenceEquals(self.Button(BuiltInComboAction.UpSkill), source)) return AttackToolBinding.Up;
        if (ReferenceEquals(self.Button(BuiltInComboAction.DownSkill), source)) return AttackToolBinding.Down;
        return null;
    }
}
