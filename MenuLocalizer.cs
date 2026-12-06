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

    internal static string WaitingForInputLabel =>
        Language.Get("KEYBOARD_PRESSKEY", "MainMenu");

    internal static (string label, string on, string off) DirectionalSkillOption => CurrentLanguage switch
    {
        SupportedLanguages.ZH => ("已绑方向技能仅用独立键", "开", "关"),
        SupportedLanguages.ZH_TW => ("已綁方向技能僅用獨立鍵", "開", "關"),
        SupportedLanguages.FR => ("Compétences assignées : raccourci seul", "Oui", "Non"),
        SupportedLanguages.DE => ("Belegte Richtungsskills nur per Kürzel", "Ein", "Aus"),
        SupportedLanguages.ES => ("Habilidades asignadas solo con atajo", "Sí", "No"),
        SupportedLanguages.KO => ("지정한 방향 기술은 단축키로만", "켜기", "끄기"),
        SupportedLanguages.JA => ("割り当てた方向技は専用キーのみ", "オン", "オフ"),
        SupportedLanguages.IT => ("Abilità assegnate solo con scorciatoia", "Sì", "No"),
        SupportedLanguages.PT => ("Habilidades atribuídas só por atalho", "Sim", "Não"),
        SupportedLanguages.RU => ("Назначенные приёмы только отдельной клавишей", "Вкл.", "Выкл."),
        _ => ("Bound directional skills use shortcut only", "On", "Off"),
    };

    internal static string GetAdvancedBindingLabel(ComboDefinition definition)
    {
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
            return (SupportedLanguages)(int)Language.CurrentLanguage();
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
