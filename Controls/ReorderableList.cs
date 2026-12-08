using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Input;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Mounts.Controls
{
    public class ReorderableListOptions
    {
        public bool ShowAddButton { get; set; } = false;
        public bool ShowDeleteButtons { get; set; } = false;
        public int RowHeight { get; set; } = 40;
        public bool CanScroll { get; set; } = true;
        public string AddButtonText { get; set; } = "Add";
        public string DeleteButtonText { get; set; } = "Delete";
        public string AddPlaceholderText { get; set; } = "New item...";
    }

    public class ReorderableList<T> : Panel
    {
        private List<T> _items;
        private readonly Func<T, int, Control> _renderer;
        private readonly ReorderableListOptions _options;
        private readonly Func<string, T> _createItemFromText;

        private FlowPanel _flow;
        private Panel _addButtonRow;
        private TextBox _addTextBox;
        private StandardButton _addButton;

        private readonly List<ReorderableListItem> _rowItems = new();
        private ReorderableListItem _activeDrag;
        private Panel _placeholder;
        private int _targetIndex;
        private int _dragOffsetY;

        public event Action<T> ItemAdded;
        public event Action<T> ItemRemoved;
        public event Action<int, int> ItemMoved;

        public IReadOnlyList<T> Items => _items;

        public ReorderableList(List<T> items, Func<T, int, Control> renderer, ReorderableListOptions options = null, Func<string, T> createItemFromText = null)
        {
            _items = items ?? new List<T>();
            _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
            _options = options ?? new ReorderableListOptions();
            _createItemFromText = createItemFromText;

            _flow = new FlowPanel
            {
                Parent = this,
                Location = new Point(0, 0),
                FlowDirection = ControlFlowDirection.SingleTopToBottom,
                CanScroll = _options.CanScroll,
                ControlPadding = new Microsoft.Xna.Framework.Vector2(0, 2)
            };

            this.Resized += (_, _) =>
            {
                _flow.Size = new Point(this.Width, this.Height - (_options.ShowAddButton ? 40 : 0));
                Refresh();
            };
            // Debug.WriteLine($\"[ReorderableList] Resized: _flow.Size=({_flow.Width},{_flow.Height}), list Width={this.Width}\");

            BuildRows();

            if (_options.ShowAddButton)
            {
                BuildAddButtonRow();
            }
        }

        private void BuildRows()
        {
            // Clear existing rows
            foreach (var item in _rowItems)
            {
                _flow.RemoveChild(item);
                item.Dispose();
            }
            _rowItems.Clear();

            for (int i = 0; i < _items.Count; i++)
            {
                var item = _items[i];
                var content = _renderer(item, i);

                // Create the row item that hosts the content control
                var rowItem = new ReorderableListItem(content, _options.RowHeight);

                // Set row width to flow width, then update hosted content size accordingly
                rowItem.Width = _flow.Width;
                content.Width = rowItem.Width - 8 - (_options.ShowDeleteButtons ? 84 : 0);
                content.Height = rowItem.Height - 8;

                if (_options.ShowDeleteButtons)
                {
                    var deleteBtn = new StandardButton
                    {
                        Parent = rowItem,
                        Text = _options.DeleteButtonText,
                        Height = 24,
                        Width = 76,
                        Location = new Point(rowItem.Width - 80, (rowItem.Height - 24) / 2)
                    };
                    int deleteIndex = i;
                    deleteBtn.Click += (_, _) => RemoveAt(deleteIndex);
                }

                rowItem.DragStarted += (s) => OnDragStarted(rowItem);
                rowItem.DragEnded += (s) => OnDragEnded(rowItem);

                _flow.Children.Add(rowItem);
                _rowItems.Add(rowItem);
            }
        }

        private void BuildAddButtonRow()
        {
            _addButtonRow = new Panel
            {
                Parent = this,
                Height = 40,
                Width = this.Width,
                Location = new Point(0, this.Height - 40)
            };

            _addTextBox = new TextBox
            {
                Parent = _addButtonRow,
                Text = _options.AddPlaceholderText,
                Location = new Point(4, 8),
                Width = this.Width - 120,
                Height = 24
            };

            _addButton = new StandardButton
            {
                Parent = _addButtonRow,
                Text = _options.AddButtonText,
                Location = new Point(this.Width - 110, 8),
                Width = 100,
                Height = 24
            };

            _addButton.Click += (_, _) =>
            {
                if (_createItemFromText != null && !string.IsNullOrWhiteSpace(_addTextBox.Text) && _addTextBox.Text != _options.AddPlaceholderText)
                {
                    var newItem = _createItemFromText(_addTextBox.Text);
                    _items.Add(newItem);
                    ItemAdded?.Invoke(newItem);
                    Refresh();
                    _addTextBox.Text = string.Empty;
                }
            };
        }

        private void UpdateLayout()
        {
            _flow.Size = new Point(this.Width, this.Height - (_options.ShowAddButton ? 40 : 0));
            foreach (var row in _rowItems)
            {
                row.Width = this.Width;
            }
            if (_addButtonRow != null)
            {
                _addButtonRow.Width = this.Width;
                _addButtonRow.Location = new Point(0, this.Height - 40);
                _addTextBox.Width = Math.Max(100, this.Width - 120);
                _addButton.Location = new Point(this.Width - 110, 8);
            }
        }

        public void Refresh()
        {
            BuildRows();
            UpdateLayout();
            _flow.RecalculateLayout();
        }

        public void RemoveAt(int index)
        {
            if (index < 0 || index >= _items.Count)
                return;

            var removedItem = _items[index];
            _items.RemoveAt(index);
            ItemRemoved?.Invoke(removedItem);
            Refresh();
        }

        public void RemoveItem(T item)
        {
            var index = _items.IndexOf(item);
            if (index >= 0)
            {
                RemoveAt(index);
            }
        }

        private void OnDragStarted(ReorderableListItem item)
        {
            _activeDrag = item;

            var itemScreenTop = _flow.AbsoluteBounds.Y + item.Top - _flow.VerticalScrollOffset;
            _dragOffsetY = Input.Mouse.Position.Y - itemScreenTop;

            _placeholder = new Panel
            {
                Width = item.Width,
                Height = item.Height,
                BackgroundColor = Color.White * 0.35f
            };

            _targetIndex = _flow.Children.IndexOf(item);

            _flow.RemoveChild(item);
            _targetIndex = MathExtensions.Clamp(_targetIndex, 0, _flow.Children.Count);
            _flow.Children.Insert(_targetIndex, _placeholder);

            item.Parent = this;
            item.ZIndex = 9999;
        }

        private void OnDragEnded(ReorderableListItem item)
        {
            _flow.RemoveChild(_placeholder);

            _targetIndex = MathExtensions.Clamp(_targetIndex, 0, _flow.Children.Count);

            _flow.Children.Insert(_targetIndex, item);
            item.Parent = _flow;
            item.ZIndex = 0;

            _flow.RecalculateLayout();

            var newOrder = new List<T>();
            foreach (var child in _flow.Children.OfType<ReorderableListItem>())
            {
                var rowIndex = _rowItems.IndexOf(child);
                if (rowIndex >= 0 && rowIndex < _items.Count)
                {
                    newOrder.Add(_items[rowIndex]);
                }
            }

            bool changed = newOrder.Count != _items.Count;
            if (!changed)
            {
                for (int i = 0; i < newOrder.Count; i++)
                {
                    if (!EqualityComparer<T>.Default.Equals(newOrder[i], _items[i]))
                    {
                        changed = true;
                        break;
                    }
                }
            }

            if (changed)
            {
                var draggedItem = _items[_rowItems.IndexOf(item)];
                int oldIndex = _items.IndexOf(draggedItem);
                _items.Clear();
                _items.AddRange(newOrder);
                ItemMoved?.Invoke(oldIndex, _targetIndex);
            }

            _activeDrag = null;
            _placeholder = null;
        }

        public override void UpdateContainer(GameTime gameTime)
        {
            base.UpdateContainer(gameTime);

            if (_activeDrag != null)
            {
                var mouseY = Input.Mouse.Position.Y - _flow.AbsoluteBounds.Y;
                var logicalMouseY = mouseY + _flow.VerticalScrollOffset;

                _activeDrag.Top = logicalMouseY - _dragOffsetY;

                int index = 0;
                foreach (var ctrl in _flow.Children.Where(c => c != _activeDrag && c != _placeholder))
                {
                    if (logicalMouseY < ctrl.Top + ctrl.Height / 2)
                        break;

                    index++;
                }

                _targetIndex = index;

                _flow.Children.Remove(_placeholder);
                _flow.Children.Insert(_targetIndex, _placeholder);
                _flow.RecalculateLayout();

                const int ScrollMargin = 40;
                const int ScrollSpeed = 16;
                var scrollMax = Math.Max(0, _flow.ContentBounds.Y - _flow.ContentRegion.Height);

                if (mouseY < ScrollMargin && _flow.VerticalScrollOffset > 0)
                {
                    _flow.VerticalScrollOffset = Math.Max(0, _flow.VerticalScrollOffset - ScrollSpeed);
                }
                else if (mouseY > _flow.ContentRegion.Bottom - ScrollMargin)
                {
                    _flow.VerticalScrollOffset = Math.Min(scrollMax, _flow.VerticalScrollOffset + ScrollSpeed);
                }
            }

            foreach (var item in _rowItems)
            {
                if (item != _activeDrag)
                    item.UpdateDragLogic();
            }
        }
    }
}
