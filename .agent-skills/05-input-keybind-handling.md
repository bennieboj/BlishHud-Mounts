# Agent Skill — Input / Keybind Simulation

Applies to: `Blish_HUD.Input.*`, `Blish_HUD.Controls.Intern.Keyboard`, `Microsoft.Xna.Framework.Input`
Namespace: `Blish_HUD.Input`

## 1. KeyBinding — the setting type

```csharp
public static SettingEntry<KeyBinding> _settingDefaultMountBinding;
_settingDefaultMountBinding = settings.DefineSetting(
    "DefaultMountBinding", new KeyBinding(Keys.None),
    () => Strings.Setting_DefaultMountBinding, () => "");
_settingDefaultMountBinding.Value.Enabled = true;
```

| Member | Meaning |
|--------|---------|
| `PrimaryKey` | `Keys` — the main key |
| `ModifierKeys` | `ModifierKeys` — None / Alt / Ctrl / Shift (flags) |
| `IsTriggering` | `bool` — true while the key is held down (poll in `Update`) |
| `Enabled` | `bool` — whether this keybind is active |
| `BlockSequenceFromGw2` | `bool` — prevent the key from reaching GW2/chat |
| `Activated` | event — fires on key press |
| `BindingChanged` | event — fires when the user rebinds |

`Keys.None`, `Keys.Space`, `Keys.F10` are typical values.

## 2. Simulating keystrokes (send to GW2)

```csharp
Blish_HUD.Controls.Intern.Keyboard.Press(VirtualKeyShort.MENU, false);   // Alt down
Blish_HUD.Controls.Intern.Keyboard.Press(VirtualKeyShort.CONTROL, false); // Ctrl down
Blish_HUD.Controls.Intern.Keyboard.Press(VirtualKeyShort.SHIFT, false);   // Shift down
Blish_HUD.Controls.Intern.Keyboard.Press((VirtualKeyShort)key, false);    // primary key down
await Task.Delay(50);
Blish_HUD.Controls.Intern.Keyboard.Release((VirtualKeyShort)key, false);  // primary key up
// ... release modifiers in reverse order
```

`VirtualKeyShort.MENU` = Alt, `VirtualKeyShort.CONTROL` = Ctrl, `VirtualKeyShort.SHIFT` = Shift.

Convert `Keys` → `VirtualKeyShort` with a cast, wrapped in try/catch returning default on failure.

## 3. Semaphore-guarded key triggering

Multiple things may trigger the same keybind concurrently. Use a `SemaphoreSlim(1,1)` keyed by `(PrimaryKey, ModifierKeys)`:

```csharp
private SemaphoreSlim GetOrCreateSemaphore(KeyBinding keyBinding)
{
    lock (_semaphores)
    {
        if (!_semaphores.TryGetValue((keyBinding.PrimaryKey, keyBinding.ModifierKeys), out var semaphore))
            _semaphores[(keyBinding.PrimaryKey, keyBinding.ModifierKeys)] = semaphore = new SemaphoreSlim(1, 1);
        return semaphore;
    }
}
```

Pattern: `await semaphore.WaitAsync(); try { ... press + Delay(50) + release ... } finally { semaphore.Release(); }`

## 4. Polling vs events

| Approach | When to use |
|----------|-------------|
| `keybindingSetting.Value.IsTriggering` | Per-frame state in `Module.Update()` — detect hold vs tap |
| `keybindingSetting.Value.Activated` | Discrete key-press callback — register once in `DefineSettings` |
| `keybindingSetting.Value.BindingChanged` | Rebind notification — call `UpdateSettings` to refresh UI |

`Module.Update()` polls `_settingDefaultMountBinding.Value.IsTriggering` to implement tap/hold logic with `TapThresholdInMilliseconds`.

## 5. KeybindTriggerType

Enum in `KeybindTriggerType.cs`:
- `Module` — triggered by the module's default mount keybind
- `UserDefined` — triggered by a user-defined radial keybind

Used in `DoKeybindActionAsync(KeybindTriggerType caller)` and `UserDefinedRadialThingSettings.Keybind.Value.Activated`.

## 6. Reference implementations

- `Helper.TriggerKeybind()` — full press/modifiers/delay/release with semaphore
- `Module.DefineSettings()` — wires `BindingChanged += UpdateSettings`, `Activated += ...`, `BlockSequenceFromGw2`, `Enabled = true`
- `Module.Update()` — tap/hold detection using `IsTriggering` and `_settingTapThresholdInMilliseconds`
- `Controls/DrawRadial.HandleShown/HandleHidden` — toggles action camera keybind via `TriggerKeybind`

## 7. Common pitfalls

- **Not guarding with SemaphoreSlim**: rapid repeated triggers overlap and send corrupted key sequences to GW2.
- **Forgetting `await Task.Delay(50)`** between press and release: GW2 may not register the keypress.
- **Not setting `BlockSequenceFromGw2`**: your keybind also fires the in-game action (e.g. opens chat or mounts).
- **Polling `IsTriggering` without tap/hold debounce**: every frame the key is held triggers the action.
- **Not unsubscribing `Activated`/`BindingChanged`**: these are on the `KeyBinding` value object; dispose/cleanup in `Unload` by setting `Enabled = false` and letting the setting be undefined.