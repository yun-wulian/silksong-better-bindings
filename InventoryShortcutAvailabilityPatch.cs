using System;
using System.Reflection;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;

namespace BetterBindings;

[HarmonyPatch(typeof(ListenForInventoryShortcut), nameof(ListenForInventoryShortcut.OnUpdate))]
internal static class InventoryShortcutAvailabilityPatch
{
    private static readonly FieldInfo InventoryPaneListInstanceField =
        AccessTools.Field(typeof(InventoryPaneList), "_instance") ??
        throw new MissingFieldException(typeof(InventoryPaneList).FullName, "_instance");

    private static bool Prefix()
    {
        InputHandler inputHandler = ManagerSingleton<InputHandler>.Instance;
        if (inputHandler == null || inputHandler.inputActions == null)
        {
            return true;
        }

        InventoryPaneList.PaneTypes requestedPane =
            InventoryPaneInput.GetInventoryInputPressed(inputHandler.inputActions);
        if (requestedPane == InventoryPaneList.PaneTypes.None)
        {
            return true;
        }

        InventoryPaneList paneList =
            (InventoryPaneList)InventoryPaneListInstanceField.GetValue(null);
        if (paneList == null)
        {
            return true;
        }

        InventoryPane pane = paneList.GetPane(requestedPane);
        if (pane == null || !pane.IsAvailable)
        {
            return false;
        }

        InventoryPaneList.SetNextOpen(pane.name);
        return true;
    }
}
