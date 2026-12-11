using Blish_HUD.Controls;
using Microsoft.Xna.Framework;
using Blish_HUD;
using System.Diagnostics;
using System.Linq;
using Blish_HUD.Graphics.UI;
using Mounts;
using Mounts.Settings;
using System;
using Mounts.Controls;

namespace Manlaan.Mounts.Views
{
    class IconThingSettingsView : View
    {
        private int totalWidth = 2500;
        private int labelWidth = 180;

        private Panel IconSettingsListPanel;
        private Panel IconSettingsDetailPanel;

        private IconThingSettings currentIconSettings;
        private ReorderableList<IconThingSettings> _reorderableList;
        private Container _buildPanel;
        private ThingSettingsView _thingSettingsView = null;
        
        public IconThingSettingsView()
        {
            
        }
        private Panel CreateDefaultPanel(Container buildPanel, Point location, int width)
        {
            return new Panel {
                CanScroll = false,
                Parent = buildPanel,
                HeightSizingMode = SizingMode.AutoSize,
                Width = width,
                Location = location
            };
        }

        protected override void Build(Container buildPanel) {
            _buildPanel = buildPanel;

            Label labelExplanation = new Label()
            {
                Location = new Point(10, 10),
                Width = 800,
                AutoSizeHeight = true,
                WrapText = true,
                Parent = buildPanel,
                TextColor = Color.Red,
                Font = GameService.Content.DefaultFont18,
                Text = "These icon settings configure which actions are being displayed in the icon rows and corner icons.\nFor more info, see the documentation.".Replace(" ", "  "),
                HorizontalAlignment = HorizontalAlignment.Left
            };

            var documentationButton = new StandardButton
            {
                Parent = buildPanel,
                Location = new Point(labelExplanation.Right, labelExplanation.Top),
                Text = Strings.Documentation_Button_Label
            };
            documentationButton.Click += (args, sender) => {
                Process.Start("https://github.com/bennieboj/BlishHud-Mounts/#settings");
            };

            var panelPadding = 20;

            IconSettingsListPanel = CreateDefaultPanel(buildPanel, new Point(panelPadding, labelExplanation.Bottom + panelPadding), totalWidth);
            IconSettingsDetailPanel = CreateDefaultPanel(buildPanel, new Point(10, 600), totalWidth);

            currentIconSettings = Module.IconThingSettings.Single(settings => settings.IsDefault);

            BuildIconSettingsListPanel();

            BuildIconSettingsDetailPanel();
        }

        private void BuildIconSettingsListPanel()
        {
            IconSettingsListPanel.ClearChildren();

            int curY = 10;

            _reorderableList = new ReorderableList<IconThingSettings>(
                Module.IconThingSettings,
                renderer: (iconSettings, index) =>
                {
                    var rowPanel = new Panel
                    {
                        Width = 600,
                        Height = 30,
                        BackgroundColor = Color.Transparent
                    };

                    var idLabel = new Label
                    {
                        Parent = rowPanel,
                        Text = $"{iconSettings.Id}: ",
                        Left = 8,
                        Top = 5,
                        Width = labelWidth,
                        Height = 20,
                        AutoSizeHeight = false,
                        HorizontalAlignment = HorizontalAlignment.Left,
                    };

                    var nameLabel = new Label
                    {
                        Parent = rowPanel,
                        Text = iconSettings.Name.Value,
                        Left = idLabel.Right + 5,
                        Top = 5,
                        Width = labelWidth,
                        Height = 20,
                        AutoSizeHeight = false,
                        HorizontalAlignment = HorizontalAlignment.Left,
                    };

                    var enabledLabel = new Label
                    {
                        Parent = rowPanel,
                        Text = iconSettings.IsEnabled.Value ? "Yes" : "No",
                        Left = nameLabel.Right + 5,
                        Top = 5,
                        Width = labelWidth,
                        Height = 20,
                        AutoSizeHeight = false,
                        HorizontalAlignment = HorizontalAlignment.Center,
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
                    CanDelete = item => !(item as IconThingSettings)?.IsDefault ?? true,
                    AllowSelection = true
                }
            );

            _reorderableList.Parent = IconSettingsListPanel;
            _reorderableList.Width = IconSettingsListPanel.Width - 20;
            _reorderableList.Height = Math.Min(450, Module.IconThingSettings.Count * 32 + 30);
            _reorderableList.Location = new Point(0, curY);

            _reorderableList.ItemRemoved += iconSettings =>
            {
                RemoveIcon(iconSettings);
            };
            _reorderableList.ItemMoved += (oldIndex, newIndex) =>
            {
                var movedItem = Module.IconThingSettings[oldIndex];
                Module.IconThingSettings.RemoveAt(oldIndex);
                Module.IconThingSettings.Insert(newIndex, movedItem);

                Module._settingDrawIconIds.Value = Module.IconThingSettings
                    .Select(ics => ics.Id)
                    .ToList();

                BuildIconSettingsListPanel();
            };
            _reorderableList.SelectionChanged += thing =>
            {
                currentIconSettings = thing;
                BuildIconSettingsDetailPanel();
            };

            _reorderableList.SelectedItem = currentIconSettings;

            curY += _reorderableList.Height + 10;

            var addIconThingsSettings_Button = new StandardButton
            {
                Parent = IconSettingsListPanel,
                Location = new Point(0, curY),
                Text = Strings.Add,
                Enabled = Module._settingDrawIconIds.Value.Count <= 5
            };
            addIconThingsSettings_Button.Click += (args, sender) =>
            {
                int nextId = Module._settingDrawIconIds.Value.OrderByDescending(id => id).First() + 1;
                Module.IconThingSettings.Add(new IconThingSettings(Module.settingscollection, nextId));
                Module._settingDrawIconIds.Value = Module._settingDrawIconIds.Value.Append(nextId).ToList();
                BuildIconSettingsListPanel();
                currentIconSettings = Module.IconThingSettings.Last();
                BuildIconSettingsDetailPanel();
            };
        }

        private void RemoveIconAt(int index)
        {
            var toRemove = Module.IconThingSettings[index];
            RemoveIcon(toRemove);
        }

        private void RemoveIcon(IconThingSettings iconSettings)
        {
            int deleteIndex = Module.IconThingSettings.IndexOf(iconSettings);
            Module.IconThingSettings = Module.IconThingSettings.Where(ics => ics.Id != iconSettings.Id).ToList();
            iconSettings.DeleteFromSettings(Module.settingscollection);
            Module._settingDrawIconIds.Value = Module._settingDrawIconIds.Value.Where(id => id != iconSettings.Id).ToList();

            var newindex = Math.Min(deleteIndex, Module.IconThingSettings.Count - 1);
            if (newindex >= 0)
            {
                currentIconSettings = Module.IconThingSettings.ElementAt(newindex);
            }
            else
            {
                currentIconSettings = Module.IconThingSettings.First();
            }
            BuildIconSettingsListPanel();
            BuildIconSettingsDetailPanel();
        }

        private void BuildIconSettingsDetailPanel()
        {
            if (_thingSettingsView != null)
            {
                _thingSettingsView.Dispose();
                _thingSettingsView = null;
            }

            IconSettingsDetailPanel.ClearChildren();

            Label radialSettingsName_Label = new Label()
            {
                Location = new Point(0, 0),
                Width = labelWidth,
                AutoSizeHeight = false,
                WrapText = false,
                Parent = IconSettingsDetailPanel,
                Text = "Name: "
            };

            var curY = 0;
            if (currentIconSettings.IsDefault)
            {
                Label radialSettingsNameValue_Label = new Label()
                {
                    Location = new Point(radialSettingsName_Label.Right + 5, 0),
                    Width = labelWidth,
                    Parent = IconSettingsDetailPanel,
                    Text = $"{currentIconSettings.Name.Value}"
                };
                curY = radialSettingsNameValue_Label.Bottom;
            }
            else
            {
                TextBox radialSettingsName_TextBox = new TextBox()
                {
                    Location = new Point(radialSettingsName_Label.Right + 5, 0),
                    Width = labelWidth,
                    Parent = IconSettingsDetailPanel,
                    Text = $"{currentIconSettings.Name.Value}"
                };
                radialSettingsName_TextBox.TextChanged += delegate {
                    currentIconSettings.Name.Value = radialSettingsName_TextBox.Text;
                    BuildIconSettingsListPanel();
                };
                curY = radialSettingsName_TextBox.Bottom;
            }

            Label radialSettingsIsEnabled_Label = new Label()
            {
                Location = new Point(0, curY + 6),
                Width = labelWidth,
                AutoSizeHeight = false,
                WrapText = false,
                Parent = IconSettingsDetailPanel,
                Text = "Enabled",
                BasicTooltipText = "Disabled icon rows are not displayed.",
            };
            Checkbox radialSettingsIsEnabled_Checkbox = new Checkbox()
            {
                Size = new Point(20, 20),
                Parent = IconSettingsDetailPanel,
                Checked = currentIconSettings.IsEnabled.Value,
                Location = new Point(radialSettingsIsEnabled_Label.Right + 5, radialSettingsIsEnabled_Label.Top - 1),
            };
            radialSettingsIsEnabled_Checkbox.CheckedChanged += delegate {
                currentIconSettings.IsEnabled.Value = radialSettingsIsEnabled_Checkbox.Checked;
                BuildIconSettingsListPanel();
            };

            var nextY = radialSettingsIsEnabled_Label.Bottom;
            if (currentIconSettings.IsDefault)
            {
                Label radialSettingsDisplayCornerIcons_Label = new Label()
                {
                    Location = new Point(0, radialSettingsIsEnabled_Label.Bottom + 6),
                    Width = labelWidth,
                    AutoSizeHeight = false,
                    WrapText = false,
                    Parent = IconSettingsDetailPanel,
                    Text = "Enable corner icons: ",
                    BasicTooltipText = "Use these actions also for corner icons, only available on the default icon settings."
                };
                Checkbox radialSettingsDisplayCornerIcons_Checkbox = new Checkbox()
                {
                    Size = new Point(20, 20),
                    Parent = IconSettingsDetailPanel,
                    Checked = currentIconSettings.DisplayCornerIcons.Value,
                    Location = new Point(radialSettingsDisplayCornerIcons_Label.Right + 5, radialSettingsDisplayCornerIcons_Label.Top - 1),
                };
                radialSettingsDisplayCornerIcons_Checkbox.CheckedChanged += delegate {
                    currentIconSettings.DisplayCornerIcons.Value = radialSettingsDisplayCornerIcons_Checkbox.Checked;
                };
                nextY = radialSettingsDisplayCornerIcons_Label.Bottom;
            }

            Label radialSettingsIsEnabledInCompetitiveMaps_Label = new Label()
            {
                Location = new Point(0, nextY + 6),
                Width = labelWidth,
                AutoSizeHeight = false,
                WrapText = false,
                Parent = IconSettingsDetailPanel,
                Text = "Enabled in competitive maps",
                BasicTooltipText = "Disabled icon rows are not displayed.",
            };
            Checkbox radialSettingsIsEnabledInCompetitiveMaps_Checkbox = new Checkbox()
            {
                Size = new Point(20, 20),
                Parent = IconSettingsDetailPanel,
                Checked = currentIconSettings.IsEnabledInCompetitiveMaps.Value,
                Location = new Point(radialSettingsIsEnabledInCompetitiveMaps_Label.Right + 5, radialSettingsIsEnabledInCompetitiveMaps_Label.Top - 1),
            };
            radialSettingsIsEnabledInCompetitiveMaps_Checkbox.CheckedChanged += delegate {
                currentIconSettings.IsEnabledInCompetitiveMaps.Value = radialSettingsIsEnabledInCompetitiveMaps_Checkbox.Checked;
            };


            Label settingManualOrientation_Label = new Label()
            {
                Location = new Point(0, radialSettingsIsEnabledInCompetitiveMaps_Label.Bottom + 6),
                Width = 75,
                AutoSizeHeight = false,
                WrapText = false,
                Parent = IconSettingsDetailPanel,
                Text = "Orientation: ",
                BasicTooltipText = "The orientation of the icon row, either horizontal or vertical."
            };
            Dropdown settingManualOrientation_Select = new Dropdown()
            {
                Location = new Point(settingManualOrientation_Label.Right + 5, settingManualOrientation_Label.Top - 4),
                Width = 100,
                Parent = IconSettingsDetailPanel,
            };
            foreach (IconOrientation s in Enum.GetValues(typeof(IconOrientation)))
            {
                settingManualOrientation_Select.Items.Add(s.ToString());
            }
            settingManualOrientation_Select.SelectedItem = currentIconSettings.Orientation.Value.ToString();
            settingManualOrientation_Select.ValueChanged += delegate {
                currentIconSettings.Orientation.Value = (IconOrientation) Enum.Parse(typeof(IconOrientation), settingManualOrientation_Select.SelectedItem);
            };

            Label settingManualWidth_Label = new Label()
            {
                Location = new Point(0, settingManualOrientation_Label.Bottom + 6),
                Width = 75,
                AutoSizeHeight = false,
                WrapText = false,
                Parent = IconSettingsDetailPanel,
                Text = "Icon Size: ",
                BasicTooltipText = "The icon size of actions in the row."
            };
            TrackBar settingImgWidth_Slider = new TrackBar()
            {
                Location = new Point(settingManualWidth_Label.Right + 5, settingManualWidth_Label.Top),
                Width = 220,
                MaxValue = 200,
                MinValue = 0,
                Value = currentIconSettings.Size.Value,
                Parent = IconSettingsDetailPanel,
            };
            settingImgWidth_Slider.ValueChanged += delegate { 
                currentIconSettings.Size.Value = (int)settingImgWidth_Slider.Value;
                settingImgWidth_Slider.BasicTooltipText = $"{currentIconSettings.Size.Value}";
            };

            Label settingManualOpacity_Label = new Label()
            {
                Location = new Point(0, settingManualWidth_Label.Bottom + 6),
                Width = 75,
                AutoSizeHeight = false,
                WrapText = false,
                Parent = IconSettingsDetailPanel,
                Text = "Opacity: ",
                BasicTooltipText = "The opacity of actions in the row."
            };
            TrackBar settingOpacity_Slider = new TrackBar()
            {
                Location = new Point(settingManualOpacity_Label.Right + 5, settingManualOpacity_Label.Top),
                Width = 220,
                MaxValue = 100,
                MinValue = 0,
                Value = currentIconSettings.Opacity.Value * 100,
                Parent = IconSettingsDetailPanel,
            };
            settingOpacity_Slider.ValueChanged += delegate {
                currentIconSettings.Opacity.Value = settingOpacity_Slider.Value / 100;
                settingImgWidth_Slider.BasicTooltipText = $"{currentIconSettings.Opacity.Value}";
            };

            Label radialSettingsIsDraggingEnabled_Label = new Label()
            {
                Location = new Point(0, settingManualOpacity_Label.Bottom + 6),
                Width = labelWidth,
                AutoSizeHeight = false,
                WrapText = false,
                Parent = IconSettingsDetailPanel,
                Text = "Drag: ",
                BasicTooltipText = "Option to enable repositioning the icon row using the white icon at the beginning of the row."
            };
            Checkbox radialSettingsIsDraggingEnabled_Checkbox = new Checkbox()
            {
                Size = new Point(20, 20),
                Parent = IconSettingsDetailPanel,
                Checked = currentIconSettings.IsDraggingEnabled.Value,
                Location = new Point(radialSettingsIsDraggingEnabled_Label.Right + 5, radialSettingsIsDraggingEnabled_Label.Top - 1),
            };
            radialSettingsIsDraggingEnabled_Checkbox.CheckedChanged += delegate {
                currentIconSettings.IsDraggingEnabled.Value = radialSettingsIsDraggingEnabled_Checkbox.Checked;
            };

            _thingSettingsView = new ThingSettingsView(currentIconSettings)
            {
                Location = new Point(800, 50),
                Parent = _buildPanel
            };

            _reorderableList.SelectedItem = currentIconSettings;
        }
    }
}
