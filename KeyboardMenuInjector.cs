using System;
using System.Collections.Generic;
using GlobalEnums;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace BetterBindings;

internal static class KeyboardMenuInjector
{
    private static BetterBindingsMenuController? activeController;

    internal static BetterBindingsMenuController Ensure(UIButtonSkins skins)
    {
        BetterBindingsMenuController controller =
            skins.mappableKeyboardButtons.GetComponent<BetterBindingsMenuController>();
        if (controller == null)
        {
            controller = skins.mappableKeyboardButtons.gameObject.AddComponent<BetterBindingsMenuController>();
            controller.Initialize(skins);
        }

        activeController = controller;
        return controller;
    }

    internal static void RefreshActiveMenu()
    {
        if (activeController != null)
        {
            activeController.RefreshBindings();
        }
    }

    internal static void RebuildActiveAdvancedMenu()
    {
        if (activeController != null)
        {
            activeController.RebuildAdvancedRows();
        }
    }
}

public sealed class BetterBindingsMenuController : MonoBehaviour
{
    private const float KeymapSpacing = 154f;

    private readonly List<MappableKey> standardRows = new();

    private readonly List<SecondaryBindingSlot> secondarySlots = new();

    private readonly List<ComboBindingRow> comboRows = new();

    private readonly Dictionary<MappableKey, SecondaryBindingSlot> slotByRow = new();

    private readonly Dictionary<MappableKey, Navigation> originalNavigation = new();

    private UIButtonSkins skins = null!;

    private RectTransform container = null!;

    private MenuButton defaultsButton = null!;

    private MenuButton applyButton = null!;

    private MenuButton advancedButton = null!;

    private Text advancedButtonText = null!;

    private Selectable standardFooterUp = null!;

    private GameObject rowTemplate = null!;

    private bool initialized;

    private bool advancedView;

    internal void Initialize(UIButtonSkins buttonSkins)
    {
        if (initialized)
        {
            return;
        }

        skins = buttonSkins;
        container = buttonSkins.mappableKeyboardButtons;
        standardRows.AddRange(container.GetComponentsInChildren<MappableKey>(true));
        if (standardRows.Count == 0)
        {
            throw new InvalidOperationException("The keyboard menu contains no MappableKey rows.");
        }

        CreateRowTemplate(standardRows[0]);
        CreateSecondarySlots();
        CreateAdvancedToggle();
        CreateAdvancedRows();
        ConfigureStandardNavigation();
        ConfigureCombinationNavigation();

        Plugin.Instance.Bindings.Changed += RefreshBindings;
        initialized = true;
        ShowStandardView(selectFirst: false);
        RefreshBindings();
    }

    private void OnDestroy()
    {
        if (Plugin.Instance != null)
        {
            Plugin.Instance.Bindings.Changed -= RefreshBindings;
        }
    }

    internal void ShowStandardView(bool selectFirst)
    {
        if (!initialized)
        {
            return;
        }

        advancedView = false;
        foreach (MappableKey row in standardRows)
        {
            row.gameObject.SetActive(true);
        }

        foreach (ComboBindingRow row in comboRows)
        {
            row.gameObject.SetActive(false);
        }

        SetAdvancedButtonLabel(MenuLocalizer.AdvancedButtonLabel);
        SetFooterNavigation(standardFooterUp);
        RebuildLayout();
        if (selectFirst && standardRows.Count > 0)
        {
            EventSystem.current?.SetSelectedGameObject(standardRows[0].gameObject);
        }
    }

    internal void RefreshBindings()
    {
        if (!initialized)
        {
            return;
        }

        foreach (SecondaryBindingSlot slot in secondarySlots)
        {
            slot.Refresh();
        }

        foreach (ComboBindingRow row in comboRows)
        {
            row.Refresh();
        }

        SetAdvancedButtonLabel(
            advancedView ? MenuLocalizer.StandardButtonLabel : MenuLocalizer.AdvancedButtonLabel);
    }

    internal void RebuildAdvancedRows()
    {
        if (!initialized)
        {
            return;
        }

        BindingCapture.Cancel();
        foreach (ComboBindingRow row in comboRows)
        {
            Object.DestroyImmediate(row.gameObject);
        }
        comboRows.Clear();

        CreateAdvancedRows();
        ConfigureCombinationNavigation();
        foreach (ComboBindingRow row in comboRows)
        {
            row.gameObject.SetActive(advancedView);
        }

        SetFooterNavigation(advancedView ? comboRows[^1] : standardFooterUp);
        RebuildLayout();
        RefreshBindings();
    }

    private void ToggleAdvancedView()
    {
        BindingCapture.Cancel();
        if (advancedView)
        {
            ShowStandardView(selectFirst: true);
            return;
        }

        advancedView = true;
        foreach (MappableKey row in standardRows)
        {
            row.gameObject.SetActive(false);
        }

        foreach (ComboBindingRow row in comboRows)
        {
            row.gameObject.SetActive(true);
        }

        SetAdvancedButtonLabel(MenuLocalizer.StandardButtonLabel);
        SetFooterNavigation(comboRows[^1]);
        RebuildLayout();
        if (comboRows.Count > 0)
        {
            EventSystem.current?.SetSelectedGameObject(comboRows[0].gameObject);
        }
    }

    private void CreateSecondarySlots()
    {
        foreach (MappableKey row in standardRows)
        {
            originalNavigation[row] = row.navigation;

            RectTransform primaryRect = row.keymapSprite.rectTransform;
            Vector2 primaryPosition = primaryRect.anchoredPosition;
            GameObject secondaryObject = Object.Instantiate(primaryRect.gameObject, primaryRect.parent, false);
            secondaryObject.name = "BetterBindings Secondary Keymap";

            primaryRect.anchoredPosition = primaryPosition + Vector2.left * KeymapSpacing;
            RectTransform secondaryRect = secondaryObject.GetComponent<RectTransform>();
            secondaryRect.anchoredPosition = primaryPosition;

            Text? actionLabel = row.transform.Find("Input Button Text")?.GetComponent<Text>();
            if (actionLabel != null)
            {
                Vector2 offsetMax = actionLabel.rectTransform.offsetMax;
                actionLabel.rectTransform.offsetMax = new Vector2(-300f, offsetMax.y);
            }

            Image image = secondaryObject.GetComponent<Image>();
            Text text = secondaryObject.GetComponentInChildren<Text>(true);
            SecondaryBindingSlot slot = secondaryObject.AddComponent<SecondaryBindingSlot>();
            slot.Initialize(skins, row.actionButtonType, image, text);

            secondarySlots.Add(slot);
            slotByRow[row] = slot;
        }
    }

    private void CreateRowTemplate(MappableKey template)
    {
        rowTemplate = Object.Instantiate(template.gameObject, container, false);
        rowTemplate.name = "BetterBindings Advanced Row Template";
        rowTemplate.SetActive(false);
    }

    private void CreateAdvancedRows()
    {
        foreach (ComboDefinition definition in BindingStore.ComboDefinitions)
        {
            ComboBindingRow row = CreateAdvancedRow(definition.Id, out Text actionLabel, out Image bindingImage, out Text bindingText);
            row.Initialize(skins, definition, actionLabel, bindingImage, bindingText);
            comboRows.Add(row);
        }

        foreach (ShortcutRegistration registration in BetterBindingsApi.GetRegistrations())
        {
            ComboBindingRow row = CreateAdvancedRow(
                registration.StorageKey,
                out Text actionLabel,
                out Image bindingImage,
                out Text bindingText);
            row.Initialize(skins, registration, actionLabel, bindingImage, bindingText);
            comboRows.Add(row);
        }
    }

    private ComboBindingRow CreateAdvancedRow(
        string id,
        out Text actionLabel,
        out Image bindingImage,
        out Text bindingText)
    {
        GameObject clone = Object.Instantiate(rowTemplate, container, false);
        clone.name = $"BetterBindings {id}";
        clone.SetActive(false);

        MappableKey clonedMappable = clone.GetComponent<MappableKey>();
        CancelAction cancelAction = clonedMappable.cancelAction;
        Animator leftCursor = clonedMappable.leftCursor;
        Animator rightCursor = clonedMappable.rightCursor;
        Animator selectHighlight = clonedMappable.selectHighlight;
        Animator descriptionText = clonedMappable.descriptionText;
        VibrationDataAsset submitVibration = clonedMappable.menuSubmitVibration;
        VibrationDataAsset cancelVibration = clonedMappable.menuCancelVibration;
        bool playSubmitSound = clonedMappable.playSubmitSound;
        Object.DestroyImmediate(clonedMappable);

        actionLabel = clone.transform.Find("Input Button Text").GetComponent<Text>();
        foreach (MonoBehaviour behaviour in actionLabel.GetComponents<MonoBehaviour>())
        {
            if (behaviour is AutoLocalizeTextUI)
            {
                Object.DestroyImmediate(behaviour);
            }
        }
        actionLabel.resizeTextForBestFit = true;
        actionLabel.resizeTextMinSize = 18;
        actionLabel.resizeTextMaxSize = actionLabel.fontSize;
        Vector2 comboLabelOffsetMax = actionLabel.rectTransform.offsetMax;
        actionLabel.rectTransform.offsetMax = new Vector2(-155f, comboLabelOffsetMax.y);

        Transform keymap = clone.transform.Find("Keymap");
        bindingImage = keymap.GetComponent<Image>();
        bindingText = keymap.GetComponentInChildren<Text>(true);

        ComboBindingRow row = clone.AddComponent<ComboBindingRow>();
        row.cancelAction = cancelAction;
        row.leftCursor = leftCursor;
        row.rightCursor = rightCursor;
        row.selectHighlight = selectHighlight;
        row.descriptionText = descriptionText;
        row.menuSubmitVibration = submitVibration;
        row.menuCancelVibration = cancelVibration;
        row.playSubmitSound = playSubmitSound;
        return row;
    }

    private void CreateAdvancedToggle()
    {
        Transform keyboardScreen = container.parent.parent;
        Transform controls = keyboardScreen.Find("Controls");
        defaultsButton = controls.Find("DefaultsButton").GetComponent<MenuButton>();
        applyButton = controls.Find("ApplyButton").GetComponent<MenuButton>();
        standardFooterUp = defaultsButton.navigation.selectOnUp;

        GameObject clone = Object.Instantiate(defaultsButton.gameObject, controls, false);
        clone.name = "BetterBindings Advanced Toggle";
        foreach (EventTrigger trigger in clone.GetComponents<EventTrigger>())
        {
            Object.DestroyImmediate(trigger);
        }

        advancedButton = clone.GetComponent<MenuButton>();
        advancedButton.OnSubmitPressed = new UnityEvent();
        advancedButton.OnSubmitPressed.AddListener(ToggleAdvancedView);
        advancedButtonText = clone.GetComponentInChildren<Text>(true);
        foreach (MonoBehaviour behaviour in advancedButtonText.GetComponents<MonoBehaviour>())
        {
            if (behaviour is AutoLocalizeTextUI)
            {
                Object.DestroyImmediate(behaviour);
            }
        }
        advancedButtonText.resizeTextForBestFit = true;
        advancedButtonText.resizeTextMinSize = 20;
        advancedButtonText.resizeTextMaxSize = advancedButtonText.fontSize;

        RectTransform defaultsRect = defaultsButton.GetComponent<RectTransform>();
        RectTransform advancedRect = advancedButton.GetComponent<RectTransform>();
        Vector2 basePosition = defaultsRect.anchoredPosition;
        defaultsRect.anchoredPosition = basePosition + Vector2.left * 300f;
        advancedRect.anchoredPosition = basePosition + Vector2.right * 300f;

        Navigation defaultNavigation = defaultsButton.navigation;
        defaultNavigation.selectOnRight = advancedButton;
        defaultsButton.navigation = defaultNavigation;

        Navigation advancedNavigation = advancedButton.navigation;
        advancedNavigation.mode = Navigation.Mode.Explicit;
        advancedNavigation.selectOnLeft = defaultsButton;
        advancedNavigation.selectOnRight = defaultsButton;
        advancedNavigation.selectOnUp = standardFooterUp;
        advancedNavigation.selectOnDown = applyButton;
        advancedButton.navigation = advancedNavigation;

        Navigation applyNavigation = applyButton.navigation;
        applyNavigation.selectOnUp = defaultsButton;
        applyButton.navigation = applyNavigation;
    }

    private void ConfigureStandardNavigation()
    {
        foreach (MappableKey row in standardRows)
        {
            Navigation oldNavigation = originalNavigation[row];
            SecondaryBindingSlot slot = slotByRow[row];

            Navigation rowNavigation = oldNavigation;
            rowNavigation.selectOnRight = slot;
            if (oldNavigation.selectOnLeft is MappableKey leftRow &&
                leftRow != row &&
                slotByRow.TryGetValue(leftRow, out SecondaryBindingSlot leftSlot))
            {
                rowNavigation.selectOnLeft = leftSlot;
            }
            row.navigation = rowNavigation;

            Navigation slotNavigation = new()
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = row,
                selectOnRight = oldNavigation.selectOnRight,
                selectOnUp = GetParallelSlot(oldNavigation.selectOnUp),
                selectOnDown = GetParallelSlot(oldNavigation.selectOnDown),
            };
            slot.navigation = slotNavigation;
        }
    }

    private Selectable? GetParallelSlot(Selectable selectable)
    {
        return selectable is MappableKey row && slotByRow.TryGetValue(row, out SecondaryBindingSlot slot)
            ? slot
            : selectable;
    }

    private void ConfigureCombinationNavigation()
    {
        for (int index = 0; index < comboRows.Count; index++)
        {
            ComboBindingRow row = comboRows[index];
            int column = index % 2;
            Navigation navigation = new()
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = column == 1 ? comboRows[index - 1] : row,
                selectOnRight = column == 0 && index + 1 < comboRows.Count ? comboRows[index + 1] : row,
                selectOnUp = index >= 2 ? comboRows[index - 2] : advancedButton,
                selectOnDown = index + 2 < comboRows.Count ? comboRows[index + 2] : defaultsButton,
            };
            row.navigation = navigation;
        }

    }

    private void SetFooterNavigation(Selectable selectOnUp)
    {
        Navigation defaultNavigation = defaultsButton.navigation;
        defaultNavigation.selectOnUp = selectOnUp;
        defaultsButton.navigation = defaultNavigation;

        Navigation advancedNavigation = advancedButton.navigation;
        advancedNavigation.selectOnUp = selectOnUp;
        advancedButton.navigation = advancedNavigation;
    }

    private void SetAdvancedButtonLabel(string label)
    {
        advancedButtonText.text = label;
        advancedButtonText.GetComponent<FixVerticalAlign>()?.AlignText();
    }

    private void RebuildLayout()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(container);
        Canvas.ForceUpdateCanvases();
    }
}

[HarmonyPatch(typeof(UIButtonSkins), nameof(UIButtonSkins.ShowCurrentKeyboardMappings))]
internal static class ShowKeyboardMappingsPatch
{
    private static void Prefix(UIButtonSkins __instance)
    {
        KeyboardMenuInjector.Ensure(__instance).ShowStandardView(selectFirst: false);
        Plugin.Instance.Bindings.ApplyAll();
    }

    private static void Postfix()
    {
        BetterBindingsApi.NotifyLanguageChanged();
        KeyboardMenuInjector.RefreshActiveMenu();
    }
}

[HarmonyPatch(typeof(UIButtonSkins), nameof(UIButtonSkins.RefreshKeyMappings))]
internal static class RefreshKeyboardMappingsPatch
{
    private static void Postfix()
    {
        KeyboardMenuInjector.RefreshActiveMenu();
    }
}

[HarmonyPatch(typeof(MappableKey), nameof(MappableKey.OnBindingAdded))]
internal static class PrimaryBindingChangedPatch
{
    private static void Postfix(MappableKey __instance, InControl.BindingSource binding)
    {
        Plugin.Instance.Bindings.ClearSecondaryIfSame(__instance.actionButtonType, binding);
        Plugin.Instance.Bindings.ApplyAll();
        KeyboardMenuInjector.RefreshActiveMenu();
    }
}

[HarmonyPatch(typeof(InputHandler), nameof(InputHandler.ResetDefaultKeyBindings))]
internal static class ResetBetterBindingsPatch
{
    private static void Postfix()
    {
        Plugin.Instance.Bindings.ClearAll();
        KeyboardMenuInjector.RefreshActiveMenu();
    }
}

[HarmonyPatch(typeof(InputHandler), nameof(InputHandler.MapControllerButtons))]
internal static class ControllerRemapPreservesBetterBindingsPatch
{
    private static void Postfix()
    {
        Plugin.Instance.Bindings.ApplyAll();
    }
}

[HarmonyPatch(typeof(GameManager), nameof(GameManager.RefreshLocalization))]
internal static class BetterBindingsLocalizationPatch
{
    private static void Postfix()
    {
        KeyboardMenuInjector.RefreshActiveMenu();
    }
}
