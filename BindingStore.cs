using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using GlobalEnums;
using HarmonyLib;
using InControl;

namespace BetterBindings;

internal enum BindingKind
{
    None,
    Key,
    Mouse,
}

public readonly struct BindingSpec
{
    internal static readonly BindingSpec None = new(BindingKind.None, Key.None, Mouse.None);

    private BindingSpec(BindingKind kind, Key key, Mouse mouse)
    {
        Kind = kind;
        Key = key;
        Mouse = mouse;
    }

    internal BindingKind Kind { get; }

    internal Key Key { get; }

    internal Mouse Mouse { get; }

    internal bool IsNone => Kind == BindingKind.None;

    internal bool SameAs(BindingSpec other)
    {
        return Kind == other.Kind && Key == other.Key && Mouse == other.Mouse;
    }

    internal bool IsPressed()
    {
        return Kind switch
        {
            BindingKind.Key => new KeyCombo(Key).IsPressed,
            BindingKind.Mouse => new MouseBindingSource(Mouse).GetState(InputDevice.Null),
            _ => false,
        };
    }

    internal string ButtonName => Kind switch
    {
        BindingKind.Key => Key.ToString(),
        BindingKind.Mouse => Mouse.ToString(),
        _ => string.Empty,
    };

    internal string Serialize()
    {
        return Kind switch
        {
            BindingKind.Key => $"Key:{Key}",
            BindingKind.Mouse => $"Mouse:{Mouse}",
            _ => string.Empty,
        };
    }

    internal BindingSource CreateBindingSource()
    {
        return Kind switch
        {
            BindingKind.Key => new ManagedKeyBindingSource(Key),
            BindingKind.Mouse => new ManagedMouseBindingSource(Mouse),
            _ => throw new InvalidOperationException("Cannot create a binding source for an empty binding."),
        };
    }

    internal BindingSource CreateStandardBindingSource()
    {
        return Kind switch
        {
            BindingKind.Key => new KeyBindingSource(Key),
            BindingKind.Mouse => new MouseBindingSource(Mouse),
            _ => throw new InvalidOperationException("Cannot create a binding source for an empty binding."),
        };
    }

    internal static bool TryParse(string? value, out BindingSpec spec)
    {
        spec = None;
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        string[] parts = value.Split(new[] { ':' }, 2);
        if (parts.Length != 2)
        {
            return false;
        }

        if (parts[0].Equals("Key", StringComparison.OrdinalIgnoreCase) &&
            Enum.TryParse(parts[1], true, out Key key) &&
            key != Key.None)
        {
            spec = new BindingSpec(BindingKind.Key, key, Mouse.None);
            return true;
        }

        if (parts[0].Equals("Mouse", StringComparison.OrdinalIgnoreCase) &&
            Enum.TryParse(parts[1], true, out Mouse mouse) &&
            mouse != Mouse.None)
        {
            spec = new BindingSpec(BindingKind.Mouse, Key.None, mouse);
            return true;
        }

        return false;
    }

    internal static bool TryFromBinding(BindingSource binding, out BindingSpec spec)
    {
        if (binding is KeyBindingSource keyBinding && keyBinding.Control.IncludeCount == 1)
        {
            spec = new BindingSpec(BindingKind.Key, keyBinding.Control.GetInclude(0), Mouse.None);
            return true;
        }

        if (binding is MouseBindingSource mouseBinding)
        {
            spec = new BindingSpec(BindingKind.Mouse, Key.None, mouseBinding.Control);
            return true;
        }

        spec = None;
        return false;
    }

    internal static bool TryFromKeyOrMouseBinding(
        InputHandler.KeyOrMouseBinding binding,
        out BindingSpec spec)
    {
        if (binding.Key != Key.None)
        {
            spec = new BindingSpec(BindingKind.Key, binding.Key, Mouse.None);
            return true;
        }

        if (binding.Mouse != Mouse.None)
        {
            spec = new BindingSpec(BindingKind.Mouse, Key.None, binding.Mouse);
            return true;
        }

        spec = None;
        return false;
    }
}

internal sealed class ComboDefinition
{
    internal ComboDefinition(
        string id,
        string label,
        BuiltInComboAction directAction,
        params HeroActionButton[] actions)
    {
        Id = id;
        Label = label;
        DirectAction = directAction;
        Actions = actions;
    }

    internal string Id { get; }

    internal string Label { get; }

    internal BuiltInComboAction DirectAction { get; }

    internal IReadOnlyList<HeroActionButton> Actions { get; }
}

internal enum BuiltInComboAction
{
    UpAttack,
    DownAttack,
    LeftAttack,
    RightAttack,
    UpSkill,
    DownSkill,
    DownDash,
    UpHeal,
}

internal sealed class BindingStore
{
    internal static readonly HeroActionButton[] SecondaryActions =
    {
        HeroActionButton.UP,
        HeroActionButton.LEFT,
        HeroActionButton.DOWN,
        HeroActionButton.RIGHT,
        HeroActionButton.JUMP,
        HeroActionButton.QUICK_MAP,
        HeroActionButton.ATTACK,
        HeroActionButton.SUPER_DASH,
        HeroActionButton.DASH,
        HeroActionButton.DREAM_NAIL,
        HeroActionButton.CAST,
        HeroActionButton.QUICK_CAST,
        HeroActionButton.INVENTORY,
        HeroActionButton.TAUNT,
        HeroActionButton.INVENTORY_MAP,
        HeroActionButton.INVENTORY_JOURNAL,
        HeroActionButton.INVENTORY_TOOLS,
        HeroActionButton.INVENTORY_QUESTS,
    };

    internal static readonly ComboDefinition[] ComboDefinitions =
    {
        new("UpAttack", "Up + Attack", BuiltInComboAction.UpAttack, HeroActionButton.UP, HeroActionButton.ATTACK),
        new("DownAttack", "Down + Attack", BuiltInComboAction.DownAttack, HeroActionButton.DOWN, HeroActionButton.ATTACK),
        new("LeftAttack", "Left + Attack", BuiltInComboAction.LeftAttack, HeroActionButton.LEFT, HeroActionButton.ATTACK),
        new("RightAttack", "Right + Attack", BuiltInComboAction.RightAttack, HeroActionButton.RIGHT, HeroActionButton.ATTACK),
        new("UpSkill", "Up + Skill", BuiltInComboAction.UpSkill, HeroActionButton.UP, HeroActionButton.QUICK_CAST),
        new("DownSkill", "Down + Skill", BuiltInComboAction.DownSkill, HeroActionButton.DOWN, HeroActionButton.QUICK_CAST),
        new("DownDash", "Down + Dash", BuiltInComboAction.DownDash, HeroActionButton.DOWN, HeroActionButton.DASH),
        new("UpHeal", "Up + Heal", BuiltInComboAction.UpHeal, HeroActionButton.UP, HeroActionButton.CAST),
    };

    private static readonly MethodInfo HardRemoveBinding =
        AccessTools.Method(typeof(PlayerAction), "HardRemoveBinding") ??
        throw new MissingMethodException(typeof(PlayerAction).FullName, "HardRemoveBinding");

    private readonly Dictionary<HeroActionButton, ConfigEntry<string>> secondaryEntries = new();

    private readonly Dictionary<string, ConfigEntry<string>> comboEntries = new(StringComparer.Ordinal);

    private readonly Dictionary<string, ConfigEntry<string>> externalEntries = new(StringComparer.Ordinal);

    private readonly List<ActiveBinding> activeBindings = new();

    private readonly ConfigFile config;
    private readonly ConfigEntry<bool> shortcutOnlySkills;

    private bool suppressChangeEvents;

    internal BindingStore(ConfigFile config)
    {
        this.config = config;
        shortcutOnlySkills = config.Bind("Keyboard Options", "ShortcutOnlyDirectionalSkills", false,
            "Use dedicated shortcuts for bound skill directions. A keyboard or mouse skill press uses the neutral slot for those directions.");
        shortcutOnlySkills.SettingChanged += (_, _) =>
        {
            if (!suppressChangeEvents) Changed?.Invoke();
        };
        foreach (HeroActionButton action in SecondaryActions)
        {
            ConfigEntry<string> entry = config.Bind(
                "Secondary Keyboard Bindings",
                action.ToString(),
                string.Empty,
                "Additional keyboard or mouse binding managed by Better Bindings.");
            entry.SettingChanged += OnBindingChanged;
            secondaryEntries[action] = entry;
        }

        foreach (ComboDefinition combo in ComboDefinitions)
        {
            ConfigEntry<string> entry = config.Bind(
                "Combination Shortcuts",
                combo.Id,
                string.Empty,
                $"Single key that triggers {combo.Label}.");
            entry.SettingChanged += OnBindingChanged;
            comboEntries[combo.Id] = entry;
        }

        config.Save();
    }

    internal event Action? Changed;

    internal bool ShortcutOnlySkills
    {
        get => shortcutOnlySkills.Value;
        set => shortcutOnlySkills.Value = value;
    }

    internal AttackToolBinding ResolveSkillSlot(AttackToolBinding requested, BindingSourceType source)
    {
        if (!ShortcutOnlySkills || source is not (BindingSourceType.KeyBindingSource or BindingSourceType.MouseBindingSource))
            return requested;

        return requested switch
        {
            AttackToolBinding.Up when !GetCombo("UpSkill").IsNone => AttackToolBinding.Neutral,
            AttackToolBinding.Down when !GetCombo("DownSkill").IsNone => AttackToolBinding.Neutral,
            _ => requested,
        };
    }

    internal BindingSpec GetSecondary(HeroActionButton action)
    {
        return secondaryEntries.TryGetValue(action, out ConfigEntry<string> entry) &&
               BindingSpec.TryParse(entry.Value, out BindingSpec spec)
            ? spec
            : BindingSpec.None;
    }

    internal bool TryGetSecondary(PlayerAction action, out BindingSpec spec)
    {
        InputHandler inputHandler = ManagerSingleton<InputHandler>.Instance;
        if (inputHandler != null)
        {
            foreach (HeroActionButton actionButton in SecondaryActions)
            {
                if (ReferenceEquals(inputHandler.ActionButtonToPlayerAction(actionButton), action))
                {
                    spec = GetSecondary(actionButton);
                    return !spec.IsNone;
                }
            }
        }

        spec = BindingSpec.None;
        return false;
    }

    internal BindingSpec GetCombo(string id)
    {
        return comboEntries.TryGetValue(id, out ConfigEntry<string> entry) &&
               BindingSpec.TryParse(entry.Value, out BindingSpec spec)
            ? spec
            : BindingSpec.None;
    }

    internal BindingSpec GetExternal(string storageKey)
    {
        return externalEntries.TryGetValue(storageKey, out ConfigEntry<string> entry) &&
               BindingSpec.TryParse(entry.Value, out BindingSpec spec)
            ? spec
            : BindingSpec.None;
    }

    internal void SetSecondary(HeroActionButton action, BindingSpec spec)
    {
        if (secondaryEntries.TryGetValue(action, out ConfigEntry<string> entry))
        {
            SetBindingWithSwap(entry, spec);
        }
    }

    internal void SetCombo(string id, BindingSpec spec)
    {
        if (comboEntries.TryGetValue(id, out ConfigEntry<string> entry))
        {
            SetBindingWithSwap(entry, spec);
        }
    }

    internal void SetExternal(string storageKey, BindingSpec spec)
    {
        if (externalEntries.TryGetValue(storageKey, out ConfigEntry<string> entry))
        {
            SetBindingWithSwap(entry, spec);
        }
    }

    private void SetBindingWithSwap(ConfigEntry<string> target, BindingSpec newBinding)
    {
        BindingSpec oldBinding = BindingSpec.TryParse(target.Value, out BindingSpec parsed)
            ? parsed
            : BindingSpec.None;
        if (oldBinding.SameAs(newBinding))
        {
            return;
        }

        List<PrimaryBindingConflict> primaryConflicts = new();
        List<ConfigEntry<string>> managedConflicts = new();
        if (!newBinding.IsNone)
        {
            FindPrimaryConflicts(newBinding, primaryConflicts);
            FindManagedConflicts(target, newBinding, managedConflicts);
        }

        suppressChangeEvents = true;
        try
        {
            RemoveActiveBindings();
            target.Value = newBinding.Serialize();

            bool oldBindingPlaced = false;
            foreach (PrimaryBindingConflict conflict in primaryConflicts)
            {
                HardRemoveBinding.Invoke(
                    conflict.Action,
                    new object[] { conflict.Binding });

                if (!oldBindingPlaced)
                {
                    if (!oldBinding.IsNone)
                    {
                        if (!conflict.Action.AddBinding(oldBinding.CreateStandardBindingSource()))
                        {
                            throw new InvalidOperationException(
                                $"Could not move the previous binding to action '{conflict.Action.Name}'.");
                        }
                        ClearSecondaryIfSamePrimary(conflict.Action, oldBinding);
                    }

                    oldBindingPlaced = true;
                }
            }

            foreach (ConfigEntry<string> conflict in managedConflicts)
            {
                conflict.Value = oldBindingPlaced
                    ? string.Empty
                    : oldBinding.Serialize();
                oldBindingPlaced = true;
            }

            config.Save();
        }
        finally
        {
            suppressChangeEvents = false;
        }

        ApplyAll();
        Changed?.Invoke();
        if (primaryConflicts.Count > 0)
        {
            UIManager.instance?.uiButtonSkins?.RefreshKeyMappings();
        }
    }

    private static void FindPrimaryConflicts(
        BindingSpec binding,
        ICollection<PrimaryBindingConflict> conflicts)
    {
        InputHandler inputHandler = ManagerSingleton<InputHandler>.Instance;
        if (inputHandler == null)
        {
            return;
        }

        foreach (PlayerAction action in inputHandler.MappableKeyboardActions)
        {
            foreach (BindingSource source in action.Bindings)
            {
                Type sourceType = source.GetType();
                if (sourceType != typeof(KeyBindingSource) &&
                    sourceType != typeof(MouseBindingSource))
                {
                    continue;
                }

                if (BindingSpec.TryFromBinding(source, out BindingSpec primary) &&
                    primary.SameAs(binding))
                {
                    conflicts.Add(new PrimaryBindingConflict(action, source));
                }
            }
        }
    }

    private void FindManagedConflicts(
        ConfigEntry<string> target,
        BindingSpec binding,
        ICollection<ConfigEntry<string>> conflicts)
    {
        foreach (ConfigEntry<string> entry in EnumerateManagedEntries())
        {
            if (!ReferenceEquals(entry, target) &&
                BindingSpec.TryParse(entry.Value, out BindingSpec existing) &&
                existing.SameAs(binding))
            {
                conflicts.Add(entry);
            }
        }
    }

    private void ClearSecondaryIfSamePrimary(PlayerAction action, BindingSpec primary)
    {
        InputHandler inputHandler = ManagerSingleton<InputHandler>.Instance;
        if (inputHandler == null)
        {
            return;
        }

        foreach ((HeroActionButton actionButton, ConfigEntry<string> entry) in secondaryEntries)
        {
            if (ReferenceEquals(inputHandler.ActionButtonToPlayerAction(actionButton), action) &&
                BindingSpec.TryParse(entry.Value, out BindingSpec secondary) &&
                secondary.SameAs(primary))
            {
                entry.Value = string.Empty;
                return;
            }
        }
    }

    private IEnumerable<ConfigEntry<string>> EnumerateManagedEntries()
    {
        foreach (ConfigEntry<string> entry in secondaryEntries.Values)
        {
            yield return entry;
        }

        foreach (ConfigEntry<string> entry in comboEntries.Values)
        {
            yield return entry;
        }

        foreach (ConfigEntry<string> entry in externalEntries.Values)
        {
            yield return entry;
        }
    }

    internal void RegisterExternal(ShortcutRegistration registration)
    {
        if (externalEntries.ContainsKey(registration.StorageKey))
        {
            return;
        }

        ConfigEntry<string> entry = config.Bind(
            "External Shortcuts",
            registration.StorageKey,
            string.Empty,
            $"Shortcut registered by {registration.OwnerId}.");
        entry.SettingChanged += OnBindingChanged;
        externalEntries.Add(registration.StorageKey, entry);
    }

    internal bool TryMigrateExternalBinding(
        ShortcutRegistration registration,
        string legacySection,
        string legacyKey)
    {
        if (!externalEntries.TryGetValue(registration.StorageKey, out ConfigEntry<string> destination))
        {
            return false;
        }

        ConfigDefinition legacyDefinition = new(legacySection, legacyKey);
        ConfigEntry<string> legacyEntry = config.Bind(
            legacyDefinition,
            string.Empty,
            new ConfigDescription("Legacy binding migrated through the Better Bindings API."));
        string legacyValue = legacyEntry.Value;
        config.Remove(legacyDefinition);

        BindingSpec spec = BindingSpec.None;
        bool migrated = string.IsNullOrWhiteSpace(destination.Value) &&
                        BindingSpec.TryParse(legacyValue, out spec) &&
                        !spec.IsNone;
        if (migrated)
        {
            destination.Value = spec.Serialize();
        }

        config.Save();
        return migrated;
    }

    internal void ClearSecondaryIfSame(HeroActionButton action, BindingSource binding)
    {
        if (BindingSpec.TryFromBinding(binding, out BindingSpec primary) &&
            GetSecondary(action).SameAs(primary))
        {
            SetSecondary(action, BindingSpec.None);
        }
    }

    internal void ClearAll()
    {
        suppressChangeEvents = true;
        try
        {
            ShortcutOnlySkills = false;
            foreach (ConfigEntry<string> entry in secondaryEntries.Values)
            {
                entry.Value = string.Empty;
            }

            foreach (ConfigEntry<string> entry in comboEntries.Values)
            {
                entry.Value = string.Empty;
            }

            foreach (ConfigEntry<string> entry in externalEntries.Values)
            {
                entry.Value = string.Empty;
            }
        }
        finally
        {
            suppressChangeEvents = false;
        }

        ApplyAll();
        Changed?.Invoke();
    }

    internal void ApplyAll()
    {
        InputHandler inputHandler = ManagerSingleton<InputHandler>.Instance;
        if (inputHandler == null || inputHandler.inputActions == null)
        {
            return;
        }

        RemoveActiveBindings();

        foreach ((HeroActionButton actionButton, ConfigEntry<string> entry) in secondaryEntries)
        {
            if (BindingSpec.TryParse(entry.Value, out BindingSpec spec) && !spec.IsNone)
            {
                AddManagedBinding(inputHandler.ActionButtonToPlayerAction(actionButton), spec);
            }
        }

    }

    private void AddManagedBinding(PlayerAction? action, BindingSpec spec)
    {
        if (action == null)
        {
            return;
        }

        BindingSource binding = spec.CreateBindingSource();
        if (action.AddBinding(binding))
        {
            activeBindings.Add(new ActiveBinding(action, binding));
        }
    }

    private void RemoveActiveBindings()
    {
        foreach (ActiveBinding activeBinding in activeBindings)
        {
            HardRemoveBinding.Invoke(activeBinding.Action, new object[] { activeBinding.Binding });
        }

        activeBindings.Clear();
    }

    private void OnBindingChanged(object sender, EventArgs eventArgs)
    {
        if (suppressChangeEvents)
        {
            return;
        }

        ApplyAll();
        Changed?.Invoke();
    }

    private sealed class PrimaryBindingConflict
    {
        internal PrimaryBindingConflict(PlayerAction action, BindingSource binding)
        {
            Action = action;
            Binding = binding;
        }

        internal PlayerAction Action { get; }

        internal BindingSource Binding { get; }
    }

    private sealed class ActiveBinding
    {
        internal ActiveBinding(PlayerAction action, BindingSource binding)
        {
            Action = action;
            Binding = binding;
        }

        internal PlayerAction Action { get; }

        internal BindingSource Binding { get; }
    }
}

internal sealed class ManagedKeyBindingSource : KeyBindingSource
{
    internal ManagedKeyBindingSource(Key key)
        : base(key)
    {
    }

    public override bool Equals(BindingSource other)
    {
        return ReferenceEquals(this, other);
    }

    public override bool Equals(object other)
    {
        return ReferenceEquals(this, other);
    }

    public override int GetHashCode()
    {
        return RuntimeHelpers.GetHashCode(this);
    }
}

internal sealed class ManagedMouseBindingSource : MouseBindingSource
{
    internal ManagedMouseBindingSource(Mouse mouse)
        : base(mouse)
    {
    }

    public override bool Equals(BindingSource other)
    {
        return ReferenceEquals(this, other);
    }

    public override bool Equals(object other)
    {
        return ReferenceEquals(this, other);
    }

    public override int GetHashCode()
    {
        return RuntimeHelpers.GetHashCode(this);
    }
}
