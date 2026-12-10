# Agent Skill — Resource Loading / TextureCache

Applies to: `Blish_HUD.Modules.Managers.ContentsManager`, `Blish_HUD.GameServices.Content.ContentService`, `Microsoft.Xna.Framework.Graphics.Texture2D`

## 1. The ref/ directory

Assets (PNG textures) bundled with the module live in `ref/`. They are copied to output by the build and packaged into the `.bhm`.

Mount asset filenames in `BlishHud-Mounts` are GW2 asset IDs (e.g. `"raptor.png"`, `"griffon.png"`, `"156006-big.png"`, `"kofi-small.png"`).

## 2. ContentsManager — two access patterns

| Method | Returns | Use when |
|--------|---------|----------|
| `ContentsManager.GetTexture(filename)` | `Texture2D` | You need a ready-to-render texture (cached by core ContentService) |
| `ContentsManager.GetFileStream(path)` | `Stream` | You need raw file bytes (e.g. JSON, extracting PNGs to disk) |

`GetTexture` is preferred for textures — it's cached and already handles graphics device context internally.

## 3. TextureCache pattern

`BlishHud-Mounts.TextureCache`:
- `Dictionary<string, Texture2D> _textureCache`
- Precaches all textures in constructor (`PreCacheTextures()`)
- `GetImgFile(filename)` / `GetThingImgFile(thing)` — cache lookup, fallback to `ContentService.Textures.Error`
- Premultiplies mount textures on load (`PremultiplyTexture`)

```csharp
public TextureCache(ContentsManager contentsManager)
{
    this.contentsManager = contentsManager;
    PreCacheTextures();   // loads everything up front
}
```

**Never dispose** textures obtained from `ContentsManager.GetTexture` — they're owned by the core.

## 4. Premultiply texture (raw file → Texture2D)

When you have a raw file stream and need a `Texture2D`:

```csharp
var filePath = Path.Combine(Module.thingsDirectory, textureName);
using (FileStream titleStream = File.OpenRead(filePath))
using (var gdc = GameService.Graphics.LendGraphicsDeviceContext())
{
    texture = Texture2D.FromStream(gdc.GraphicsDevice, titleStream);
    titleStream.Close();

    Color[] buffer = new Color[texture.Width * texture.Height];
    texture.GetData(buffer);
    for (int i = 0; i < buffer.Length; i++)
        buffer[i] = Color.FromNonPremultiplied(buffer[i].R, buffer[i].G, buffer[i].B, buffer[i].A);
    texture.SetData(buffer);
}
```

**Rule:** `Texture2D.FromStream` requires `LendGraphicsDeviceContext()`. Wrap in try/catch; fall back to `ContentService.Textures.Error`.

## 5. ExtractFile — copying ref/ assets to disk

Used to extract mount PNGs from `ref/` into the module's `mounts` directory (from `DirectoriesManager.GetFullDirectoryPath("mounts")`):

```csharp
private void ExtractFile(string filePath, string directoryToExtractTo)
{
    var fullPath = Path.Combine(directoryToExtractTo, filePath);
    using (var fs = ContentsManager.GetFileStream(filePath))
    {
        fs.Position = 0;
        byte[] buffer = new byte[fs.Length];
        fs.Read(buffer, 0, (int)fs.Length);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath));
        File.WriteAllBytes(fullPath, buffer);
    }
}
```

Called in `Module.Initialize()` for every mount texture. Handles `UnauthorizedAccessException` via `Blish_HUD.Debug.Contingency.NotifyFileSaveAccessDenied`.

## 6. ThingImageFile

Simple container: `{ Name = filename }`. Used to enumerate extracted PNGs in `thingsDirectory`:

```csharp
_thingImageFiles = Directory.GetFiles(thingsDirectory, ".")
    .Where(file => file.ToLower().Contains(".png"))
    .Select(file => new ThingImageFile() { Name = file.Substring(thingsDirectory.Length + 1) })
    .ToList();
```

## 7. ContentService.Textures.Error

Fallback magenta-pink texture when a texture fails to load. Return this from `GetTexture` when the cache miss occurs, rather than null.

## 8. Reference implementations

- `TextureCache.cs` — full precache + premultiply pattern
- `Module.Initialize()` — `ExtractFile` loop, `_textureCache = new TextureCache(ContentsManager)`, `LoadSkyLakesFromJson` via `ContentsManager.GetFileStream("SkyLakes.json")`
- `Controls/DrawRadial.cs` — `_textureCache.GetThingImgFile(thing)` for radial icons
- `Controls/DrawIcons.cs` — icon textures from cache

## 9. Common pitfalls

- **Calling `Texture2D.FromStream` outside `LendGraphicsDeviceContext`**: throws `InvalidOperationException`.
- **Disposing core-owned textures**: `ContentsManager.GetTexture` textures are shared; disposing them breaks other modules / the core.
- **Loading textures in PaintBeforeChildren**: runs every frame; precache once in `TextureCache` constructor instead.
- **Not handling missing textures**: always fall back to `ContentService.Textures.Error` so the module doesn't crash on a missing asset.
- **Extracting to read-only paths**: wrap file IO in try/catch; use `NotifyFileSaveAccessDenied` for `UnauthorizedAccessException`.