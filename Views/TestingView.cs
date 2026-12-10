using Blish_HUD.Controls;
using Blish_HUD.Graphics.UI;
using Microsoft.Xna.Framework;
using Mounts.Controls;
using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Manlaan.Mounts.Views
{
    public class TestingView : View, IReorderableListItemContent
    {
        private readonly TextureCache textureCache;
        private ReorderableList<string> _list;

        // This field will hold the text content used by the item renderer, if needed for context.
        private string _currentItemText;

        public TestingView(TextureCache textureCache)
        {
            this.textureCache = textureCache;
            InitializeList();
        }

        private void InitializeList()
        {
            // 1. Initial Data Setup
            var items = new List<string>
            {
                "Item Alpha", "Beta Gamma", "Delta Epsilon", "Zeta Eta", "Kappa Iota"
            };

            // 2. Define the Item Renderer (Func<T, int, Control>)
            Func<string, int, Control> renderer = (item, index) =>
            {
                // The core logic for rendering a single item row
                var panel = new Panel
                {
                    Width = 400,
                    Height = 36,
                    BackgroundColor = Color.CornflowerBlue * 0.8f
                };

                var label = new Label
                {
                    Parent = panel,
                    // Use the item string here, which is the 'T' in ReorderableList<T>
                    Text = $"{index + 1}. {item}",
                    Left = 8,
                    Top = 8,
                    Width = 360,
                    Height = 20,
                    AutoSizeHeight = true
                };

                // The delete button logic must be handled within the context of the list item
                // Since we are creating the full row, the list itself handles the delete callback.
                // We just provide the visual element here.

                return panel;
            };

            // 3. Define the Item Creator (Func<string, T>)
            Func<string, string> createItem = text => text;

            // 4. Create the ReorderableList instance
            _list = new ReorderableList<string>(
                items,
                renderer: renderer,
                options: new ReorderableListOptions
                {
                    ShowAddButton = true,
                    ShowDeleteButtons = true,
                    RowHeight = 36,
                    CanScroll = true,
                    AddButtonText = "Add New Item",
                    DeleteButtonText = "Delete Row",
                    AddPlaceholderText = "Enter new item name..."
                },
                createItemFromText: createItem
            );
        }

        protected override void Build(Container buildPanel)
        {
            Debug.WriteLine($"[TestingView] Build START: buildPanel.Width={buildPanel.Width}, buildPanel.Height={buildPanel.Height}, _list!=null={_list != null}");
            // Add the ReorderableList to the main build panel
            _list.Parent = buildPanel;
            _list.Width = 400;
            _list.Height = 400;
            _list.Location = new Point(0, 0);
            Debug.WriteLine($"[TestingView] Build END: _list.Width={_list.Width}, _list.Height={_list.Height}, _list.Parent={_list.Parent != null}, _list.Items.Count={_list.Items.Count}");
        }

        // Implementation of IReorderableListItemContent
        public Control CreateContent()
        {
            // Returning null or an empty panel if the view itself is not intended to be a list item
            return new Panel();
        }
    }
}

