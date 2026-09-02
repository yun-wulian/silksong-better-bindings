using System.Collections.Generic;
using BepInEx;
using BepInEx.Unity.Mono;
using BetterBindings;
using GlobalEnums;

namespace BetterBindings.ApiExample;

[BepInPlugin("modcraft.silksong.better-bindings-api-example", "Better Bindings API Example", "1.0.0")]
[BepInDependency(PluginGuid)]
public sealed class Plugin : BaseUnityPlugin
{
    private const string PluginGuid = "modcraft.silksong.better-bindings";

    private ShortcutRegistration? registration;

    private void Awake()
    {
        registration = BetterBindingsApi.RegisterShortcut(
            "example.mod",
            "show-status",
            new Dictionary<string, string>
            {
                ["EN"] = "Show Status",
                ["ZH"] = "显示状态",
                ["ZH_TW"] = "顯示狀態",
            },
            () => Logger.LogInfo("The example shortcut was pressed."),
            () => GameManager.instance.GameState == GameState.PLAYING,
            order: 100);
    }

    private void OnDestroy()
    {
        registration?.Dispose();
    }
}
