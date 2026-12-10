# Agent Skill — XNA / MonoGame Graphics

Applies to: `Microsoft.Xna.Framework.*`, `Microsoft.Xna.Framework.Graphics.*`, `MonoGame.Extended.*`
Repo context: `BlishHud-Mounts` works in XNA/MonoGame via Blish-HUD's `GameService.Graphics`.

## 1. Core types you will touch constantly

| Type | Purpose | Common usage in BlishHud-Mounts |
|------|---------|---------------------------------|
| `Texture2D` | GPU texture loaded from a PNG/stream | `TextureCache._textureCache`, `RadialThing.Texture` |
| `SpriteBatch` | 2D sprite renderer, passed into `PaintBeforeChildren` | `spriteBatch.DrawOnCtrl(...)`, `spriteBatch.DrawRectangle(...)` |
| `SpriteFont` | Bitmap font for text rendering | `GameService.Content.DefaultFont32` |
| `Color` | RGBA color, supports alpha modulation | `Color.White * opacity`, `Color.Red`, `Color.FromNonPremultiplied` |
| `Vector2` / `Vector3` | 2D/3D position | mouse position, player `Position.Z`, spawn point math |
| `Rectangle` / `Point` | 2D bounds / point | control `Location`, `Size`, draw destination rectangles |
| `Size2` (MonoGame.Extended) | Width/height struct | `DrawRectangle(rectpos, new Size2(...))` |
| `GameTime` | Frame timing | `gameTime.TotalGameTime.TotalSeconds`, `ElapsedGameTime` |

## 2. Creating textures from streams (the XNA way)

Blish HUD's graphics device must be borrowed before you can upload texture data:

```csharp
using (FileStream titleStream = File.OpenRead(filePath))
using (var gdc = GameService.Graphics.LendGraphicsDeviceContext())
{
    texture = Texture2D.FromStream(gdc.GraphicsDevice, titleStream);
    titleStream.Close();

    // Premultiply alpha if needed
    Color[] buffer = new Color[texture.Width * texture.Height];
    texture.GetData(buffer);
    for (int i = 0; i < buffer.Length; i++)
        buffer[i] = Color.FromNonPremultiplied(buffer[i].R, buffer[i].G, buffer[i].B, buffer[i].A);
    texture.SetData(buffer);
}
```

**Rule:** Never call `Texture2D.FromStream` outside `LendGraphicsDeviceContext()`.

## 3. Premultiplied alpha conversion

XNA expects premultiplied alpha. When loading raw PNGs:

```csharp
Color[] buffer = new Color[texture.Width * texture.Height];
texture.GetData(buffer);
for (int i = 0; i < buffer.Length; i++)
    buffer[i] = Color.FromNonPremultiplied(buffer[i].R, buffer[i].G, buffer[i].B, buffer[i].A);
texture.SetData(buffer);
```

`BlishHud-Mounts` does this in `TextureCache.PremultiplyTexture`. Always wrap in try/catch and fall back to `ContentService.Textures.Error`.

## 4. Color alpha modulation

```csharp
// Draw at 70% opacity
spriteBatch.DrawOnCtrl(this, texture, rect, null, Color.White * Module._settingMountRadialIconOpacity.Value);
```

`Color.White * float` returns a color with that alpha. Multiplying by `Color.Red` etc. also works.

## 5. GameTime usage

Used in `Module.Update(GameTime gameTime)` and `Helper.UpdatePlayerGlidingOrFalling`:

```csharp
var currentUpdateSeconds = gameTime.TotalGameTime.TotalSeconds;
var secondsDiff = currentUpdateSeconds - _lastUpdateSeconds;
```

Use for frame-rate-independent timing (e.g. gliding/falling velocity = Z delta / seconds diff).

## 6. Debug rendering (MonoGame.Extended extensions)

When `DebugHelper.IsDebugEnabled()`:

```csharp
spriteBatch.DrawRectangle(rectpos, new Size2(thingIconSize, thingIconSize), Color.Red, debugLineThickness);
spriteBatch.DrawCircle(spawnPointVec, 1, 50, Color.Red, debugLineThickness);
spriteBatch.DrawCircle(spawnPointVec, GetRadius(), 50, Color.Red, debugLineThickness);
spriteBatch.DrawLine(new Vector2(xDebugInner, yDebugInner), new Vector2(xDebugOuter, yDebugOuter), Color.Red, debugLineThickness);
```

## 7. Common pitfalls

- **Forgot `LendGraphicsDeviceContext`**: `Texture2D.FromStream` throws outside the graphics device context.
- **Non-premultiplied textures**: Colors look wrong / transparent areas render black. Always `FromNonPremultiplied` + `SetData`.
- **Heavy work in PaintBeforeChildren**: This runs every frame. Do not load textures or do file IO here; precache in `TextureCache` constructor.
- **Disposing Texture2D**: Textures obtained from `ContentsManager.GetTexture` are owned by the core — do **not** dispose them. Only dispose textures you created yourself.

## 8. Reference implementations in this repo

- `TextureCache.cs` — precaching, premultiply, `GetTexture` fallback to `ContentService.Textures.Error`
- `Controls/DrawRadial.cs` — `PaintBeforeChildren` sprite batch drawing, debug circles/lines
- `Controls/DrawIcons.cs` — icon row drawing with `spriteBatch.DrawOnCtrl`