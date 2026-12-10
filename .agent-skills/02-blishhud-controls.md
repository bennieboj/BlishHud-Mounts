# Agent Skill — Blish-HUD UI Controls Framework

Applies to: `Blish_HUD.Controls.*`, `Blish_HUD.Graphics.UI.*`
Namespace in module: `Manlaan.Mounts.Controls`

## 1. Control hierarchy

```
Control
 └ Container
      ├ Panel
      ├ Screen          (top-level window surface)
      └ SpriteScreen    (main overlay render target: GameService.Graphics.SpriteScreen)
           ├ Image
           ├ Label
           ├ StandardButton
           ├ TabbedWindow2
           ├ CornerIcon
           └ ...
```

- `SpriteScreen` is where your module's UI lives. Set `Parent = GameService.Graphics.SpriteScreen`.
- `Control.Parent`, `Control.Location` (`Point`), `Control.Size` (`Point`), `Control.Visible` (`bool`), `Control.ZIndex` (`int`).

## 2. Key overrides

| Override | Purpose |
|----------|---------|
| `CaptureType CapturesInput()` | Return `CaptureType.Mouse` to receive mouse input; `CaptureType.None` to let clicks pass through |
| `void PaintBeforeChildren(SpriteBatch spriteBatch, Rectangle bounds)` | Custom per-frame drawing (used by `DrawRadial`) |
| `void RecalculateLayout()` | Layout pass when size/position changes |

## 3. Events

| Event | When |
|-------|------|
| `Shown` | Control becomes visible (async-aware) |
| `Hidden` | Control becomes hidden (async-aware) |
| `Click` (buttons) | Mouse click |
| `Activated` (KeyBinding) | Keybind pressed |
| `BindingChanged` | Keybind rebound by user |
| `SettingChanged` (SettingEntry) | Setting value changed |

`DrawRadial.HandleShown` / `HandleHidden` use a `SemaphoreSlim(1,1)` to guard async show/hide logic (action cam toggle + mount trigger).

## 4. Standard controls you'll use

- `Image` — texture display (`Texture` property, `Parent`, `Location`, `Size`)
- `Label` — text (`Text`, `Font`, `TextColor`)
- `StandardButton` — clickable button (`Text`, `Click` event)
- `TabbedWindow2` — tabbed settings window (`.Tabs.Add(new Tab(icon, viewFactory, title))`, `.SelectedTab`, `.Show()`)
- `Tab` — icon + lazy view factory `() => new SomeView()`
- `CornerIcon` — small icon in GW2's corner icon area (`IconName`, `Icon`, `HoverIcon`, `Priority`, `Click`)
- `Checkbox`, `TrackBar`, `Dropdown`, `TextBox`, `NumberInput` — settings UI controls

## 5. Drawing on a control

```csharp
spriteBatch.DrawOnCtrl(this, texture, new Rectangle(x, y, w, h), null, Color.White * opacity);
```

`DrawOnCtrl` is an extension that handles coordinate transformation relative to the control.

## 6. Reference implementations in this repo

- `Controls/DrawRadial.cs` — `Container` subclass, `CapturesInput` = Mouse, `PaintBeforeChildren` radial layout, `Shown`/`Hidden` semaphore-guarded action-cam toggle
- `Controls/DrawIcons.cs` — icon row container
- `Controls/InfoPanel.cs` — draggable info panel
- `Controls/DrawMouseCursor.cs` — custom cursor overlay
- `Module.cs` `Initialize()` — builds `TabbedWindow2` with 4-5 tabs, parents everything to `SpriteScreen`

## 7. Common pitfalls

- **Not parenting to SpriteScreen**: UI won't render in the overlay.
- **Forgetting `Visible = false` initially**: Controls show immediately; hide them until needed.
- **Memory leaks in Unload**: Every `Container`/`Control` created must be `.Dispose()`d in `Module.Unload()` — modules are enabled/disabled many times per session.
- **Blocking in PaintBeforeChildren**: This runs every frame; keep it to drawing only, no `await`, no file IO.
- **Double-subscribing Shown/Hidden**: Unsubscribe in `Unload` or dispose the control (disposal unsubscribes events).