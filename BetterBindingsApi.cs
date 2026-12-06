using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using GlobalEnums;
using TeamCherry.Localization;

namespace BetterBindings;

public static class BetterBindingsApi
{
    private static readonly Regex ValidId = new("^[A-Za-z0-9_.-]+$", RegexOptions.CultureInvariant);

    private static readonly Dictionary<string, ShortcutRegistration> Registered = new(StringComparer.Ordinal);
    private static ShortcutRegistration[]? orderedRegistrations;

    private static BindingStore? bindingStore;

    public static string CurrentLanguageCode => Language.CurrentLanguage().ToString();

    public static event Action<string>? LanguageChanged;

    public static ShortcutRegistration RegisterShortcut(
        string ownerId,
        string shortcutId,
        IReadOnlyDictionary<string, string> localizedNames,
        Action onPressed,
        Func<bool>? canInvoke = null,
        int order = 0)
    {
        if (localizedNames == null || localizedNames.Count == 0)
        {
            throw new ArgumentException("At least one localized shortcut name is required.", nameof(localizedNames));
        }

        Dictionary<string, string> names = new(localizedNames, StringComparer.OrdinalIgnoreCase);
        return RegisterShortcut(
            ownerId,
            shortcutId,
            () => ResolveLocalizedText(names, shortcutId),
            onPressed,
            canInvoke,
            order);
    }

    public static ShortcutRegistration RegisterShortcut(
        string ownerId,
        string shortcutId,
        Func<string> displayNameProvider,
        Action onPressed,
        Func<bool>? canInvoke = null,
        int order = 0)
    {
        return RegisterShortcutCore(
            ownerId,
            shortcutId,
            displayNameProvider,
            onPressed,
            canInvoke,
            order,
            baseShortcut: null,
            Array.Empty<HeroActionButton>());
    }

    public static ShortcutRegistration RegisterShortcutCombination(
        string ownerId,
        string shortcutId,
        ShortcutRegistration baseShortcut,
        IReadOnlyList<HeroActionButton> modifiers,
        IReadOnlyDictionary<string, string> localizedNames,
        Action onPressed,
        Func<bool>? canInvoke = null,
        int order = 0)
    {
        if (localizedNames == null || localizedNames.Count == 0)
        {
            throw new ArgumentException("At least one localized shortcut name is required.", nameof(localizedNames));
        }

        Dictionary<string, string> names = new(localizedNames, StringComparer.OrdinalIgnoreCase);
        return RegisterShortcutCombination(
            ownerId,
            shortcutId,
            baseShortcut,
            modifiers,
            () => ResolveLocalizedText(names, shortcutId),
            onPressed,
            canInvoke,
            order);
    }

    public static ShortcutRegistration RegisterShortcutCombination(
        string ownerId,
        string shortcutId,
        ShortcutRegistration baseShortcut,
        IReadOnlyList<HeroActionButton> modifiers,
        Func<string> displayNameProvider,
        Action onPressed,
        Func<bool>? canInvoke = null,
        int order = 0)
    {
        if (baseShortcut == null)
        {
            throw new ArgumentNullException(nameof(baseShortcut));
        }
        if (!Registered.TryGetValue(baseShortcut.StorageKey, out ShortcutRegistration currentBase) ||
            !ReferenceEquals(currentBase, baseShortcut))
        {
            throw new InvalidOperationException("The base shortcut must still be registered.");
        }
        if (modifiers == null || modifiers.Count == 0)
        {
            throw new ArgumentException("At least one modifier action is required.", nameof(modifiers));
        }

        HashSet<HeroActionButton> uniqueModifiers = new();
        foreach (HeroActionButton modifier in modifiers)
        {
            if (!uniqueModifiers.Add(modifier))
            {
                throw new ArgumentException("Modifier actions must be unique.", nameof(modifiers));
            }
        }

        return RegisterShortcutCore(
            ownerId,
            shortcutId,
            displayNameProvider,
            onPressed,
            canInvoke,
            order,
            baseShortcut,
            modifiers.ToArray());
    }

    private static ShortcutRegistration RegisterShortcutCore(
        string ownerId,
        string shortcutId,
        Func<string> displayNameProvider,
        Action onPressed,
        Func<bool>? canInvoke,
        int order,
        ShortcutRegistration? baseShortcut,
        IReadOnlyList<HeroActionButton> modifiers)
    {
        ValidateId(ownerId, nameof(ownerId));
        ValidateId(shortcutId, nameof(shortcutId));
        if (displayNameProvider == null)
        {
            throw new ArgumentNullException(nameof(displayNameProvider));
        }
        if (onPressed == null)
        {
            throw new ArgumentNullException(nameof(onPressed));
        }

        string storageKey = $"{ownerId}.{shortcutId}";
        if (Registered.ContainsKey(storageKey))
        {
            throw new InvalidOperationException($"Shortcut '{storageKey}' is already registered.");
        }

        ShortcutRegistration registration = new(
            ownerId,
            shortcutId,
            storageKey,
            displayNameProvider,
            onPressed,
            canInvoke,
            order,
            baseShortcut,
            modifiers);
        Registered.Add(storageKey, registration);
        orderedRegistrations = null;
        bindingStore?.RegisterExternal(registration);
        KeyboardMenuInjector.RebuildActiveAdvancedMenu();
        return registration;
    }

    internal static IReadOnlyList<ShortcutRegistration> GetRegistrations()
    {
        return orderedRegistrations ??= Registered.Values
            .OrderBy(registration => registration.Order)
            .ThenBy(registration => registration.OwnerId, StringComparer.Ordinal)
            .ThenBy(registration => registration.ShortcutId, StringComparer.Ordinal)
            .ToArray();
    }

    public static string ResolveLocalizedText(
        IReadOnlyDictionary<string, string> localizedTexts,
        string fallback)
    {
        if (localizedTexts == null)
        {
            throw new ArgumentNullException(nameof(localizedTexts));
        }

        string language = CurrentLanguageCode;
        if (localizedTexts.TryGetValue(language, out string value) && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        if (localizedTexts.TryGetValue("EN", out value) && !string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        return localizedTexts.Values.FirstOrDefault(text => !string.IsNullOrWhiteSpace(text)) ?? fallback;
    }

    public static bool TryMigrateBinding(
        ShortcutRegistration registration,
        string legacySection,
        string legacyKey)
    {
        if (registration == null)
        {
            throw new ArgumentNullException(nameof(registration));
        }
        if (string.IsNullOrWhiteSpace(legacySection))
        {
            throw new ArgumentException("A legacy configuration section is required.", nameof(legacySection));
        }
        if (string.IsNullOrWhiteSpace(legacyKey))
        {
            throw new ArgumentException("A legacy configuration key is required.", nameof(legacyKey));
        }

        return bindingStore != null &&
               bindingStore.TryMigrateExternalBinding(registration, legacySection, legacyKey);
    }

    internal static void Initialize(BindingStore store)
    {
        bindingStore = store;
        foreach (ShortcutRegistration registration in Registered.Values)
        {
            store.RegisterExternal(registration);
        }
    }

    internal static void Unregister(ShortcutRegistration registration)
    {
        if (Registered.TryGetValue(registration.StorageKey, out ShortcutRegistration current) &&
            ReferenceEquals(current, registration))
        {
            Registered.Remove(registration.StorageKey);
            orderedRegistrations = null;
            ExternalShortcutRuntime.Remove(registration.StorageKey);
            KeyboardMenuInjector.RebuildActiveAdvancedMenu();
        }
    }

    internal static void NotifyLanguageChanged()
    {
        string languageCode = CurrentLanguageCode;
        Delegate[] handlers = LanguageChanged?.GetInvocationList() ?? Array.Empty<Delegate>();
        foreach (Delegate handler in handlers)
        {
            try
            {
                ((Action<string>)handler)(languageCode);
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"LanguageChanged subscriber failed: {exception}");
            }
        }
    }

    private static void ValidateId(string value, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(value) || !ValidId.IsMatch(value))
        {
            throw new ArgumentException(
                "IDs must contain only letters, numbers, dots, underscores, or hyphens.",
                parameterName);
        }
    }
}

public sealed class ShortcutRegistration : IDisposable
{
    private bool disposed;

    internal ShortcutRegistration(
        string ownerId,
        string shortcutId,
        string storageKey,
        Func<string> displayNameProvider,
        Action onPressed,
        Func<bool>? canInvoke,
        int order,
        ShortcutRegistration? baseShortcut,
        IReadOnlyList<HeroActionButton> modifiers)
    {
        OwnerId = ownerId;
        ShortcutId = shortcutId;
        StorageKey = storageKey;
        DisplayNameProvider = displayNameProvider;
        OnPressed = onPressed;
        CanInvoke = canInvoke;
        Order = order;
        BaseShortcut = baseShortcut;
        Modifiers = modifiers;
    }

    public string OwnerId { get; }

    public string ShortcutId { get; }

    // Ended receives true when the gesture is interrupted (for example by rebinding).
    public bool IsHeld => heldSource != null;
    public event Action<bool>? Ended;
    private ShortcutRegistration? heldSource;
    private BindingSpec heldBinding;
    private bool startedInGameplay;

    internal void Press(ShortcutRegistration source, BindingSpec binding, bool gameplay)
    {
        if (ReferenceEquals(heldSource, source)) return;
        if (IsHeld) End(true);
        if (disposed || source.disposed) return;
        heldSource = source;
        heldBinding = binding;
        startedInGameplay = gameplay;
        try { OnPressed(); }
        catch { End(true); throw; }
    }

    internal void UpdateHold(BindingStore store, bool interrupted, bool gameplay)
    {
        if (heldSource == null) return;
        if (interrupted || heldSource.disposed || (startedInGameplay && !gameplay) ||
            !heldBinding.SameAs(store.GetExternal(heldSource.StorageKey))) End(true);
        else if (!heldBinding.IsPressed()) End(false);
    }

    internal void End(bool cancelled)
    {
        if (!IsHeld) return;
        heldSource = null;
        try { Ended?.Invoke(cancelled); }
        catch (Exception error) { Plugin.Log.LogError($"Shortcut end callback '{StorageKey}' failed: {error}"); }
    }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        End(true);
        BetterBindingsApi.Unregister(this);
    }

    internal string StorageKey { get; }

    internal Func<string> DisplayNameProvider { get; }

    internal Action OnPressed { get; }

    internal Func<bool>? CanInvoke { get; }

    internal int Order { get; }

    internal ShortcutRegistration? BaseShortcut { get; }

    internal IReadOnlyList<HeroActionButton> Modifiers { get; }

    internal string GetDisplayName()
    {
        try
        {
            string name = DisplayNameProvider();
            return string.IsNullOrWhiteSpace(name) ? ShortcutId : name;
        }
        catch (Exception exception)
        {
            Plugin.Log.LogError($"Shortcut label provider '{StorageKey}' failed: {exception}");
            return ShortcutId;
        }
    }
}

internal static class ExternalShortcutRuntime
{
    private static readonly Dictionary<string, (BindingSpec binding, bool pressed)> Previous = new(StringComparer.Ordinal);

    private static readonly HashSet<string> PressedThisFrame = new(StringComparer.Ordinal);

    private static readonly Dictionary<string, ShortcutRegistration> SelectedCombinationByBase = new(StringComparer.Ordinal);

    private static readonly HashSet<string> TriggeredCombinations = new(StringComparer.Ordinal);

    internal static void Update()
    {
        IReadOnlyList<ShortcutRegistration> registrations = BetterBindingsApi.GetRegistrations();
        var gm = GameManager.UnsafeInstance;
        bool gameplay = gm && gm.GameState == GameState.PLAYING && !gm.isPaused &&
            !gm.IsInSceneTransition && gm.playerData?.isInventoryOpen != true;
        bool interrupted = BindingCapture.SuppressShortcuts || !UnityEngine.Application.isFocused;
        PressedThisFrame.Clear();
        SelectedCombinationByBase.Clear();
        TriggeredCombinations.Clear();

        foreach (ShortcutRegistration registration in registrations)
        {
            registration.UpdateHold(Plugin.Instance.Bindings, interrupted, gameplay);
            BindingSpec binding = Plugin.Instance.Bindings.GetExternal(registration.StorageKey);
            bool isPressed = !binding.IsNone && binding.IsPressed();
            bool sameBinding = Previous.TryGetValue(registration.StorageKey, out var previous) && previous.binding.SameAs(binding);
            Previous[registration.StorageKey] = (binding, isPressed);
            if (isPressed && sameBinding && !previous.pressed)
            {
                PressedThisFrame.Add(registration.StorageKey);
            }
        }
        if (interrupted) return;

        InputHandler inputHandler = ManagerSingleton<InputHandler>.Instance;
        if (inputHandler != null && inputHandler.inputActions != null)
        {
            foreach (ShortcutRegistration registration in registrations)
            {
                ShortcutRegistration? baseShortcut = registration.BaseShortcut;
                if (baseShortcut == null ||
                    !PressedThisFrame.Contains(baseShortcut.StorageKey) ||
                    !AreModifiersPressed(inputHandler, registration.Modifiers))
                {
                    continue;
                }

                if (!SelectedCombinationByBase.TryGetValue(baseShortcut.StorageKey, out ShortcutRegistration selected) ||
                    registration.Modifiers.Count > selected.Modifiers.Count)
                {
                    SelectedCombinationByBase[baseShortcut.StorageKey] = registration;
                }
            }
        }

        foreach (ShortcutRegistration registration in SelectedCombinationByBase.Values)
        {
            TriggeredCombinations.Add(registration.StorageKey);
        }

        foreach (ShortcutRegistration registration in registrations)
        {
            bool directPress = PressedThisFrame.Contains(registration.StorageKey);
            bool chordPress = TriggeredCombinations.Contains(registration.StorageKey);
            bool consumedByCombination = SelectedCombinationByBase.ContainsKey(registration.StorageKey);
            if (!chordPress && (!directPress || consumedByCombination))
            {
                continue;
            }

            try
            {
                if (registration.CanInvoke == null || registration.CanInvoke())
                {
                    var source = directPress ? registration : registration.BaseShortcut!;
                    registration.Press(source, Plugin.Instance.Bindings.GetExternal(source.StorageKey), gameplay);
                }
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"Shortcut callback '{registration.StorageKey}' failed: {exception}");
            }
        }
    }

    private static bool AreModifiersPressed(
        InputHandler inputHandler,
        IReadOnlyList<HeroActionButton> modifiers)
    {
        foreach (HeroActionButton modifier in modifiers)
        {
            InControl.PlayerAction action = inputHandler.ActionButtonToPlayerAction(modifier);
            if (action == null || !action.IsPressed)
            {
                return false;
            }
        }

        return true;
    }

    internal static void Remove(string storageKey)
    {
        Previous.Remove(storageKey);
    }

    internal static void CancelHolds()
    {
        foreach (var registration in BetterBindingsApi.GetRegistrations()) registration.End(true);
        Previous.Clear();
    }
}
