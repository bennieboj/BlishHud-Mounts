using Blish_HUD.Controls;
using Microsoft.Xna.Framework;
using System;
using System.Linq;
using Microsoft.Xna.Framework.Graphics;
using Mounts;
using Mounts.Controls;
using Manlaan.Mounts.Things;
using System.Reflection;
using Blish_HUD;

namespace Manlaan.Mounts.Views
{
    public class ThingSettingsView : Container
    {
        private int orderWidth = 80;

        private Panel panel;
        private ReorderableList<Thing> _reorderableList;

        protected ThingsSettings CurrentThingSettings;
        private readonly bool _allowSelection;

        public ThingSettingsView(ThingsSettings currentThingSettings, bool allowSelection = false)
        {
            CurrentThingSettings = currentThingSettings;
            _allowSelection = allowSelection;
            Width = 1000;
            Height = 800;
            panel = new Panel
            {
                CanScroll = false,
                Width = 1000,
                HeightSizingMode = SizingMode.AutoSize,
                Parent = this
            };
            BuildThingSettingsPanel();
        }

        public override void Draw(SpriteBatch spriteBatch, Rectangle drawBounds, Rectangle scissor)
        {
            base.Draw(spriteBatch, drawBounds, scissor);
        }


        protected void BuildThingSettingsPanel()
        {
            panel.ClearChildren();

            int curY = 0;
            var thingsNotYetInSettings = Module._things
                .Where(t => t.IsAvailable)
                .Where(t => !CurrentThingSettings.Things.Any(tt => tt.Equals(t)))
                .ToList();

            // Add control (pluggable Dropdown)
            if (thingsNotYetInSettings.Any())
            {
                Dropdown addThing_Select = new Dropdown()
                {
                    Location = new Point(0, curY),
                    Width = orderWidth,
                    Parent = panel,
                    BasicTooltipText = "Only things that have a keybind in the General Settings tab will show up here."
                };
                thingsNotYetInSettings.ForEach(t => addThing_Select.Items.Add(t.DisplayName));
                addThing_Select.SelectedItem = thingsNotYetInSettings.FirstOrDefault()?.DisplayName;
                var addThing_Button = new StandardButton
                {
                    Parent = panel,
                    Location = new Point(addThing_Select.Right, addThing_Select.Top),
                    Text = Strings.Add
                };
                addThing_Button.Click += (args, sender) =>
                {
                    CurrentThingSettings.AddThing(Module._things.Single(t => t.DisplayName == addThing_Select.SelectedItem));
                    BuildThingSettingsPanel();
                };
                curY = addThing_Select.Bottom + 6;
            }

            // Empty state label
            if (!CurrentThingSettings.Things.Any())
            {
                Label thingInSettings_Label = new Label()
                {
                    Location = new Point(0, curY),
                    AutoSizeWidth = true,
                    AutoSizeHeight = false,
                    Parent = panel,
                    TextColor = Color.Red,
                    Font = GameService.Content.DefaultFont18,
                    Text = "You need to configure something or this context is pointless."
                };
                curY = thingInSettings_Label.Bottom + 6;
            }

            // Reorderable list of things
            if (CurrentThingSettings.Things.Any())
            {
                _reorderableList = new ReorderableList<Thing>(
                    CurrentThingSettings.Things.ToList(),
                    renderer: (thing, index) =>
                    {
                        var isAvailable = thing.IsAvailable;
                        var rowPanel = new Panel
                        {
                            Width = 250,
                            Height = 30,
                            BackgroundColor = Color.Transparent
                        };
                        var label = new Label
                        {
                            Parent = rowPanel,
                            Text = $"{index + 1}. {thing.Name}",
                            Left = 8,
                            Top = 5,
                            Width = 300,
                            Height = 20,
                            AutoSizeHeight = false,
                            TextColor = isAvailable ? Color.White : Color.Red,
                            BasicTooltipText = isAvailable ? null : "No keybind is set in the General Settings tab"
                        };
                        return rowPanel;
                    },
                    options: new ReorderableListOptions
                    {
                        ShowAddButton = false,
                        ShowDeleteButtons = true,
                        RowHeight = 30,
                        CanScroll = true,
                        DeleteButtonText = Strings.Delete,
                        CanDelete = item => true,
                        AllowSelection = _allowSelection
                    }
                );
                _reorderableList.Parent = panel;
                _reorderableList.Width = 600;
                _reorderableList.Height = 1000; // Math.Min(400, CurrentThingSettings.Things.Count * 32 + 20);
                _reorderableList.Location = new Point(0, curY);

                _reorderableList.ItemRemoved += thing =>
                {
                    CurrentThingSettings.RemoveThing(thing);
                    BuildThingSettingsPanel();
                };
                _reorderableList.ItemMoved += (oldIndex, newIndex) =>
                {
                    var newOrder = _reorderableList.Items.Select(t => t.GetType().FullName).ToList();
                    CurrentThingSettings.ThingsSetting.Value = newOrder;
                    BuildThingSettingsPanel();
                };
                _reorderableList.SelectionChanged += thing => { };
            }
        }
    }
}
