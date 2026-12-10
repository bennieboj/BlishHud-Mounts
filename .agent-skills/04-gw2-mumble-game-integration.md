# Agent Skill — GW2 Mumble / Game Integration Data

Applies to: `GameService.Gw2Mumble`, `GameService.GameIntegration`
Namespace: `Blish_HUD.GameServices.Gw2Mumble`, `Blish_HUD.GameServices.GameIntegration`

## 1. GameService.Gw2Mumble — live character data

The mumble link provides real-time in-game character state. Updated every frame.

| Property | Type | Meaning |
|----------|------|---------|
| `PlayerCharacter.Position` | `Vector3` | World position. **Z = height** (critical for underwater/gliding/falling) |
| `PlayerCharacter.CurrentMount` | `MountType` | `MountType.None` if not mounted; otherwise the active mount |
| `PlayerCharacter.IsInCombat` | `bool` | Whether the character is in combat |
| `PlayerCharacter.Name` | `string` | Character name (used as per-character key for stored activation) |
| `CurrentMap.Id` | `int` | Current map ID |
| `CurrentMap.Type` | `MapType` | Map category (WvW vs PvE) |

## 2. GameService.GameIntegration — session state

| Property | Type | Meaning |
|----------|------|---------|
| `Gw2Instance.IsInGame` | `bool` | `true` when actually in-game (not on loading screen / character select) |
| `Gw2Instance.Gw2HasFocus` | `bool` | `true` when the GW2 window has focus |

`Module.CanThingBeActivated()` returns `GameService.GameIntegration.Gw2Instance.IsInGame`.

## 3. Height-based detection (Z axis)

GW2's Z axis points up. `waterSurface` is the Z of the water at the player's position.

```csharp
// Underwater: well below the water surface
return playerPosition.Z <= waterSurface - 1.2;

// On water surface: just below the surface line
return zpos > waterSurface - 1.2 && zpos < waterSurface;
```

`SkyLake` data (from `SkyLakes.json`) provides per-map water surface Z values for SotO underwater areas where water isn't flat at Z=0.

## 4. Gliding / falling detection

Tracked in `Helper.UpdatePlayerGlidingOrFalling(GameTime gameTime)`:

```csharp
var currentZPosition = GameService.Gw2Mumble.PlayerCharacter.Position.Z;
var currentUpdateSeconds = gameTime.TotalGameTime.TotalSeconds;
var secondsDiff = currentUpdateSeconds - _lastUpdateSeconds;
var zPositionDiff = currentZPosition - _lastZPosition;
var velocity = zPositionDiff / secondsDiff;
```

- Gliding/falling: `velocity > 10 || velocity < -10`
- Recent jump + downward drift: `DidPlayerJumpRecently() && velocity < -2`
- `DidPlayerJumpRecently()` checks if jump was within 5000ms (tracked via `UpdateLastJumped()` on the jump keybind `Activated` event).

Threshold configurable via `_settingFallingOrGlidingUpdateFrequency` (default 0.1s).

## 5. WvW detection

```csharp
MapType[] warclawOnlyMaps = {
    MapType.RedBorderlands, MapType.BlueBorderlands, MapType.GreenBorderlands,
    MapType.EternalBattlegrounds, MapType.Center, MapType.WvwLounge
};
return Array.Exists(warclawOnlyMaps, mapType => mapType == GameService.Gw2Mumble.CurrentMap.Type);
```

## 6. Reference implementations

- `Helper.cs` — `IsPlayerMounted()`, `IsPlayerUnderWater()`, `IsPlayerOnWaterSurface()`, `IsPlayerInCombat()`, `IsPlayerInWvwMap()`, `UpdatePlayerGlidingOrFalling()`, `UpdateLastJumped()`
- `Module.cs` `Update()` — `CanThingBeActivated()` uses `GameService.GameIntegration.Gw2Instance.IsInGame`
- `Things/Mounts/Mount.cs` — `IsInUse()` checks `PlayerCharacter.CurrentMount == MountType`

## 7. Common pitfalls

- **Reading mumble data when not in-game**: guard with `IsInGame` first; otherwise `PlayerCharacter` may be default/invalid.
- **Assuming Z=0 is water**: SotO maps have varying water surfaces; use `SkyLake` data for underwater detection there.
- **Gliding false positives on slopes**: combine velocity threshold with jump-key recency check (as in `Helper`).
- **Not checking `Gw2HasFocus`**: actions may fire while alt-tabbed; gate activation on focus when appropriate.