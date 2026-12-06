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
    public const string PluginVersion = "0.8.0";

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

        BuiltInComboRuntime.Update();
        ExternalShortcutRuntime.Update();
    }

    private void OnHeroActionsUpdated(HeroActions _)
    {
        Bindings.ApplyAll();
        KeyboardMenuInjector.RefreshActiveMenu();
    }
}
