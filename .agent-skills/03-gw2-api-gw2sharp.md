# Agent Skill — GW2 API / Gw2Sharp

Applies to: `Blish_HUD.Modules.Managers.Gw2ApiManager`, `Gw2Sharp.*`
NuGet: `Gw2Sharp` (transitively via `BlishHUD`)

## 1. Entry point: Gw2ApiManager

Obtained from `ModuleParameters.Gw2ApiManager` (aliased internally as `Gw2ApiManager` in `Module.cs`).

```csharp
internal Gw2ApiManager Gw2ApiManager => this.ModuleParameters.Gw2ApiManager;
```

## 2. Authentication & permissions

| Member | Meaning |
|--------|---------|
| `HasSubtoken` | `true` if the user has linked a GW2 API key in Blish HUD |
| `HasPermissions(List<TokenPermission>)` | Check if required token permissions are granted |
| `SubtokenUpdated` event | Fires when the API key changes / is added/removed |
| `Gw2ApiClient` | Underlying `Gw2Sharp.Gw2ApiClient` for direct API calls |

```csharp
if (!Gw2ApiManager.HasPermissions(new List<TokenPermission> { TokenPermission.Progression }))
{
    // inform user, gracefully degrade
}
```

Common `TokenPermission` values: `Progression`, `Account`, `Characters`, `Builds`, `Commerce`, `Items`, `Skins`, `Unlocks`, `Pvp`, `Wvw`, `Titles`.

## 3. Making API calls

```csharp
var masteries = await Gw2ApiManager.Gw2ApiClient.V2.Account.Masteries.GetAsync();
```

Pattern used in `Helper.IsCombatLaunchUnlockedAsync()`:
1. Check permissions first (`HasPermissions`)
2. Wrap call in `try/catch`
3. Retry on `RequestCanceledException` (up to 3 attempts, 2s delay)
4. On other exceptions, log and bail out (GW2 API has notable downtime)

```csharp
catch (RequestCanceledException ex) { /* retry */ }
catch (Exception ex) { Logger.Error(ex, "..."); break; }
```

`Gw2Sharp.WebApi.Exceptions.RequestCanceledException` — transient, retryable.

## 4. GW2 model enums used in this repo

| Enum | Values relevant to mounts |
|------|--------------------------|
| `Gw2Sharp.Models.MountType` | `None`, `Raptor`, `Springer`, `Skimmer`, `Jackal`, `Griffon`, `RollerBeetle`, `Skyscale`, `Warclaw`, `SiegeTurtle` |
| `Gw2Sharp.Models.MapType` | `RedBorderlands`, `BlueBorderlands`, `GreenBorderlands`, `EternalBattlegrounds`, `Center`, `WvwLounge`, and PvE map types |

## 5. Specific example: Combat Launch mastery

From `Helper.IsCombatLaunchUnlockedAsync()` — checks mastery ID 36 at level >= 4 via `/v2/account/masteries`. Requires both `progression` and `account` permissions. Result cached in `_isCombatLaunchUnlocked` (nullable bool) with a reason string.

## 6. Common pitfalls

- **Calling API without checking `HasSubtoken`**: returns errors or empty data. Always gate behind `HasSubtoken` + `HasPermissions`.
- **Not retrying `RequestCanceledException`**: transient network blips cause unnecessary failures.
- **Assuming API is always up**: wrap all calls in try/catch; provide fallback values (e.g. `_settingCombatLaunchMasteryUnlocked` manual override when API fails).
- **Forgetting `api_permissions` in manifest.json**: declare optional permissions with `details` justification.
- **Blocking on async API in constructor/Update**: fire off with `#pragma warning disable CS4014` or call from `LoadAsync`/`OnModuleLoaded`.

## 7. Reference implementations

- `Helper.cs` — `IsCombatLaunchUnlockedAsync()`, permission checks, retry loop, `SubtokenUpdated` subscription in `Module.OnModuleLoaded`
- `Module.cs` — `Gw2ApiManager` alias, `OnModuleLoaded` API check fire-and-forget
- `manifest.json` — `"api_permissions": { "progression": { "optional": true, "details": "..." } }`