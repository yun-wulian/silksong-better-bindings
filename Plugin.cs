using System.Reflection;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using InControl;

namespace BetterBindings;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "modcraft.silksong.better-bindings";
    public const string PluginName = "Better Bindings";
    public const string PluginVersion = "0.9.0";

    internal static Plugin Instance { get; private set; } = null!;

    internal static ManualLogSource Log { get; private set; } = null!;

    internal BindingStore Bindings { get; private set; } = null!;

    private Harmony? harmony;

    private void Awake()
    {
        Instance = this;
        Log = Logger;
        Bindings = new BindingStore(Config);
        BetterBindingsApi.Initialize(Bindings);
        InputHandler.OnUpdateHeroActions += OnHeroActionsUpdated;

        harmony = new Harmony(PluginGuid);
        harmony.PatchAll(Assembly.GetExecutingAssembly());
        Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
    }

    private void OnDestroy()
    {
        BuiltInComboRuntime.Shutdown();
        InputHandler.OnUpdateHeroActions -= OnHeroActionsUpdated;
        harmony?.UnpatchSelf();
    }

    private void Start()
    {
        DirectionalSkillInput.Install(harmony!);
    }

    private void Update()
    {
        if (!InputManager.IsSetup) return;

        BuiltInComboRuntime.Ensure(Bindings);
        ExternalShortcutRuntime.Update();
    }

    private void OnDisable()
    {
        BuiltInComboRuntime.Shutdown();
        ExternalShortcutRuntime.CancelHolds();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            BuiltInComboRuntime.Current?.SuspendInput();
            ExternalShortcutRuntime.CancelHolds();
        }
    }

    private void OnHeroActionsUpdated(HeroActions _)
    {
        Bindings.ApplyAll();
        KeyboardMenuInjector.RefreshActiveMenu();
    }
}
