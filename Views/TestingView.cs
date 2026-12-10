using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Graphics.UI;
using Blish_HUD.Settings;
using Microsoft.Xna.Framework;
using Mounts.Controls;
using Mounts.Settings;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Manlaan.Mounts.Views
{
    public class TestingView : View, IReorderableListItemContent
    {
        private readonly TextureCache textureCache;

        // List 1: text-based add (existing)
        private ReorderableList<string> _list1;
        private Label _list1MovedLabel;

        // List 2: dropdown-based add (new pluggable add control)
        private ReorderableList<string> _list2;
        private Dropdown _list2AddDropdown;

        // Selection display (external to the lists)
        private Label _selectionLabel;

        // Settings persistence
        private SettingEntry<List<string>> _testSetting;

        public TestingView(TextureCache textureCache)
        {
            this.textureCache = textureCache;
        }

        private static Func<string, int, Control> MakeRenderer(ReorderableList<string> list)
        {
            return (item, index) =>
            {
                var panel = new Panel
                {
                    Width = 400,
                    Height = 36,
                    //BackgroundColor = Color.CornflowerBlue * 0.8f
                };

                var label = new Label
                {
                    Parent = panel,
                    Text = $"{index + 1}. {item}",
                    Left = 8,
                    Top = 8,
                    Width = 300,
                    Height = 20,
                    AutoSizeHeight = true
                };

                if (!item.StartsWith("Z", StringComparison.OrdinalIgnoreCase))
                {
                    var lockLabel = new Label
                    {
                        Parent = panel,
                        Text = "(locked)",
                        Left = 310,
                        Top = 8,
                        Width = 60,
                        Height = 20,
                        TextColor = Color.Gray
                    };
                }

                return panel;
            };
        }

        protected override void Build(Container buildPanel)
        {
            Debug.WriteLine($"[TestingView] Build START: buildPanel.Width={buildPanel.Width}, buildPanel.Height={buildPanel.Height}");

            // --- Settings persistence ---
            // Define a setting that survives module reloads so we can test persistence.
            if (!Module.settingscollection.ContainsSetting("TestReorderableListItems"))
            {
                _testSetting = Module.settingscollection.DefineSetting(
                    "TestReorderableListItems",
                    new List<string> { "Item Alpha", "Beta Gamma", "Delta Epsilon", "Zeta Eta", "Kappa Iota" }
                );
            }
            else
            {
                _testSetting = Module.settingscollection["TestReorderableListItems"] as SettingEntry<List<string>>;
            }

            var settingValueLabel = new Label
            {
                Parent = buildPanel,
                Location = new Point(10, 10),
                Width = 700,
                AutoSizeHeight = true,
                WrapText = true,
                TextColor = Color.Yellow,
                Font = GameService.Content.DefaultFont18,
                Text = "Setting (persisted): " + string.Join(", ", _testSetting.Value)
            };

            var settingNoteLabel = new Label
            {
                Parent = buildPanel,
                Location = new Point(10, settingValueLabel.Bottom + 6),
                Width = 700,
                AutoSizeHeight = true,
                WrapText = true,
                TextColor = Color.Gray,
                Font = GameService.Content.DefaultFont14,
                Text = "Changes to the lists below are written to this setting. Reload the module to verify persistence."
            };

            var panelPadding = 10;
            var listTop = settingNoteLabel.Bottom + panelPadding;

            // =====================================================================
            // List 1: text-based add (original, unchanged)
            // =====================================================================
            var list1Label = new Label
            {
                Parent = buildPanel,
                Location = new Point(10, listTop),
                Width = 300,
                AutoSizeHeight = false,
                Text = "List 1 — Text add (TextBox):",
                TextColor = Color.White,
                Font = GameService.Content.DefaultFont18
            };

            var items1 = _testSetting.Value.ToList();
            _list1 = new ReorderableList<string>(
                items1,
                renderer: MakeRenderer(_list1),
                options: new ReorderableListOptions
                {
                    ShowAddButton = true,
                    ShowDeleteButtons = true,
                    RowHeight = 36,
                    CanScroll = true,
                    AddButtonText = "Add",
                    DeleteButtonText = "Del",
                    AddPlaceholderText = "Enter new item...",
                    CanDelete = item => !(item as string).StartsWith("Z", StringComparison.OrdinalIgnoreCase)
                },
                createItemFromText: text => text
            );

            _list1.Parent = buildPanel;
            _list1.Width = 420;
            _list1.Height = 220;
            _list1.Location = new Point(10, listTop + 26);

            _list1.ItemAdded += item => { _testSetting.Value = _list1.Items.ToList(); };
            _list1.ItemRemoved += item => { _testSetting.Value = _list1.Items.ToList(); };
            _list1.ItemMoved += (oldIndex, newIndex) =>
            {
                _testSetting.Value = _list1.Items.ToList();
                _list1MovedLabel.Text = $"Moved: index {oldIndex} → {newIndex}";
            };
            _list1.SelectionChanged += item =>
            {
                _selectionLabel.Text = item == null ? "Selected: (none)" : $"Selected: {item}";
            };

            _list1MovedLabel = new Label
            {
                Parent = buildPanel,
                Location = new Point(10, _list1.Bottom + 6),
                Width = 400,
                AutoSizeHeight = false,
                Text = "Moved: —",
                TextColor = Color.LightGreen,
                Font = GameService.Content.DefaultFont16
            };

            // =====================================================================
            // List 2: dropdown-based add (new pluggable add control)
            // =====================================================================
            var list2Top = _list1MovedLabel.Bottom + panelPadding;

            var list2Label = new Label
            {
                Parent = buildPanel,
                Location = new Point(10, list2Top),
                Width = 300,
                AutoSizeHeight = false,
                Text = "List 2 — Dropdown add (pluggable):",
                TextColor = Color.White,
                Font = GameService.Content.DefaultFont18
            };

            var items2 = new List<string> { "Red", "Green", "Blue", "Yellow", "Zebra" };
            _list2 = new ReorderableList<string>(
                items2,
                renderer: MakeRenderer(_list2),
                options: new ReorderableListOptions
                {
                    ShowAddButton = true,
                    ShowDeleteButtons = true,
                    RowHeight = 36,
                    CanScroll = true,
                    AddButtonText = "Add",
                    DeleteButtonText = "Del",
                    AddPlaceholderText = "Select from dropdown",
                    CanDelete = item => !(item as string).StartsWith("Z", StringComparison.OrdinalIgnoreCase),
                    AllowSelection = true,
                    AddControlFactory = () =>
                    {
                        _list2AddDropdown = new Dropdown
                        {
                            Width = 140,
                            Height = 24
                        };
                        foreach (var opt in new[] { "Red", "Green", "Blue", "Yellow", "Orange", "Purple", "Zebra" })
                            _list2AddDropdown.Items.Add(opt);
                        _list2AddDropdown.SelectedItem = "Red";
                        return _list2AddDropdown;
                    },
                    OnAdd = () =>
                    {
                        var selected = _list2AddDropdown.SelectedItem;
                        if (!string.IsNullOrEmpty(selected) && !_list2.Items.Contains(selected))
                        {
                            _list2.AddItem(selected);
                        }
                    }
                }
            );

            _list2.Parent = buildPanel;
            _list2.Width = 420;
            _list2.Height = 220;
            _list2.Location = new Point(10, list2Top + 26);

            _list2.ItemAdded += item =>
            {
                _selectionLabel.Text = $"Selected: {item}";
            };
            _list2.ItemRemoved += item => { };
            _list2.ItemMoved += (oldIndex, newIndex) =>
            {
                // Could write to a second setting here too
            };
            _list2.SelectionChanged += item =>
            {
                _selectionLabel.Text = item == null ? "Selected: (none)" : $"Selected: {item}";
            };

            // =====================================================================
            // Selection display (external to both lists)
            // =====================================================================
            var selectionLabelTop = _list2.Bottom + panelPadding;

            _selectionLabel = new Label
            {
                Parent = buildPanel,
                Location = new Point(10, selectionLabelTop),
                Width = 500,
                AutoSizeHeight = false,
                Text = "Selected: (none)",
                TextColor = Color.Cyan,
                Font = GameService.Content.DefaultFont18
            };

            Debug.WriteLine($"[TestingView] Build END: list1.Items.Count={_list1.Items.Count}, list2.Items.Count={_list2.Items.Count}");
        }

        // Implementation of IReorderableListItemContent
        public Control CreateContent()
        {
            // Returning null or an empty panel if the view itself is not intended to be a list item
            return new Panel();
        }
    }
}

