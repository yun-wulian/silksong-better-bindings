# Better Bindings

Better Bindings extends Silksong's native keyboard binding menu without
replacing `Assembly-CSharp.dll` or editing Unity asset bundles.

## Keyboard menu

- The left keycap is the game's original binding.
- The right keycap is the additional binding managed by this mod.
- An unbound additional slot displays `...`.
- Select or left-click the additional slot to capture a key.
- While capturing, the target keycap turns orange and shows the game's localized
  `Press a key` message.
- Press Escape to cancel and keep the current binding. Backspace clears the
  binding during capture. Right-clicking an additional or advanced binding also clears it.
- Assigning a key that is already used swaps the target slot's previous binding
  into the conflicting slot, matching the native keyboard remapping behavior.
  If the target slot was empty, the conflicting slot becomes unbound.
- Numpad keys use distinct `KP` labels.

Ability unlocks and other in-game action prompts use the same keyboard labels.
When an action has an active additional binding, keyboard prompts display
`primary / additional` in a wide keycap. Controller prompts keep their native
button icons.

## Advanced bindings

The localized `Advanced` button switches the native keyboard menu to additional
shortcuts. The initial set includes directional attacks, up/down skill,
down+dash, and up+heal. Game-specific independent actions are registered by
their owning mods through the public shortcut API.

Just below the Up + Skill and Down + Skill bindings, **Bound directional skills
use shortcut only** lets each assigned direction use its own shortcut. With this
setting on, holding that direction and pressing the regular keyboard or mouse
skill button uses the neutral skill. An unassigned direction and controller
skill presses follow the game's usual selection. The option defaults to off.

Each built-in shortcut has its own InControl action. Native gameplay code reads
its press, hold and release, applies the normal input buffer and cooldown, and
dispatches the requested attack direction or tool slot. A charging tool follows
the button that started it. For the extractor, hold through the charge and
release to stab, or release early to cancel. Up + Heal enters Spell Control
and uses its normal upward-bind / quick-craft checks.

Bindings are stored in BepInEx's generated Better Bindings configuration file
and are reapplied after the game reloads or remaps its input actions.

Direct inventory-page shortcuts validate that their target pane is unlocked and
set that pane as the next inventory view before opening. Locked targets do
nothing instead of falling through to another pane, and the general Inventory
shortcut no longer reuses the last-opened pane.

## Public shortcut API

Other BepInEx plugins can reference `BetterBindings.dll`, declare a dependency
on `modcraft.silksong.better-bindings`, and register an independently bindable
callback:

```csharp
registration = BetterBindingsApi.RegisterShortcut(
    "example.mod",
    "show-status",
    new Dictionary<string, string>
    {
        ["EN"] = "Show Status",
        ["ZH"] = "显示状态",
        ["ZH_TW"] = "顯示狀態",
    },
    ShowStatus,
    canInvoke: () => GameManager.instance.GameState == GameState.PLAYING,
    order: 100);
```

The shortcut is added to the Advanced menu, follows the current game language,
persists its binding, and invokes the callback on the key's pressed edge. Dispose
the returned `ShortcutRegistration` when the owning plugin is unloaded.

`registration.IsHeld` stays true for the accepted gesture. Subscribe to
`registration.Ended` for its release (`false`) or cancellation (`true`, e.g.
after rebinding or losing focus). A modifier combination follows the physical
key that started it even when the modifier is released first.

The localization source is the game's live `Language.CurrentLanguage()` value.
API consumers can also use `BetterBindingsApi.CurrentLanguageCode`, call
`ResolveLocalizedText(...)`, or subscribe to `BetterBindingsApi.LanguageChanged`
for their own UI. Dictionary keys use the game's language codes such as `EN`,
`ZH`, `ZH_TW`, `JA`, and `KO`; missing entries fall back to `EN` and then the
explicit fallback string.

`TryMigrateBinding(...)` lets a mod move a previously stored binding into its
new API-owned shortcut without keeping game-specific migration code inside
Better Bindings.

`RegisterShortcutCombination(...)` creates a shortcut derived from another
registered shortcut plus one or more native hero actions. A combination fires
either from its own optional single-key binding or when its modifier actions are
held as the base shortcut is pressed. A matched combination consumes that press,
so the base shortcut does not fire at the same time.

## Build and install

Set `SILKSONG_GAME_ROOT` to a Hollow Knight: Silksong installation containing
BepInEx 5.4.23.4, then build from the repository root:

```powershell
$env:SILKSONG_GAME_ROOT = 'C:\Program Files (x86)\Steam\steamapps\common\Hollow Knight Silksong'
dotnet build .\BetterBindings.csproj -c Release
```

The successful build copies `BetterBindings.dll` to `BepInEx\plugins`. Pass
`-p:DeployMod=false` to build without installing it. The API consumer example is
under `examples/BetterBindings.ApiExample`.
