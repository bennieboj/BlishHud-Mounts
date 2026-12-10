# Blish HUD Module Development — Agent Skill

This skill consolidates everything an AI agent needs to know to create, build, debug, package, and release [Blish HUD](https://blishhud.com) modules. It is sourced from the official Blish HUD developer documentation (https://blishhud.com/docs/dev and sub-pages), the Blish-HUD core source code, and the reference module `BlishHud-Mounts` (this repository).

> Blish HUD modules are .NET compiled DLLs that users load into Blish HUD. They reference `Blish HUD.exe` and interact with the base application to add new features. Modules are written in C# and packaged as `.bhm` files.

---

## 1. Project Setup

### Three ways to start a module project

| Approach | Details |
|---|---|
| **Clone the example module** (recommended) | Download/clone the [Example Module repo](https://github.com/blish-hud/ExampleBlishHudModule). Open in Visual Studio, update the Project Name and namespaces. Change `executablePath` in `ExampleBlishHudModule\Properties\launchSettings.json` to point to your copy of `Blish HUD.exe`. |
| **Visual Studio module template** | Install the template for VS 2019 or VS 2022 from the docs. Create a new project using the template. On "Configure your new project", enter the desired project name and select **"Place solution and project in the same directory"**. Restore/update NuGet packages via Package Manager Console (`Update-Package`). |
| **From scratch** | Create a new **.NET Framework Class Library** project. Add a reference to the latest Blish HUD via `Install-Package BlishHUD`. Set **Copy Local = False** for the Blish HUD reference and all of its dependencies in the reference properties (otherwise the build packages the entire Blish HUD assembly, making the module unnecessarily large — Blish HUD already has these loaded). |
### csproj template (from BlishHud-Mounts)

```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net48</TargetFramework>
    <LangVersion>9.0</LangVersion>
  </PropertyGroup>

  <ItemGroup>
    <!-- contentFiles: removes the Content folder that pops up in Solution Explorer -->
    <PackageReference Include="BlishHUD" Version="1.2.0" ExcludeAssets="runtime;contentFiles;analyzers" />
    <PackageReference Include="System.ComponentModel.Composition" Version="6.0.0" />
  </ItemGroup>

  <ItemGroup>
    <Compile Update="Strings.Designer.cs">
      <DesignTime>True</DesignTime>
      <AutoGen>True</AutoGen>
      <DependentUpon>Strings.resx</DependentUpon>
    </Compile>
  </ItemGroup>

  <ItemGroup>
    <EmbeddedResource Update="Strings.resx">
      <Generator>ResXFileCodeGenerator</Generator>
      <LastGenOutput>Strings.Designer.cs</LastGenOutput>
    </EmbeddedResource>
  </ItemGroup>

  <ItemGroup>
    <None Update="manifest.json">
      <CopyToOutputDirectory>PreserveNewest</CopyToOutputDirectory>
    </None>
  </ItemGroup>

</Project>
```

Key points:
- Target `net48` (.NET Framework 4.8).
- Reference `BlishHUD` NuGet package with `ExcludeAssets="runtime;contentFiles;analyzers"` so you don't ship Blish HUD's own assemblies.
- `System.ComponentModel.Composition` is needed for MEF (`[ImportingConstructor]`, `[Export]`).
- Copy `manifest.json` to output (`PreserveNewest`) so it sits next to the built DLL.

---

## 2. Module Manifest (`manifest.json`)

The manifest provides metadata to Blish HUD before the module loads. The specification lives in the [manifest.json repository](https://github.com/blish-hud/manifest.json) and is subject to revision.

### Format v1 example

```json
{
  "name": "Mounts & More",
  "version": "1.5.3",
  "namespace": "Manlaan.Mounts",
  "package": "Mounts.dll",
  "manifest_version": 1,
  "description": "Mounts, mastery skills and novelty icons in radial, icon rows and corner icons.",
  "dependencies": {
    "bh.blishhud": ">=1.2.0"
  },
  "url": "https://github.com/bennieboj/BlishHud-Mounts",
  "contributors": [
    { "name": "Bennieboj", "username": "bennieboj.2607" },
    { "name": "Manlaan", "username": "manlaan.8921" }
  ],
  "directories": ["mounts"],
  "api_permissions": {
    "progression": { "optional": true, "details": "Combat Launch mastery tracking" }
  }
}
```

### Required attributes

| Field | Description | Example |
|---|---|---|
| `name` | Display name of the package | `"Marker Deleter"` |
| `version` | Package version, Semantic Versioning | `"1.2.3"` |
| `namespace` | Primary unique identifier for the package. Do not change after publishing. Unrelated to the C# namespace. Prefix with your handle (e.g. `acme.supermodule`). Do not use `bh.` unless contributed/approved. | `"jdoe.mypackages.markerdeleter"` |
| `package` | Name of compiled module with `.dll` at the end. Must match the DLL inside the `.bhm`. | `"Marker Deleter.dll"` |
| `manifest_version` | Manifest version used. Currently `1`. | `1` |
| `contributors` | Author + contributors. At least one required. `name` required per contributor; `username` and `url` optional. | `[{ "name": "Freesnöw", "username": "LandersXanders.1235" }]` |

### Recommended attributes

| Field | Description |
|---|---|
| `description` | Description of the module. |
| `dependencies` | Dependencies required (semver.net compatible). `bh.blishhud` indicates Blish HUD versions supported. Important to specify an accurate version range so proper module versions are displayed to users. |
| `url` | URL linking to the project / more details. |

### Optional attributes

| Field | Description |
|---|---|
| `directories` | List of directory names used by the module. Registered by `FileService`; a button to open the directory is shown in module settings. Do not include subfolders (e.g. `"markers/data"`). |
| `enabled_without_gw2` | Allows module to run when GW2 is not running (Blish HUD in tray). Default `false`. Only set to `true` if required; such modules get more scrutiny. |
| `api_permissions` | GW2 API permissions. Each can be `optional` (module must check) with `details` justification. Omit entirely if no permissions needed. |

> **Tip:** If you have trouble with the `package` value, open your `.bhm` with 7-Zip to confirm the DLL inside matches the `package` attribute.


## 3. The Module Class

Blish HUD instantiates your module class when a user enables the module. Your class inherits from `Blish_HUD.Modules.Module` (an `abstract class : IDisposable` in the core).

### MEF export & importing constructor

```csharp
using Blish_HUD;
using Blish_HUD.Modules;
using Blish_HUD.Modules.Managers;
using Blish_HUD.Settings;
using Microsoft.Xna.Framework;
using System;
using System.ComponentModel.Composition;
using System.Threading.Tasks;

namespace Manlaan.Mounts
{
    [Export(typeof(Blish_HUD.Modules.Module))]
    public class Module : Blish_HUD.Modules.Module
    {
        private static readonly Logger Logger = Logger.GetLogger<Module>();

        #region Service Manager Aliases
        internal ContentsManager ContentsManager => this.ModuleParameters.ContentsManager;
        internal DirectoriesManager DirectoriesManager => this.ModuleParameters.DirectoriesManager;
        internal Gw2ApiManager Gw2ApiManager => this.ModuleParameters.Gw2ApiManager;
        #endregion

        [ImportingConstructor]
        public Module([Import("ModuleParameters")] ModuleParameters moduleParameters) : base(moduleParameters)
        {
            // Basic initialization only. This call blocks and often runs before
            // other parts of Blish HUD are ready. Avoid loading resources here.
        }

        // ... lifecycle overrides below
    }
}
```

Key points:
- Decorate with `[Export(typeof(Blish_HUD.Modules.Module))]` so MEF discovers it.
- The constructor is marked `[ImportingConstructor]` and takes `[Import("ModuleParameters")] ModuleParameters`.
- Call `base(moduleParameters)`.
- **Warning:** the constructor blocks and runs before Blish HUD is fully ready. Limit work to basic initialization (e.g. assigning a static `Instance`). Do not load resources here.

### `ModuleParameters`

When your module is instantiated, it receives `ModuleParameters` (assigned to the module's `ModuleParameters` property). These are the common-task managers:

| Manager | Purpose |
|---|---|
| `SettingsManager` | Define your settings (`DefineSettings`). |
| `ContentsManager` | Load data from your `ref/` directory bundled with the module (`GetFileStream`). |
| `DirectoriesManager` | Access directories listed in your manifest. |
| `Gw2ApiManager` | Make (potentially authenticated) calls to the Guild Wars 2 web API. |

They are exposed via `this.ModuleParameters.<Manager>`. The core `Module` base class also exposes manifest aliases: `Name`, `Namespace`, `Version`.

### Module lifecycle (virtual methods to override)

| Method | When called | Notes |
|---|---|---|
| `Initialize()` | During `DoInitialize()`, before load. Synchronous, blocks the update/render loop. Keep work minimal. | No-op by default. |
| `DefineSettings(SettingCollection settings)` | During `DoInitialize()`. Define all settings your module needs. | No-op by default. |
| `GetSettingsView()` | Returns the `IView` displayed in the module settings area. Default is a `SettingsView` of your module settings. | Override to provide a custom settings layout. |
| `LoadAsync()` | Asynchronously when first enabled. Load resources (textures, web data) so they're ready when the module runs. | `async Task`; no-op by default. |
| `Update(GameTime gameTime)` | Every frame before rendering. Blocks update + render together. Keep work minimal; move long-running tasks to a thread or use `gameTime` to run intermittently. | No-op by default. |
| `Unload()` | When module is disabled/unloaded. Clean up: remove static references, dispose UI elements, textures, controls, unsubscribe events, set `Instance = null`. | No-op by default. |
| `OnModuleLoaded(EventArgs e)` | After `LoadAsync()` completes. Call `base.OnModuleLoaded(e)` at the end so the `ModuleLoaded` event fires. | Good place for post-load setup (debug panels, API checks). |


### Example overrides (from BlishHud-Mounts)

```csharp
protected override void DefineSettings(SettingCollection settings)
{
    _settingOnlyShowAtHighSpeeds = settings.DefineSetting("OnlyShowAtHighSpeeds", false,
        () => "Only Show at High Speeds",
        () => "Only show the speedometer if you're going at least 1/4 the max speed.");
    // ...
    _appearanceSettings = settings.AddSubCollection("Appearance", true);
    _settingShowWithSparkles = _appearanceSettings.DefineSetting("ShowWithSparkles", true, ...);
}

public override IView GetSettingsView()
{
    return new SettingsHintView();  // custom view, or default SettingsView if not overridden
}

protected override async Task LoadAsync()
{
    await LoadTheThings();  // load textures, web data, etc.
}

protected override void Update(GameTime gameTime)
{
    // Minimal per-frame work only
}

protected override void Unload()
{
    _skyLakes?.Clear();
    _debug?.Dispose();
    foreach (var drawIcons in _drawIcons) drawIcons.Dispose();
    _radial?.Dispose();
    foreach (var t in _things)
    {
        t.KeybindingSetting.SettingChanged -= UpdateSettings;
        t.DisposeCornerIcon();
    }
    // unsubscribe all SettingChanged events to avoid memory leaks
    _settingDisplayMountQueueing.SettingChanged -= UpdateSettings;
    // ...
    Instance = null;
}

protected override void OnModuleLoaded(EventArgs e)
{
    // post-load setup (debug, API checks, etc.)
    base.OnModuleLoaded(e);  // MUST call base so ModuleLoaded event fires
}
```

### Good module citizen patterns observed in BlishHud-Mounts

- Static `Instance`-style accessors and static `SettingCollection`/settings for global access.
- Internal aliases for the 5 service managers (`ContentsManager`, `DirectoriesManager`, `Gw2ApiManager`).
- `ContentsManager.GetFileStream(filePath)` to load assets from the bundled `ref/` folder.
- Settings migrations (private `Migrate*` methods) to handle setting renames/removals between versions — **never change the data type of a setting after it's defined**.
- `Unload()` disposes every control/texture and unsubscribes every `SettingChanged` event to prevent memory leaks (modules can be enabled/disabled many times per session).
- `LoadAsync` used for resource loading, not the constructor.
- `Update` kept minimal; async fire-and-forget calls marked with `#pragma warning disable CS4014`.


## 4. Settings

Settings are managed by the Settings Service (`GameService.Settings`) and saved to `settings.json`. They use `SettingEntry<T>` and are contained in a `SettingCollection`.

### Supported types (best experience)

`bool`, `float`, `int`, `string`, and any `enum`. All serializable types are technically supported.

### Defining settings (in `DefineSettings`)

```csharp
protected override void DefineSettings(SettingCollection settings)
{
    _settingOnlyShowAtHighSpeeds = settings.DefineSetting(
        "OnlyShowAtHighSpeeds",
        false,
        () => "Only Show at High Speeds",
        () => "Only show the speedometer if you're going at least 1/4 the max speed.");

    _settingSparkleCount = _appearanceSettings.DefineSetting(
        "SparkleCount",
        5,
        () => "Sparkle Count",
        () => "The number of sparkles to show...");
    _settingSparkleCount.SetRange(1, 10);
}
```

`DefineSetting<T>(entryKey, defaultValue, displayNameFunc = null, descriptionFunc = null)`

- `entryKey`: unique name within the collection.
- `defaultValue`: default/initial value.
- `displayNameFunc`: friendly display name used in UI (localization-friendly — return a string via func).
- `descriptionFunc`: hover-description in UI.

> Tip: For internal settings managed manually by your module, you don't need `displayNameFunc`/`descriptionFunc` (only used when rendered by a `SettingsView`).

### Sub-collections

```csharp
_appearanceSettings = settings.AddSubCollection("Appearance", true);
```

- `collectionKey`: unique name.
- `renderInUi`: if `true`, the sub-collection auto-renders when the parent is rendered; if `false`, ignored in UI.

### Compliant settings

| Method | Purpose |
|---|---|
| `SetRange(min, max)` | `int`/`float` settings — limits the TrackBar control to the range. |
| `SetDisabled(true)` | Disables the associated control in the UI. |
| `SetValidation(func)` | Validates new values from UI before applying; returns `false` to discard and restore previous state. |
| `SetIncluded(enum values...)` / `SetExcluded(...)` | Limits enum values available to a setting. |

### Rendering settings

```csharp
var settingsView = new SettingsView(this.ModuleParameters.SettingsManager.ModuleSettings);
settingPanel.Show(settingsView);
```

Pass a `SettingCollection` to a `SettingsView` constructor to auto-render supported types:
- `bool` → checkbox
- `float`/`int` → trackbar/numeric
- `enum` → dropdown

### Default UI

If you don't override `GetSettingsView()`, Blish HUD auto-generates fully wired controls for your settings on the module page. Override only if you want a custom layout or to surface settings in another window.


## 5. Assets / ContentsManager

The `ref/` directory holds textures and other assets bundled with the module.

- Load via `ContentsManager.GetFileStream("path/to/file.png")` which returns a `Stream`.
- Example pattern (from BlishHud-Mounts `ExtractFile`):

```csharp
private void ExtractFile(string filePath, string directoryToExtractTo)
{
    var fullPath = Path.Combine(directoryToExtractTo, filePath);
    using (var fs = ContentsManager.GetFileStream(filePath))
    {
        fs.Position = 0;
        byte[] buffer = new byte[fs.Length];
        var content = fs.Read(buffer, 0, (int)fs.Length);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
        File.WriteAllBytes(fullPath, buffer);
    }
}
```

> Note: Module projects have post-build tasks (PowerShell/MSBuild) that automatically package the module and place it in the default modules directory. You do not generate `.bhm` packages by hand.

## 6. Packaging — the `.bhm` file

- Modules are packaged in `.bhm` (Blish HUD Module) files — simply **ZIP files with a custom extension**.
- A module package contains:
  - `manifest.json` — metadata for Blish HUD to load the module.
  - `<module-name>.dll` — the compiled module assembly.
  - `ref\` — textures and other assets needed at runtime.
- **Dependent assemblies** must be included in the root of the package. Blish HUD auto-identifies and loads them from the root when requested.
- **PDBs**: Recommended to include `<module-name>.pdb` in the root so errors can be symbolicated for users. Blish HUD loads a matching PDB at runtime if present.
- The `.bhm` is placed in the Modules directory (e.g. `%userprofile%\Documents\Guild Wars 2\addons\blishhud\modules`) to be loaded.


## 7. Debugging

### Configuring your project (from docs)

In your module's Debug settings:
- **Start action:** Start external program → path to `Blish HUD.exe`.
- **Command line arguments:** `--debug --module "c:\project-path\bin\x64\Debug\<path-to-your-module-output.bhm"`
- The `.bhm` is generated automatically when the project builds.
- **Guild Wars 2 should be running** so Blish HUD has something to overlay while debugging. If you prefer not to run GW2, adjust arguments to overlay a PowerShell window for testing.
- As long as your project generates a PDB, it's packaged into the `.bhm` and loaded by the module loader at runtime.

### Runtime differences when debugging

With the `--debug` flag, Blish HUD shows extra runtime data in the top-right corner, and some module error handling is disabled so exceptions are rethrown for you to address during development.

### Troubleshooting

| Symptom | Cause / Fix |
|---|---|
| Blish HUD closes almost immediately when launched for debugging without error | Blish HUD is likely already open. End all instances in Task Manager / notification area. |
| "Must be restarted to enable your module" (Enable/Disable buttons disabled) | You're debugging a module already in your modules folder. Remove it from Blish HUD (UI or manually at `%userprofile%\Documents\Guild Wars 2\addons\blishhud\modules`), then launch with `--module`. |
| Want a separate dev profile | Use the `--settings` command-line argument to keep your regular Blish HUD profile separate from your dev environment. |


## 8. Releasing — SSRD

**SSRD** (Self-Service Request Dashboard) is Blish HUD's central platform for managing modules: registration, release management, and related services.

### Getting access

Module developers should request a contributor account that grants access to the SSRD portal. Reach out to `Freesnöw#0001` on Discord to request access. The portal lets you manage releases, release notes, and module profiles.

### Registering a module

Modules are registered by their **Git URI** (must end in `.git`). SSRD only supports modules hosted on **GitHub**.

1. Copy the Git URI from your repository.
2. Paste it into the **Add Module Repository** page in SSRD.
3. Register the detected modules — SSRD imports each module found (a single repo can contain multiple modules).

**Webhooks:** Add a webhook to your repo so SSRD auto-refreshes manifests when you push. Copy the Push Webhook URL from SSRD (hover over the arrow top-right of your module). Configure to trigger only on **Push** events.

**Remarks:**
- To add a private GitHub repo, grant `[email protected]` read access.
- Modules must include all dependencies SSRD can resolve from the same repository. If a dependency is outside the repo, include the shared library DLL in the module repo or publish it as a NuGet package.

### Managing releases

| Action | Details |
|---|---|
| **Publish to public repo** | Releases visible to all Blish HUD users. SSRD builds your module and opens a package manifest PR in the selected repository. |
| **Publish to prerelease repo** | Visible only to users who enable **Preview releases**. Use to test major changes with a smaller audience first. |
| **Set release notes** | Shared in the 🎉release-feed Discord channel and on https://blishhud.com/. Editable anytime; updates propagate to Discord and the website. |
| **Toggle Release Listing** | Hide a release from Blish HUD (doesn't appear in module repo; reduces version-dropdown clutter). |
| **Spoil Release** | **Admin only.** Fully recalls a release — users cannot enable it even if downloaded. Use when a release causes widespread unhandled/fatal exceptions crashing Blish HUD. Cannot be un-spoiled except by an admin. |
| **Delete Release** | Only prior to a release being merged. Bump the version number to re-submit afterward (avoid artifact naming conflicts). |


## 9. Module Citizen Best Practices

By publishing through the public repo you agree to follow these recommendations. They're recommendations, not requirements, but they deliver the best experience.

### Ensuring stability

- **Catch and handle exceptions appropriately.** With tens of thousands of users, your module runs on many configurations.
- **External resources:** Whenever you read a file, make a web request, or use any external resource, wrap in `try/catch`. Notify the user when a failure blocks core functionality; for non-critical features, indicate in the UI that the feature is unavailable (with details). Provide graceful fallbacks. Log the issue using your logger.
- Avoid `ERROR`/`FATAL` log levels for environmental failures you're already handling (prevents flooding Sentry).
- Use reasonable retry logic for transient failures.
- **Test failure handling** with tools like Fiddler (block web API traffic) or by corrupting settings files.
- The GW2 API has experienced notable downtime — prepare for it.

### Anti-virus symptoms

- **Failed web requests:** Wrap all web requests in `try/catch`. If a request returns `HResult -2147467259`, call `Debug.Contingency.NotifyHttpAccessDenied` to alert the user. Managed GW2 API client calls already handle this check.
- **Failed file system read/writes:** Wrap all file IO in `try/catch`. For `UnauthorizedAccessException`, use `Debug.Contingency.NotifyFileSaveAccessDenied`.

### General citizen guidelines

- Clean up ALL entities/controls added to World or SpriteScreen; remove tabs from Director window, CornerIcons, etc. (in `Unload`).
- Modules can be enabled/disabled many times per session — reverse all setup work in `Unload` to avoid memory leaks.
- Settings: don't change data types after defining; migrate on launch or use a new setting name.
- Keep `Update` work minimal — it blocks rendering.
- Use localized strings for settings so users understand them regardless of Blish HUD language.
- Use a dedicated settings class when you have many settings.


## 10. Reference Patterns (from BlishHud-Mounts)

This repository (`BlishHud-Mounts`) is a real-world, well-developed module by Manlaan/Bennieboj. Key files:

| File | Purpose |
|---|---|
| `Module.cs` | The module class — MEF export, `[ImportingConstructor]`, service-manager aliases, settings, migrations, `LoadAsync`/`Update`/`Unload`/`OnModuleLoaded`, debug panel, keybind/radial logic. |
| `manifest.json` | Module manifest — name, version, namespace, package, dependencies (`bh.blishhud >=1.2.0`), contributors, directories, `api_permissions`. |
| `Mounts.csproj` | `net48`, `LangVersion 9.0`, `BlishHUD 1.2.0` (ExcludeAssets), `System.ComponentModel.Composition 6.0.0`, `manifest.json` copied to output. |
| `Helper.cs`, `SkyLake.cs`, `TextureCache.cs`, `Controls/`, `Views/`, `Things/` | Supporting logic for mounts, radial UI, icon rows, textures, settings UI. |

### Notable idioms from BlishHud-Mounts `Module.cs`

1. **Service manager aliases** (avoid repeated `ModuleParameters.`):
   ```csharp
   internal ContentsManager ContentsManager => this.ModuleParameters.ContentsManager;
   internal DirectoriesManager DirectoriesManager => this.ModuleParameters.DirectoriesManager;
   internal Gw2ApiManager Gw2ApiManager => this.ModuleParameters.Gw2ApiManager;
   ```

2. **Constructor — minimal work only:**
   ```csharp
   [ImportingConstructor]
   public Module([Import("ModuleParameters")] ModuleParameters moduleParameters) : base(moduleParameters)
   {
       _debug = new DebugControl();
       _helper = new Helper(Gw2ApiManager);
   }
   ```

3. **`Unload` disposes and unsubscribes everything:**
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
           t.DisposeCornerIcon();
       }
       _settingDisplayMountQueueing.SettingChanged -= UpdateSettings;
       // ... unsubscribe every SettingChanged event
   }
   ```

4. **`OnModuleLoaded` calls base at the end:**
   ```csharp
   protected override void OnModuleLoaded(EventArgs e)
   {
       // ... debug panel registrations, API checks ...
       base.OnModuleLoaded(e);  // required so ModuleLoaded event fires
   }
   ```

5. **Fire-and-forget async in `Update` (with CS4014 suppression):**
   ```csharp
   #pragma warning disable CS4014
   _helper.DoRangedThing();
   #pragma warning restore CS4014
   ```


## 11. Quick Cheat Sheet

```
Create project:  .NET Framework Class Library, net48, Install-Package BlishHUD, Copy Local=False
Reference:       BlishHUD NuGet (ExcludeAssets=runtime), System.ComponentModel.Composition
Manifest:        manifest.json (CopyToOutputDirectory=PreserveNewest)
Module class:    [Export(typeof(Module))] + [ImportingConstructor] ctor(ModuleParameters)
Lifecycle:       Initialize → DefineSettings → LoadAsync → Update (per frame) → Unload
Settings:        settings.DefineSetting<T>(key, default, () => name, () => desc)
Assets:          ContentsManager.GetFileStream("ref/file.png")
Package:         .bhm = ZIP containing manifest.json + Module.dll + ref/
Debug:           --debug --module "path\to\module.bhm" pointed at Blish HUD.exe
Release:         SSRD (GitHub repo, webhook on push), public vs prerelease
Cleanup:         Unload() must dispose controls & unsubscribe all events
```

## 12. Common Pitfalls

- **Shipping Blish HUD assemblies:** Forgetting `Copy Local = False` / `ExcludeAssets` bloats your module with the entire Blish HUD assembly.
- **`package` mismatch:** The `package` field in `manifest.json` must exactly match the DLL filename inside the `.bhm`.
- **Changing the `namespace` after publishing:** It's the internal unique identifier — do not change it.
- **Changing a setting's data type:** Discards saved values; migrate on launch or use a new setting name.
- **Not calling `base.OnModuleLoaded(e)`:** The `ModuleLoaded` event won't fire.
- **Memory leaks from `Unload`:** Forgetting to dispose controls/textures or unsubscribe `SettingChanged` events; modules are enabled/disabled repeatedly.
- **Heavy work in constructor/`Initialize`/`Update`:** These block Blish HUD's update/render loop; load resources in `LoadAsync`, move long tasks to threads.
- **Missing PDBs:** Makes user crashes hard to diagnose; include `<module>.pdb` in releases.

## Sources

- Official docs: https://blishhud.com/docs/dev
- Getting started: https://blishhud.com/docs/modules/overview/getting-started
- Manifest: https://blishhud.com/docs/modules/overview/update-your-manifest
- Anatomy: https://blishhud.com/docs/modules/overview/anatomy
- .bhm package: https://blishhud.com/docs/modules/overview/bhm
- Debugging: https://blishhud.com/docs/modules/overview/debugging
- SSRD overview: https://blishhud.com/docs/modules/ssrd/overview
- SSRD registering: https://blishhud.com/docs/modules/ssrd/registering-modules
- SSRD releases: https://blishhud.com/docs/modules/ssrd/manage-releases
- Module citizen: https://blishhud.com/docs/modules/module-citizen/overview
- Ensuring stability: https://blishhud.com/docs/modules/module-citizen/ensuring-stability
- Settings guide: https://blishhud.com/docs/modules/guides/settings
- Example module: https://github.com/blish-hud/ExampleBlishHudModule
- Core source: `Blish-HUD/Blish HUD/GameServices/Modules/Module.cs` & `ModuleParameters.cs`
- Reference module: this repository (`BlishHud-Mounts`)

## Agent Skills Directory

Detailed, domain-specific agent skills live in `.agent-skills/` within this repository. Agents should read these in addition to this overview when working on the BlishHud-Mounts codebase:

| File | Area |
|------|------|
| `01-xna-graphics.md` | XNA / MonoGame graphics (Texture2D, SpriteBatch, premultiplied alpha, `LendGraphicsDeviceContext`) |
| `02-blishhud-controls.md` | Blish-HUD UI Controls framework (Control, SpriteScreen, `PaintBeforeChildren`, `CapturesInput`) |
| `03-gw2-api-gw2sharp.md` | GW2 API / Gw2Sharp (`Gw2ApiManager`, permissions, `HasSubtoken`, retry patterns) |
| `04-gw2-mumble-game-integration.md` | GW2 Mumble / game data (`PlayerCharacter`, `Position.Z`, `CurrentMount`, gliding/falling, WvW) |
| `05-input-keybind-handling.md` | Input / keybind simulation (`KeyBinding`, `VirtualKeyShort`, `Intern.Keyboard`, semaphores) |
| `06-mef-composition.md` | MEF composition (`[Export]`, `[ImportingConstructor]`, `ModuleParameters`) |
| `07-settings-system.md` | Settings system deep dive (`SettingEntry<T>`, migrations, `SettingChanged`, `UndefineSetting`) |
| `08-resource-loading-texture-cache.md` | Resource loading / `TextureCache` (`ContentsManager`, premultiply, `ExtractFile`) |
| `09-module-lifecycle.md` | Module lifecycle (`Initialize`, `DefineSettings`, `LoadAsync`, `Update`, `Unload`, `OnModuleLoaded`) |
| `10-blishhud-mounts-domain.md` | BlishHud-Mounts domain patterns (`Thing`/`Mount` hierarchy, `Helper`, `DrawRadial`, `SkyLake`) |

