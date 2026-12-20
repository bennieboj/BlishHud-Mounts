using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Input;
using Kenedia.Modules.Core.Controls;
using Kenedia.Modules.Core.Structs;
using Manlaan.Mounts.Things;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Mounts.Settings;
using MonoGame.Extended;

namespace Manlaan.Mounts.Controls
{
    /// <summary>
    /// Defines when a radial selection should trigger the selected thing's action.
    /// </summary>
    public enum RadialAcceptanceMode
    {
        /// <summary>Trigger the action when the radial is hidden (after the user releases the keybind).</summary>
        AcceptOnHide,
    }

    /// <summary>
    /// Mounts-specific radial menu that feeds module settings and <see cref="Thing"/> data into
    /// Kenedia's <see cref="Kenedia.Modules.Core.Controls.RadialMenu"/> renderer.
    /// </summary>
    /// <remarks>
    /// Kenedia's <see cref="RadialMenu"/> owns 100% of rendering (slice geometry, gradients, borders, donut hole, fade).
    /// This wrapper only maps Mounts-specific concepts (settings, things, keybinds, action-camera toggle)
    /// into Kenedia's render concepts via virtual overrides.
    /// </remarks>
    /// <summary>
    /// Changes vs GitHub baseline:
    /// 1. Mounts-specific wrapper around Kenedia's RadialMenu: maps Thing data, keybinds, and action-camera toggle
    ///    into Kenedia's render concepts via virtual overrides.
    /// 2. Coordinate fix: spriteBatch.Draw positions converted from back-buffer pixels to screen DIPs
    ///    (center / DpiScale), matching Kenedia's base RadialMenu.DrawSliceContent.
    /// 3. Cone projection fix (Kenedia/RadialMenu.cs): BasicEffect projection now uses SpriteScreen.Width/Height
    ///    (DIPs) instead of back-buffer Viewport dimensions, so cone vertices render at correct screen positions.
    /// 4. DonutHolePercent set dynamically so cone inner edge touches the center icon's corners (no gap).
    /// 5. Center thing: selection ring (DrawCircle) at icon-corner radius when hovered/selected; hit-testing uses
    ///    the same radius so tooltip and hide-trigger match the visible ring.
    /// </summary>
    public class DrawRadialMenu : RadialMenu
    {
        private readonly Helper _helper;
        private readonly TextureCache _textureCache;
        private readonly SemaphoreSlim _showHideSemaphore = new(1, 1);

        private List<Thing> _displayedThings = new();
        private Thing? _selectedThing;
        private Thing? _hoveredThing;
        private RadialThingSettings? _selectedSettings;
        private Thing? _centerThing;

        /// <summary>
        /// When the user's choice is accepted. Defaults to <see cref="RadialAcceptanceMode.AcceptOnHide"/>
        /// to preserve the current Mounts behaviour (action fires when the radial closes).
        /// </summary>
        public RadialAcceptanceMode AcceptanceMode { get; set; } = RadialAcceptanceMode.AcceptOnHide;

        /// <summary>
        /// Event raised when the settings button should be opened.
        /// </summary>
        public EventHandler? OnSettingsButtonClicked;

        /// <summary>
        /// Thing to display in the center of the radial (inside the donut hole).
        /// </summary>
        public Thing? CenterThing
        {
            get => _centerThing;
            set
            {
                _centerThing = value;
                _ = RebuildDisplayedThingsAsync();
            }
        }

        public DrawRadialMenu(Container parent, Helper helper, TextureCache textureCache)
        {
            Parent = parent;
            _helper = helper;
            _textureCache = textureCache;

            Visible = false;
            Padding = Blish_HUD.Controls.Thickness.Zero;

            Shown += async (sender, e) => await HandleShownAsync(sender, e);
            Hidden += async (sender, e) => await HandleHiddenAsync(sender, e);
        }
        /// <summary>
        /// Rebuilds the displayed things list from the triggered radial settings,
        /// accounting for the center thing and tap-thing removal.
        /// </summary>
        private async Task RebuildDisplayedThingsAsync()
        {
            var triggered = _helper.GetTriggeredRadialSettings();
            if (triggered == null)
            {
                _displayedThings.Clear();
                _centerThing = null;
                Slices = 0;
                return;
            }

            _selectedSettings = triggered;

            var things = triggered.AvailableThings.ToList();

            var center = triggered.GetCenterThing();
            if (center != null && center.IsAvailable)
            {
                _centerThing = center;
                if (triggered is ContextualRadialThingSettings contextual && contextual.RemoveCenterThing.Value)
                {
                    things.Remove(center);
                }
            }
            else
            {
                _centerThing = null;
            }

            if (triggered is ContextualRadialThingSettings ctx)
            {
                var tapThing = ctx.GetApplyInstantlyOnTapThing();
                if (tapThing != null && ctx.IsTapApplicable())
                {
                    things.Remove(tapThing);
                }
            }

            _displayedThings = things;
            Slices = _displayedThings.Count;
        }

        /// <inheritdoc />
        protected override void DrawSliceContent(SpriteBatch spriteBatch, bool contains_mouse, Vector2 center, float midAngle, float iconRadius, int sliceIndex)
        {
            if (_displayedThings.Count <= sliceIndex) return;

            var thing = _displayedThings[sliceIndex];
            var texture = _textureCache.GetThingImgFile(thing);
            if (texture == null) return;

            // Match original DrawRadial icon sizing: maxRadialDiameter / 4 * iconSizeModifier
            float maxRadialDiameter = Math.Min(GameService.Graphics.SpriteScreen.Width, GameService.Graphics.SpriteScreen.Height);
            float iconSize = maxRadialDiameter / 4f * Module._settingMountRadialIconSizeModifier.Value;

            float scale = iconSize / (float)texture.Width;

            bool isSelected = _selectedThing == thing;
            float opacity = isSelected ? 1f : Module._settingMountRadialIconOpacity.Value;

            // Screen-space DIPs (absolute), matching Kenedia's base RadialMenu.DrawSliceContent
            // center is back-buffer pixels; convert to screen DIPs, then offset by half icon size (DIPs)
            var drawPos = center / DpiScale - (texture.Bounds.Size.ToVector2() * scale / 2);
            spriteBatch.Draw(texture, drawPos, texture.Bounds, Color.White * opacity, 0, Vector2.Zero, scale, SpriteEffects.None, 1);

            if (contains_mouse)
            {
                _hoveredThing = thing;
                BasicTooltipText = thing.Name;
            }
        }
        /// <inheritdoc />
        protected override ColorGradient GetSliceColors(int index, bool contains_mouse)
        {
            if (_displayedThings.Count <= index) return base.GetSliceColors(index, contains_mouse);

            bool isSelected = _selectedThing == _displayedThings[index];

            if (isSelected)
            {
                return SliceHighlight;
            }

            return base.GetSliceColors(index, contains_mouse);
        }

        /// <inheritdoc />
        protected override async void OnSliceClick(int i)
        {
            if (_displayedThings.Count <= i) return;

            _selectedThing = _displayedThings[i];
            // Action fires on hide (AcceptOnHide), not on click
        }
        /// <inheritdoc />
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            _ = HandleShownAsync(this, e);
        }

        /// <inheritdoc />
        protected override void OnHidden(EventArgs e)
        {
            base.OnHidden(e);
            _ = HandleHiddenAsync(this, e);
        }
        /// <inheritdoc />
        protected override void Paint(SpriteBatch spriteBatch, Rectangle bounds)
        {
            // Refresh displayed things each frame so the slice count matches the current context
            _ = RebuildDisplayedThingsAsync();

            // Apply start angle from module setting (0 = right, converted to radians)
            StartAngle = Module._settingMountRadialStartAngle.Value * MathHelper.TwoPi;

            // Let Kenedia's Paint set MousePos (Input.Mouse.Position * DpiScale, render-space).
            // Center is also set to render-space (DIPs * DpiScale) in HandleShownAsync,
            // so hit-testing (MousePos - Center) stays consistent.
            base.Paint(spriteBatch, bounds);

            // Draw center thing on top of the donut hole
            if (_centerThing != null)
            {
                DrawCenterContent(spriteBatch, _centerThing);
            }
        }

        private void DrawCenterContent(SpriteBatch spriteBatch, Thing thing)
        {
            var texture = _textureCache.GetThingImgFile(thing);
            if (texture == null) return;

            float iconSize = Math.Min(Width, Height) * 0.25f * Module._settingMountRadialIconSizeModifier.Value;
            float scale = iconSize / (float)texture.Width;

            // Screen-space DIPs (absolute), matching Kenedia's base RadialMenu.DrawSliceContent
            var centerDrawPos = Center / DpiScale - (texture.Bounds.Size.ToVector2() * scale / 2);

            // Center hit-testing (same DIP space as cones)
            var centerDip = Center / DpiScale;
            var mousePosDip = GameService.Input.Mouse.Position.ToVector2();
            var distToCenter = Vector2.Distance(mousePosDip, centerDip);
            // Corner distance of the scaled center icon from its center
            var iconHalfSize = texture.Bounds.Size.ToVector2() * scale / 2f;
            var centerCornerRadius = iconHalfSize.Length();
            var centerContainsMouse = distToCenter < centerCornerRadius;
            var centerIsSelected = _selectedThing == thing;

            spriteBatch.Draw(texture, centerDrawPos, texture.Bounds, Color.White, 0, Vector2.Zero, scale, SpriteEffects.None, 1);

            // Center selection ring: highlight when hovered or selected.
            if (centerContainsMouse || centerIsSelected)
            {
                spriteBatch.DrawCircle(centerDip, centerCornerRadius, 32, SliceHighlight.Start, 3f);
            }

            // Tooltip + selection when mouse is over the center thing
            if (centerContainsMouse)
            {
                _hoveredThing = thing;
                BasicTooltipText = thing.Name;
            }
        }
        private async Task HandleShownAsync(object sender, EventArgs e)
        {
            await _showHideSemaphore.WaitAsync();
            try
            {
                if (!GameService.Input.Mouse.CursorIsVisible && !Module._settingMountRadialToggleActionCameraKeyBinding.IsNull)
                {
                    await _helper.TriggerKeybind(Module._settingMountRadialToggleActionCameraKeyBinding, WhichKeybindToRun.Both);
                }

                var maxRadialDiameter = Math.Min(GameService.Graphics.SpriteScreen.Width, GameService.Graphics.SpriteScreen.Height);
                var radiusModifier = Module._settingMountRadialRadiusModifier.Value;
                var size = (int)(maxRadialDiameter * radiusModifier);
                Size = new Point(size, size);
                ClipsBounds = false;

                var centerX = GameService.Graphics.SpriteScreen.Width / 2;
                var centerY = GameService.Graphics.SpriteScreen.Height / 2;

                if (Module._settingMountRadialSpawnAtMouse.Value)
                {
                    var mousePos = Input.Mouse.Position;
                    Location = new Point(mousePos.X - Size.X / 2, mousePos.Y - Size.Y / 2);
                    Center = mousePos.ToVector2() * DpiScale;
                }
                else
                {
                    Microsoft.Xna.Framework.Input.Mouse.SetPosition(
                        GameService.Graphics.WindowWidth / 2,
                        GameService.Graphics.WindowHeight / 2);
                    Location = new Point(centerX - Size.X / 2, centerY - Size.Y / 2);
                    Center = new Vector2(centerX, centerY) * DpiScale;
                }

                // Make the cones start at the center icon's corners so they touch
                // the center selection circle with no gap (matches mouse detection).
                float centerIconSize = Math.Min(Size.X, Size.Y) * 0.25f * Module._settingMountRadialIconSizeModifier.Value;
                float centerCornerRadiusDip = centerIconSize / (float)Math.Sqrt(2);
                float radiusDip = Math.Min(Size.X, Size.Y) / 2f;
                if (radiusDip > 0)
                {
                    DonutHolePercent = MathHelper.Clamp(centerCornerRadiusDip / radiusDip, 0f, 0.95f);
                }
            }
            finally
            {
                _showHideSemaphore.Release();
            }
        }

        private async Task HandleHiddenAsync(object sender, EventArgs e)
        {
            await _showHideSemaphore.WaitAsync();
            try
            {
                // Center is in back-buffer space; convert to DIPs to compare with Input.Mouse.Position (DIPs)
                var centerDip = Center / DpiScale;
                var mousePosDip = GameService.Input.Mouse.Position.ToVector2();
                var distToCenter = Vector2.Distance(mousePosDip, centerDip);

                // Compute center-selection radius (distance from center to edge of center icon, in DIPs)
                var maxRadialDiameter = Math.Min(GameService.Graphics.SpriteScreen.Width, GameService.Graphics.SpriteScreen.Height);
                var thingIconSize = maxRadialDiameter / 4f * Module._settingMountRadialIconSizeModifier.Value;
                var centerSelectionRadius = thingIconSize;

                Thing? thingToTrigger;
                if (_centerThing != null && distToCenter < centerSelectionRadius)
                {
                    thingToTrigger = _centerThing;
                }
                else
                {
                    thingToTrigger = _selectedThing ?? _hoveredThing;
                }

                if (thingToTrigger != null)
                {
                    _selectedThing = thingToTrigger;
                    await TriggerSelectedThingAsync(unconditionallyDoAction: false);
                }
            }
            finally
            {
                _showHideSemaphore.Release();
            }

            _selectedThing = null;
            _hoveredThing = null;
            _selectedSettings = null;
            _centerThing = null;
            _displayedThings.Clear();
            Slices = 0;
        }

        private async Task TriggerSelectedThingAsync(bool unconditionallyDoAction)
        {
            var thing = _selectedThing;
            if (thing == null) return;

            if (_selectedSettings is ContextualRadialThingSettings contextual)
            {
                unconditionallyDoAction = contextual.UnconditionallyDoAction.Value;
            }

            await thing.DoAction(unconditionallyDoAction, true);
        }

        protected override void DisposeControl()
        {
            _showHideSemaphore?.Dispose();
            base.DisposeControl();
        }
    }
}