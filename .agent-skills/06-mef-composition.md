# Agent Skill — MEF Composition

Applies to: `System.ComponentModel.Composition` (`[Export]`, `[Import]`, `[ImportingConstructor]`)
NuGet: `System.ComponentModel.Composition` 6.0.0

## 1. Module export — required

The module class must be decorated so Blish HUD's MEF container discovers it:

```csharp
[Export(typeof(Blish_HUD.Modules.Module))]
public class Module : Blish_HUD.Modules.Module
{
    ...
}
```

## 2. ImportingConstructor — required

```csharp
[ImportingConstructor]
public Module([Import("ModuleParameters")] ModuleParameters moduleParameters) : base(moduleParameters)
{
    // Basic initialization ONLY — Blish HUD is not fully ready yet
    _debug = new DebugControl();
    _helper = new Helper(Gw2ApiManager);
}
```

**Rules:**
- Must call `base(moduleParameters)` — do not skip.
- Constructor blocks and runs before Blish HUD is ready. Only assign helpers/static `Instance`; do **not** load textures, call APIs, or show UI here.
- `ModuleParameters` is injected by MEF via the `"ModuleParameters"` contract name.

## 3. ModuleParameters — the service bag

| Manager | Access | Purpose |
|---------|--------|---------|
| `SettingsManager` | `ModuleParameters.SettingsManager` | Define/read settings |
| `ContentsManager` | `ModuleParameters.ContentsManager` | Load module assets (`ref/`) |
| `DirectoriesManager` | `ModuleParameters.DirectoriesManager` | Manifest-declared directories |
| `Gw2ApiManager` | `ModuleParameters.Gw2ApiManager` | GW2 web API calls |

Aliased internally in `BlishHud-Mounts` `Module.cs`:

```csharp
internal ContentsManager ContentsManager => this.ModuleParameters.ContentsManager;
internal DirectoriesManager DirectoriesManager => this.ModuleParameters.DirectoriesManager;
internal Gw2ApiManager Gw2ApiManager => this.ModuleParameters.Gw2ApiManager;
```

## 4. Base Module manifest aliases

The `Blish_HUD.Modules.Module` base exposes:
- `Name` — manifest `name`
- `Namespace` — manifest `namespace`
- `Version` — manifest `version`

Used for settings window IDs: `Id = $"{Namespace}_SettingsWindow"`.

## 5. Lifecycle methods to override (called by base ModuleService)

| Method | When | Notes |
|--------|------|-------|
| `Initialize()` | During `DoInitialize()`, before load | Sync; minimal work |
| `DefineSettings(SettingCollection)` | During `DoInitialize()` | Define all settings |
| `GetSettingsView()` | Returns settings `IView` | Default `SettingsView` if not overridden |
| `LoadAsync()` | When first enabled | Async; load resources |
| `Update(GameTime)` | Every frame | Blocks render; keep minimal |
| `Unload()` | When disabled/unloaded | Dispose + unsubscribe everything |
| `OnModuleLoaded(EventArgs)` | After `LoadAsync()` | **Must** call `base.OnModuleLoaded(e)` |

## 6. Reference implementations

- `Module.cs` — `[Export]`, `[ImportingConstructor]`, service-manager aliases, all lifecycle overrides
- `Mounts.csproj` — `<PackageReference Include="System.ComponentModel.Composition" Version="6.0.0" />`

## 7. Common pitfalls

- **Forgetting `[Export(typeof(Module))]`**: module never loads; silent failure in Blish HUD.
- **Missing `base(moduleParameters)`**: base class not initialized; `ModuleParameters` is null.
- **Heavy work in constructor**: Blish HUD may not be ready; causes crashes on load.
- **Not calling `base.OnModuleLoaded(e)`**: the `ModuleLoaded` event never fires; other systems won't know your module is ready.
- **Wrong `LangVersion`**: MEF and newer C# features need `LangVersion 9.0` (set in `.csproj`).