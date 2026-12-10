# Agent Skill — Module Lifecycle

Applies to: `Blish_HUD.Modules.Module` (abstract, `IDisposable`)
Override methods: `Initialize`, `DefineSettings`, `LoadAsync`, `Update`, `Unload`, `OnModuleLoaded`, `GetSettingsView`

## 1. Lifecycle order

```
Construct ([ImportingConstructor])
    → Initialize()                  [sync; blocks update/render]
    → DefineSettings(settings)      [during Initialize]
    → LoadAsync()                   [async; when first enabled]
    → OnModuleLoaded(e)             [after LoadAsync; MUST call base]
    → Update(gameTime)              [every frame while enabled]
    → Unload()                      [when disabled/unloaded]
```

## 2. Initialize() — sync, minimal work

Runs during `DoInitialize()`, before load. Blocks the update/render loop.

Typical `BlishHud-Mounts` work:
- List `ref/` mount PNGs; `ExtractFile` each to `thingsDirectory`
- Build `_thingImageFiles` list
- Create `TextureCache`
- `LoadSkyLakesFromJson()` (reads `SkyLakes.json` via `ContentsManager.GetFileStream`)
- Register `GameService.Gw2Mumble.PlayerCharacter.IsInCombatChanged`
- Build `TabbedWindow2` settings window (parented to `SpriteScreen`) with tabs
- Instantiate `DebugControl`

**Do not** load large resources or call APIs here — use `LoadAsync`.

## 3. DefineSettings(SettingCollection settings) — all settings

Define every setting, wire all `SettingChanged` events, build:
- `_things` collection (all `Thing` instances)
- `ContextualRadialSettings` (ordered 0–99, with `Default` at 99)
- `UserDefinedRadialSettings`
- `IconThingSettings`
- Run migrations gated by `_settingsLastRunMigrationVersion`

**Do not** do heavy work here either — it's still during initialization.

## 4. LoadAsync() — async resource loading

```csharp
protected override async Task LoadAsync()
{
    await LoadTheThings();  // textures, web data
}
```

Called when the module is first enabled. Use for anything async (API calls, large texture loads).

## 5. Update(GameTime gameTime) — every frame

Blocks update + render together. Keep work minimal.

`BlishHud-Mounts` patterns:
- `_helper.UpdatePlayerGlidingOrFalling(gameTime)`
- Poll `_settingDefaultMountBinding.Value.IsTriggering` for tap/hold
- Fire-and-forget async with `#pragma warning disable CS4014`
- Show/hide draw controls based on `ShouldShowModule()`
- Hide radial when keybind released or module shouldn't show

```csharp
#pragma warning disable CS4014
_ = _helper.DoRangedThing().ContinueWith(t => { ... });
#pragma warning restore CS4014
```

## 6. Unload() — dispose and unsubscribe everything

Modules are enabled/disabled many times per session. Reverse ALL setup work:

```csharp
protected override void Unload()
{
    _skyLakes?.Clear();
    _debug?.Dispose();
    foreach (var drawIcons in _drawIcons) drawIcons.Dispose();
    _radial?.Dispose();

    foreach (var t in _things)
    {
        t.KeybindingSetting.SettingChanged -= UpdateSettings;
        t.ImageFileNameSetting.SettingChanged -= UpdateSettings;  // note: bug in repo uses +=
        t.DisposeCornerIcon();
    }

    // unsubscribe every SettingChanged event
    _settingDisplayMountQueueing.SettingChanged -= UpdateSettings;
    // ...
}
```

**Critical bug in repo:** `t.ImageFileNameSetting.SettingChanged += UpdateSettings;` in `Unload` should be `-=`. This leaks subscriptions.

Dispose: controls, textures you own, `CornerIcon`s, `DebugControl`. Clear lists. Unsubscribe ALL events.

## 7. OnModuleLoaded(EventArgs e) — post-load setup

Called after `LoadAsync()`. **Must** call `base.OnModuleLoaded(e)` at the end so the `ModuleLoaded` event fires.

Good for:
- Registering `DebugControl` entries (live debug overlays)
- Fire-and-forget API checks (`IsCombatLaunchUnlockedAsync`)
- `DrawUI()` — build radial, icons, info panel

## 8. GetSettingsView() — settings UI

Returns the `IView` shown in the module settings area. Default is auto-generated `SettingsView`. `BlishHud-Mounts` returns a `DummySettingsView` that opens the custom `TabbedWindow2`.

## 9. Constructor rules

- Minimal work only
- No resource loading, no API calls, no UI
- Instantiate lightweight helpers (`DebugControl`, `Helper`)
- `base(moduleParameters)` must be called

## 10. Reference implementations

- `Module.cs` — complete lifecycle: `Initialize` (lines 108–236), `DefineSettings` (422–542), `LoadAsync` (not overridden explicitly; resources loaded in `Initialize`), `Update` (591–680), `Unload` (693–723), `OnModuleLoaded` (556–589), `GetSettingsView` (544–553)
- `Controls/DrawRadial.cs` — `Shown`/`Hidden` semaphore-guarded
- `Helper.cs` — `IsCombatLaunchUnlockedAsync()` called from `OnModuleLoaded`

## 11. Common pitfalls

- **Heavy work in constructor/Initialize/Update**: blocks Blish HUD; causes hangs/crashes. Move to `LoadAsync` or background threads.
- **Not calling `base.OnModuleLoaded(e)`**: `ModuleLoaded` event never fires.
- **Memory leaks in Unload**: forgetting to dispose controls/textures or unsubscribe `SettingChanged` events.
- **`+=` instead of `-=` in Unload**: doubles subscriptions (see repo bug on `ImageFileNameSetting`).
- **Calling API in constructor**: Blish HUD not ready yet; `Gw2ApiManager` may not be functional.
- **Not setting `Instance = null`**: static references prevent GC after unload.