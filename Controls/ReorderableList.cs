using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Input;
using Microsoft.Xna.Framework;
using System;
using System.Collections.Generic;
using System.Diagnostics;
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

        /// <summary>
        /// If set, creates a custom control (e.g. Dropdown) for the add row instead of the default TextBox.
        /// The control is placed in the add button row. The caller is responsible for reading its value in <see cref="OnAdd"/>.
        /// </summary>
        public Func<Control> AddControlFactory { get; set; }

        /// <summary>
        /// Called when the Add button is clicked. The caller should read the custom add control's value
        /// and call <see cref="ReorderableList{T}.AddItem(T)"/> to add the item.
        /// </summary>
        public Action OnAdd { get; set; }

        /// <summary>
        /// If set, determines whether the delete button is shown for a specific item.
        /// Receives the item as <see cref="object"/>; cast to <typeparamref name="T"/> as needed.
        /// </summary>
        public Func<object, bool> CanDelete { get; set; }

        /// <summary>
        /// If true (default), clicking a row selects it and raises <see cref="SelectionChanged"/>.
        /// </summary>
        public bool AllowSelection { get; set; } = true;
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
        private Control _addControl;          // pluggable add control (Dropdown, etc.)
        private StandardButton _addButton;

        private readonly List<ReorderableListItem> _rowItems = new();
        private ReorderableListItem _activeDrag;
        private Panel _placeholder;
        private int _targetIndex;
        private int _dragOffsetY;

        private T? _selectedItem;
        private int? _selectedIndex;
        private bool _isRefreshing;

        public event Action<T> ItemAdded;
        public event Action<T> ItemRemoved;
        public event Action<int, int> ItemMoved;
        public event Action<T> SelectionChanged;

        public IReadOnlyList<T> Items => _items;
        public T? SelectedItem
        {
            get => _selectedItem;
            set
            {
                // Avoid re-selecting the same item (prevents recursion when called from SelectionChanged handlers)
                if (EqualityComparer<T?>.Default.Equals(_selectedItem, value))
                    return;

                if (value == null)
                {
                    ClearSelection();
                    return;
                }
                var index = _items.IndexOf(value);
                if (index >= 0)
                    SelectItem(index);
                else
                    ClearSelection();
            }
        }
        public int? SelectedIndex => _selectedIndex;

        public ReorderableList(List<T> items, Func<T, int, Control> renderer, ReorderableListOptions options = null, Func<string, T> createItemFromText = null)
        {
            _items = items ?? new List<T>();
            _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
            _options = options ?? new ReorderableListOptions();
            _createItemFromText = createItemFromText;
            Debug.WriteLine($"[ReorderableList] Ctor: count={_items.Count}, rowHeight={_options.RowHeight}, ShowAddButton={_options.ShowAddButton}, initial w={this.Width}, h={this.Height}, _flow.W={_flow?.Width}, _flow.H={_flow?.Height}");

            _flow = new FlowPanel
            {
                Parent = this,
                Location = new Point(0, 0),
                FlowDirection = ControlFlowDirection.SingleTopToBottom,
                CanScroll = _options.CanScroll,
                ControlPadding = new Microsoft.Xna.Framework.Vector2(0, 2)
            };
            Debug.WriteLine($"[ReorderableList] _flow created: W={_flow.Width}, H={_flow.Height}");

            this.Resized += (_, _) =>
            {
                Debug.WriteLine($"[ReorderableList] Resized FIRED: list=({this.Width},{this.Height}), _flow before=({_flow.Width},{_flow.Height})");
                _flow.Size = new Point(this.Width, this.Height - (_options.ShowAddButton ? 40 : 0));
                Debug.WriteLine($"[ReorderableList] Resized: _flow after=({_flow.Width},{_flow.Height})");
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
            Debug.WriteLine($"[ReorderableList] BuildRows START: _flow.Width={_flow.Width}, _items.Count={_items.Count}");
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

                // Size row to fit content + delete button, not full flow width.
                // This keeps the selection highlight from extending "way beyond" the delete button.
                var deleteButtonWidth = _options.ShowDeleteButtons ? 84 : 0;
                content.Height = rowItem.Height - 8;
                // Keep renderer-specified content width (e.g. 400 or 600), don't override with flow width
                rowItem.Width = content.Width + 8 + deleteButtonWidth;
                Debug.WriteLine($"[ReorderableList] BuildRows row {i}: rowItem.Width={rowItem.Width}, content.Width={content.Width}, content.Height={content.Height}");

                if (_options.ShowDeleteButtons && (_options.CanDelete == null || _options.CanDelete(item)))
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

                if (_options.AllowSelection)
                {
                    int selectIndex = i;
                    rowItem.LeftMouseButtonReleased += (_, _) =>
                    {
                        if (_activeDrag == null)
                        {
                            SelectItem(selectIndex);
                        }
                    };
                }

                _flow.Children.Add(rowItem);
                rowItem.Parent = _flow;  // Establish parent so AbsoluteBounds resolves correctly
                _rowItems.Add(rowItem);
                Debug.WriteLine($"[ReorderableList] BuildRows row {i}: added to _flow, _flow.Children.Count={_flow.Children.Count}");
            }
            Debug.WriteLine($"[ReorderableList] BuildRows END: _rowItems.Count={_rowItems.Count}, _flow.Children.Count={_flow.Children.Count}");
        }

        private void BuildAddButtonRow()
        {
            Debug.WriteLine($"[ReorderableList] BuildAddButtonRow START: this.Width={this.Width}, this.Height={this.Height}");
            _addButtonRow = new Panel
            {
                Parent = this,
                Height = 40,
                Width = this.Width,
                Location = new Point(0, this.Height - 40)
            };

            if (_options.AddControlFactory != null)
            {
                // Pluggable control mode (e.g. Dropdown)
                _addControl = _options.AddControlFactory();
                _addControl.Parent = _addButtonRow;
                _addControl.Location = new Point(4, 8);
                _addControl.Width = this.Width - 120;
                _addControl.Height = 24;
            }
            else
            {
                // TextBox mode (backward compatible)
                _addTextBox = new TextBox
                {
                    Parent = _addButtonRow,
                    Text = _options.AddPlaceholderText,
                    Location = new Point(4, 8),
                    Width = this.Width - 120,
                    Height = 24
                };
            }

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
                if (_options.OnAdd != null)
                {
                    _options.OnAdd();
                    Refresh();
                }
                else if (_createItemFromText != null && _addTextBox != null &&
                         !string.IsNullOrWhiteSpace(_addTextBox.Text) &&
                         _addTextBox.Text != _options.AddPlaceholderText)
                {
                    var newItem = _createItemFromText(_addTextBox.Text);
                    _items.Add(newItem);
                    ItemAdded?.Invoke(newItem);
                    Refresh();
                    _addTextBox.Text = string.Empty;
                }
            };
            Debug.WriteLine($"[ReorderableList] BuildAddButtonRow END: _addButtonRow.Location={_addButtonRow.Location}, Width={_addButtonRow.Width}");
        }

        private void UpdateLayout()
        {
            var flowHeight = Math.Max(0, this.Height - (_options.ShowAddButton ? 40 : 0));
            _flow.Size = new Point(this.Width, flowHeight);
            Debug.WriteLine($"[ReorderableList] UpdateLayout: this.W={this.Width}, this.H={this.Height}, _flow.W={_flow.Width}, _flow.H={_flow.Height}, rowItems={_rowItems.Count}");
            // Don't force row width to full width - rows are sized to content + delete button in BuildRows
            if (_addButtonRow != null)
            {
                _addButtonRow.Width = this.Width;
                _addButtonRow.Location = new Point(0, this.Height - 40);
                if (_addTextBox != null)
                    _addTextBox.Width = Math.Max(100, this.Width - 120);
                if (_addControl != null)
                    _addControl.Width = Math.Max(100, this.Width - 120);
                _addButton.Location = new Point(this.Width - 110, 8);
            }
        }

        public void Refresh()
        {
            if (_isRefreshing)
                return;

            _isRefreshing = true;
            try
            {
                Debug.WriteLine($"[ReorderableList] Refresh called: _flow.W={_flow.Width}, _flow.H={_flow.Height}, _items.Count={_items.Count}");
                BuildRows();
                UpdateLayout();
                _flow.RecalculateLayout();
                for (int ri = 0; ri < _rowItems.Count; ri++)
                {
                    Debug.WriteLine($"[ReorderableList] Row position: Top={_rowItems[ri].Top}, Left={_rowItems[ri].Left}, Width={_rowItems[ri].Width}, Height={_rowItems[ri].Height}");
                    var rowChildren = _rowItems[ri].Children.OfType<Control>().ToList();
                    Debug.WriteLine($"[ReorderableList] Row {ri}: Visible={_rowItems[ri].Visible}, AbsBounds={_rowItems[ri].AbsoluteBounds}, Children={rowChildren.Count}");
                    foreach (var rc in rowChildren)
                    {
                        Debug.WriteLine($"[ReorderableList]   Child: {rc.GetType().Name}, Visible={rc.Visible}, AbsBounds={rc.AbsoluteBounds}, BgColor={rc.BackgroundColor}");
                    }
                }
                Debug.WriteLine($"[ReorderableList] FlowPanel ContentBounds={_flow.ContentBounds}, ContentRegion={_flow.ContentRegion}, VerticalScrollOffset={_flow.VerticalScrollOffset}");

                // Reapply selection highlight after rows are rebuilt
                ApplySelectionHighlight();
            }
            finally
            {
                _isRefreshing = false;
            }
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

        /// <summary>
        /// Adds an item to the list and refreshes the UI.
        /// </summary>
        public void AddItem(T item)
        {
            _items.Add(item);
            ItemAdded?.Invoke(item);
            Refresh();
        }

        /// <summary>
        /// Selects the item at the given index and highlights its row.
        /// </summary>
        public void SelectItem(int index)
        {
            if (index < 0 || index >= _items.Count)
            {
                ClearSelection();
                return;
            }

            _selectedIndex = index;
            _selectedItem = _items[index];

            ApplySelectionHighlight();

            SelectionChanged?.Invoke(_selectedItem);
        }

        /// <summary>
        /// Selects the given item and highlights its row.
        /// Returns true if the item was found and selected; false otherwise.
        /// </summary>
        public bool SelectItem(T item)
        {
            var index = _items.IndexOf(item);
            if (index < 0)
            {
                ClearSelection();
                return false;
            }

            SelectItem(index);
            return true;
        }

        /// <summary>
        /// Clears the current selection.
        /// </summary>
        public void ClearSelection()
        {
            _selectedItem = default;
            _selectedIndex = null;
            ApplySelectionHighlight();
            SelectionChanged?.Invoke(default!);
        }

        private void ApplySelectionHighlight()
        {
            // Find the current index of the selected item by reference (robust against reordering/refresh)
            var selectedIdx = _selectedItem != null ? _items.IndexOf(_selectedItem) : -1;

            for (int i = 0; i < _rowItems.Count; i++)
            {
                _rowItems[i].BackgroundColor = (selectedIdx >= 0 && i == selectedIdx)
                    ? Color.DodgerBlue * 0.3f
                    : Color.Transparent;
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

            if (_isRefreshing)
                return;

            // Phase 1: detect drag start on all items when nothing is being dragged
            if (_activeDrag == null)
            {
                foreach (var item in _rowItems)
                {
                    item.UpdateDragLogic();
                }
                return;
            }

            // Phase 2: handle active drag positioning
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
    }
}
