using System;
using System.Collections.Generic;
using GlobalEnums;
using InControl;
using TeamCherry.Localization;

namespace BetterBindings;

internal static class MenuLocalizer
{
    internal static string AdvancedButtonLabel => CurrentLanguage switch
    {
        SupportedLanguages.FR => "Avancé",
        SupportedLanguages.DE => "Erweitert",
        SupportedLanguages.ZH => "高级",
        SupportedLanguages.ZH_TW => "進階",
        SupportedLanguages.ES => "Avanzado",
        SupportedLanguages.KO => "고급",
        SupportedLanguages.JA => "詳細",
        SupportedLanguages.IT => "Avanzate",
        SupportedLanguages.PT => "Avançado",
        SupportedLanguages.RU => "Расширенные",
        _ => "Advanced",
    };

    internal static string StandardButtonLabel => CurrentLanguage switch
    {
        SupportedLanguages.FR => "Standard",
        SupportedLanguages.DE => "Standard",
        SupportedLanguages.ZH => "基础",
        SupportedLanguages.ZH_TW => "基礎",
        SupportedLanguages.ES => "Estándar",
        SupportedLanguages.KO => "기본",
        SupportedLanguages.JA => "基本",
        SupportedLanguages.IT => "Standard",
        SupportedLanguages.PT => "Padrão",
        SupportedLanguages.RU => "Обычные",
        _ => "Standard",
    };

    internal static string GetAdvancedBindingLabel(ComboDefinition definition)
    {
        if (definition.IsSpecialMove)
        {
            return CurrentLanguage switch
            {
                SupportedLanguages.FR => "Attaque sprintée",
                SupportedLanguages.DE => "Sprintangriff",
                SupportedLanguages.ZH => "冲刺攻击",
                SupportedLanguages.ZH_TW => "衝刺攻擊",
                SupportedLanguages.ES => "Ataque de esprint",
                SupportedLanguages.KO => "질주 공격",
                SupportedLanguages.JA => "ダッシュ攻撃",
                SupportedLanguages.IT => "Attacco in corsa",
                SupportedLanguages.PT => "Ataque em corrida",
                SupportedLanguages.RU => "Атака в рывке",
                _ => "Sprint Attack",
            };
        }

        List<string> labels = new(definition.Actions.Count);
        foreach (HeroActionButton actionButton in definition.Actions)
        {
            labels.Add(GetActionLabel(actionButton));
        }

        return string.Join(" + ", labels);
    }

    private static SupportedLanguages CurrentLanguage
    {
        get
        {
            GameManager gameManager = GameManager.instance;
            return gameManager != null ? gameManager.gameSettings.gameLanguage : SupportedLanguages.EN;
        }
    }

    private static string GetActionLabel(HeroActionButton actionButton)
    {
        string key = actionButton switch
        {
            HeroActionButton.UP => "BUTTON_UP",
            HeroActionButton.DOWN => "BUTTON_DOWN",
            HeroActionButton.LEFT => "BUTTON_LEFT",
            HeroActionButton.RIGHT => "BUTTON_RIGHT",
            _ => GetActionLocalizationKey(actionButton),
        };

        return Language.Get(key, "MainMenu");
    }

    private static string GetActionLocalizationKey(HeroActionButton actionButton)
    {
        InputHandler inputHandler = ManagerSingleton<InputHandler>.Instance;
        PlayerAction action = inputHandler.ActionButtonToPlayerAction(actionButton);
        return inputHandler.ActionButtonLocalizedKey(action);
    }
}
