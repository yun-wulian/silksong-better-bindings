using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using TeamCherry.Localization;

namespace BetterBindings;

public static class BetterBindingsApi
{
    private static readonly Regex ValidId = new("^[A-Za-z0-9_.-]+$", RegexOptions.CultureInvariant);

    private static readonly Dictionary<string, ShortcutRegistration> Registered = new(StringComparer.Ordinal);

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
            order);
        Registered.Add(storageKey, registration);
        bindingStore?.RegisterExternal(registration);
        KeyboardMenuInjector.RebuildActiveAdvancedMenu();
        return registration;
    }

    internal static IReadOnlyList<ShortcutRegistration> GetRegistrations()
    {
        return Registered.Values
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
        int order)
    {
        OwnerId = ownerId;
        ShortcutId = shortcutId;
        StorageKey = storageKey;
        DisplayNameProvider = displayNameProvider;
        OnPressed = onPressed;
        CanInvoke = canInvoke;
        Order = order;
    }

    public string OwnerId { get; }

    public string ShortcutId { get; }

    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;
        BetterBindingsApi.Unregister(this);
    }

    internal string StorageKey { get; }

    internal Func<string> DisplayNameProvider { get; }

    internal Action OnPressed { get; }

    internal Func<bool>? CanInvoke { get; }

    internal int Order { get; }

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
    private static readonly Dictionary<string, bool> WasPressed = new(StringComparer.Ordinal);

    internal static void Update()
    {
        if (BindingCapture.IsListening)
        {
            return;
        }

        foreach (ShortcutRegistration registration in BetterBindingsApi.GetRegistrations())
        {
            BindingSpec binding = Plugin.Instance.Bindings.GetExternal(registration.StorageKey);
            bool isPressed = !binding.IsNone && binding.IsPressed();
            bool wasPressed = WasPressed.TryGetValue(registration.StorageKey, out bool previous) && previous;
            WasPressed[registration.StorageKey] = isPressed;
            if (!isPressed || wasPressed)
            {
                continue;
            }

            try
            {
                if (registration.CanInvoke == null || registration.CanInvoke())
                {
                    registration.OnPressed();
                }
            }
            catch (Exception exception)
            {
                Plugin.Log.LogError($"Shortcut callback '{registration.StorageKey}' failed: {exception}");
            }
        }
    }

    internal static void Remove(string storageKey)
    {
        WasPressed.Remove(storageKey);
    }
}
