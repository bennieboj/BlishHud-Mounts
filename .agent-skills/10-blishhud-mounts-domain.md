# Agent Skill — BlishHud-Mounts Domain Patterns

Applies to: `Manlaan.Mounts.*`, `Mounts.Settings.*`, `Manlaan.Mounts.Controls.*`, `Manlaan.Mounts.Things.*`

This is the reference module (`BlishHud-Mounts` by Manlaan/Bennieboj). It adds mounts, mastery skills, and novelty icons as contextual/user-defined radials, icon rows, and corner icons.

## 1. Thing hierarchy (`Manlaan.Mounts.Things`)

```
Thing (abstract, IEquatable<Thing>)
 └ Mount (abstract)
      ├ Raptor, Springer, Skimmer, Jackal, Griffon, RollerBeetle,
      ├ Warclaw, Skyscale, SiegeTurtle, UnMount
 ├ Fishing, Skiff, JadeBotWaypoint, ScanForRift, SkyscaleLeap,
 ├ SummonConjuredDoorway, Chair, Music, Held, Toy, Tonic
```

### Thing base class members
- `Name`, `DisplayName`, `ImageFileName`
- `KeybindingSetting` (`SettingEntry<KeyBinding>`), `ImageFileNameSetting` (`SettingEntry<string>`)
- `CornerIcon` — GW2 corner icon (`CreateCornerIcon(Texture2D)`, `DisposeCornerIcon()`)
- `QueuedTimestamp` — out-of-combat queue timestamp
- `DoAction(bool unconditionallyDoAction, bool isActionComingFromMouseActionOnModuleUI)` — triggers the keybind; handles combat queueing, later activation, ground targeting
- `IsInUse()`, `IsUsableInCombat()`, `IsGroundTargeted()` — virtual overrides

### Mount
Abstract `Mount : Thing`. Adds `MountType` property. `IsInUse()` returns `PlayerCharacter.CurrentMount == MountType`.

## 2. Settings containers (`Manlaan.Mounts` / `Mounts.Settings`)

```
ThingsSettings (abstract)
 ├ RadialThingSettings (abstract)
 ├   ├ ContextualRadialThingSettings  (name, order, IsApplicable func, tap/hold options)
 ├   └ UserDefinedRadialThingSettings (own keybind, name, callback; always applicable)
 └ IconThingSettings                (name, enabled, corner icons, orientation, location, size, opacity)
```

- `ThingsSettings.ThingsSetting` — `IList<string>` of type full names; `Things` resolves them from `Module._things`; `AvailableThings` filters by `IsAvailable`
- `AddThing`/`RemoveThing` reassign the list (to trigger `SettingChanged`)
- `ContextualRadialThingSettings`: order 0–99, first enabled+applicable wins; `Default` at order 99 is always-applicable fallback
- `IconThingSettings`: up to 5 rows; `Id == 0` is default (can't be removed; corner icons only on default)

## 3. Controls (`Manlaan.Mounts.Controls`)

- `DrawRadial : Container` — radial layout in `PaintBeforeChildren`; action-cam toggle on show/hide; `TriggerSelectedMountAsync()`
- `DrawIcons : Container` — icon row rendering
- `InfoPanel : Container` — draggable panel (OOC queue, later activation, ground target)
- `DrawMouseCursor` — custom cursor overlay
- `DebugControl : Control` — `Add(name, () => string)` live debug entries

## 4. Helper class (`Helper.cs`)

Central orchestration:
- `TriggerKeybind(KeyBinding, WhichKeybindToRun)` — semaphore-guarded key press/release
- `StoreThingForLaterActivation(thing, reason)` / `IsSomethingStoredForLaterActivation()` / `ClearSomethingStoredForLaterActivation()` — per-character delayed mount (character name keyed)
- `GetQueuedThing()` — highest-priority OOC-queued thing
- `DoRangedThing()` — execute stored ground-targeted thing
- `UpdatePlayerGlidingOrFalling(gameTime)` — Z-velocity gliding/falling detection
- `IsCombatLaunchUnlockedAsync()` — GW2 API mastery check (retry loop)
- `IsPlayerMounted() / UnderWater() / OnWaterSurface() / InCombat() / InWvwMap()`
- `GetApplicableContextualRadialThingSettings()` / `GetTriggeredRadialSettings()`

## 5. SkyLake (`SkyLake.cs`)

Per-map underwater data for SotO (where water isn't flat at Z=0):
- `Map` (int map ID), `WaterSurface` (float Z)
- `IsNearby(Vector3 position)`, `IsInWater(Vector3 position)`
- Loaded from `SkyLakes.json` via `ContentsManager.GetFileStream` + `JsonSerializer` with `Vector3Converter`

## 6. Key domain flows

**Radial activation:**
1. User holds module keybind → `Update()` detects hold/tap
2. `DoKeybindActionAsync(KeybindTriggerType.Module)` → `_helper.GetApplicableContextualRadialThingSettings()` (first enabled+applicable by order)
3. If 1 thing + `ApplyInstantlyIfSingle` → do action immediately
4. Else `DrawRadial` shows → user selects angle → `HandleHidden` calls `TriggerSelectedMountAsync()` → `Thing.DoAction()`

**Out-of-combat queueing:**
1. `DoAction()` sees `IsInCombat && !IsUsableInCombat()` → sets `QueuedTimestamp`
2. `Helper.GetQueuedThing()` returns highest-priority queued thing
3. When combat ends (`IsInCombatChanged`), `DoRangedThing()` fires it

**Later activation (after loading screen):**
1. Module hidden while thing in use → `StoreThingForLaterActivation(thing, "ModuleHidden")` keyed by character name
2. Module shown again → `DoThingActionForLaterActivation()` fires it

## 7. Reference files by purpose

| File | Purpose |
|------|---------|
| `Module.cs` | Module class, lifecycle, settings, UI construction, keybind dispatch |
| `Helper.cs` | Key triggering, queuing, later activation, gliding/falling, API checks |
| `TextureCache.cs` | Texture precaching + premultiplied alpha |
| `Things/Thing.cs` | Abstract action base (keybind, corner icon, DoAction) |
| `Things/Mounts/Mount.cs` | Mount base (MountType, IsInUse) |
| `Settings/ThingsSettings.cs` | Things list via type full names |
| `Settings/ContextualRadialThingSettings.cs` | Contextual radial (order, applicable, tap/hold) |
| `Settings/UserDefinedRadialThingSettings.cs` | User radial (own keybind, name) |
| `Settings/IconThingSettings.cs` | Icon rows (position, size, opacity, corner icons) |
| `Controls/DrawRadial.cs` | Radial UI rendering + selection |
| `Controls/DrawIcons.cs` | Icon row UI rendering |
| `Controls/InfoPanel.cs` | Draggable info panel |
| `SkyLake.cs` | SotO underwater map data |

## 8. Common pitfalls

- **`ImageFileNameSetting.SettingChanged += UpdateSettings` in Unload** (line 703 of Module.cs): should be `-=`. This duplicates subscriptions on every reload.
- **Adding a new mount**: must add to `DefineSettings()` `_things` list, add PNG to `ref/` + `Initialize()` extraction list, and ensure a mount class exists.
- **Not handling `IsAvailable`**: things without keybinds are excluded from `AvailableThings` and radial display.
- **Forgetting `DisposeCornerIcon()`**: corner icons leak when module is reloaded.
- **Context radial order**: first enabled+applicable wins; `Default` (order 99) is catch-all. Don't overlap contexts unintentionally.
- **Ground targeting**: `DoAction()` branches on `Module._settingGroundTargeting.Value` — `Instant` / `Normal` / `FastWithRangeIndicator` change press vs release semantics.
