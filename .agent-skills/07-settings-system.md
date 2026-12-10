# Agent Skill — Settings System Deep Dive

Applies to: `Blish_HUD.Settings.*`
Namespace: `Blish_HUD.Settings`

## 1. Core types

| Type | Purpose |
|------|---------|
| `SettingEntry<T>` | Typed setting wrapper; `.Value` gets/sets the value |
| `SettingCollection` | Collection of settings; parent for sub-collections |
| `ValueChangedEventArgs<T>` | Event args for `SettingChanged` |
| `SettingsUpdatedEvent` | Custom event class (repo-defined) for cross-setting notification |

## 2. Defining settings

```csharp
_setting = settings.DefineSetting(
    "EntryKey",                     // unique key within collection
    defaultValue,                   // default / initial value
    () => "Display Name",           // localization-friendly display func
    () => "Description");           // hover description func
```

Supported types: `bool`, `float`, `int`, `string`, `enum`, `Point`, `KeyBinding`, `List<int>`, `List<string>`, and any serializable type.

Display/description funcs return `() => string` so they can be localized. For internal-only settings, pass null/omit.

## 3. Sub-collections

```csharp
var appearance = settings.AddSubCollection("Appearance", true); // renderInUi = true
```

- `collectionKey`: unique name
- `renderInUi`: if `true`, auto-renders in the parent `SettingsView`; if `false`, ignored in UI

## 4. SettingEntry modifiers

| Method | Effect |
|--------|--------|
| `SetRange(min, max)` | `int`/`float` — trackbar limits |
| `SetDisabled(true)` | Disables the control in UI |
| `SetValidation(func)` | Returns `false` to reject a new value and restore previous |
| `SetIncluded(values...)` / `SetExcluded(...)` | Enum — restrict available dropdown values |

Example: `_settingMountRadialIconSizeModifier.SetRange(0.05f, 1f);`

## 5. SettingChanged events

Subscribe with typed handlers:

```csharp
_setting.SettingChanged += UpdateSettings;
// overloads for ValueChangedEventArgs<string>, <bool>, <float>, <int>, <Point>, <List<int>>, EventArgs
```

**Critical:** unsubscribe every `SettingChanged` in `Unload()`. Modules are enabled/disabled many times per session; leaked subscriptions = memory leaks + stale callbacks.

```csharp
_setting.SettingChanged -= UpdateSettings;
```

## 6. UndefineSetting (cleanup)

Used in `DeleteFromSettings` for dynamic settings (icon settings, user-defined radials):

```csharp
settingCollection.UndefineSetting("IconThingSettings0Name");
```

## 7. Migration pattern (never change a setting's data type)

```csharp
_settingsLastRunMigrationVersion = settings.DefineSetting("LastRunMigrationVersion", 0);

// ... define settings ...

if (_settingsLastRunMigrationVersion.Value < 1)
{
    MigrateRadialThingSettings(settings);
    MigrateIconThingSettings(settings);
    MigrateAwayFromMount(settings);
    _settingsLastRunMigrationVersion.Value = 1;
}
if (_settingsLastRunMigrationVersion.Value < 2)
{
    MigrateToInfoPanelLocation(settings);
    _settingsLastRunMigrationVersion.Value = 2;
}
```

**Rule:** Never change the data type of an existing setting. Either migrate on launch using a version gate, or introduce a new setting name.

Migration methods read old settings via `settings["KeyName"] as SettingEntry<T>` and copy values into new settings.

## 8. Rendering settings UI

```csharp
var settingsView = new SettingsView(this.ModuleParameters.SettingsManager.ModuleSettings);
settingPanel.Show(settingsView);
```

Auto-rendered by type: `bool` → checkbox, `float`/`int` → trackbar/numeric, `enum` → dropdown.

Override `GetSettingsView()` for a custom layout (BlishHud-Mounts uses a `TabbedWindow2` instead).

## 9. Reference implementations

- `Module.DefineSettings()` — ~40 settings, sub-collections, `SettingChanged` wiring, migrations v1/v2
- `Settings/ThingsSettings.cs` — `ThingsSetting` as `IList<string>` of type full names; `AddThing`/`RemoveThing` reassign to trigger `SettingChanged`
- `Settings/IconThingSettings.cs` — `DeleteFromSettings` calls `UndefineSetting` for every dynamic key
- `Settings/ContextualRadialThingSettings.cs` — radial settings with `ApplyInstantlyIfSingle`, `ApplyInstantlyOnTap`, `UnconditionallyDoAction`
- `Module.Unload()` — unsubscribes every `SettingChanged`

## 10. Common pitfalls

- **Changing a setting's data type**: saved values are discarded/corrupt. Migrate or rename.
- **Not unsubscribing in Unload**: duplicate subscriptions fire after re-enable; stale closures hold references.
- **Missing `SetRange`**: trackbars default to 0–100; may be wrong scale.
- **Forgetting display funcs**: settings show raw keys instead of friendly names.
- **Not version-gating migrations**: migrations run on every load if not guarded by `LastRunMigrationVersion`.