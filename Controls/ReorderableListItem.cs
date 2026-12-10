using Blish_HUD;
using Blish_HUD.Controls;
using Blish_HUD.Input;
using Microsoft.Xna.Framework;
using System;

using System.Diagnostics;
namespace Mounts.Controls
{
    public class ReorderableListItem : Panel
    {
        private bool _mouseDown;
        private Point _mouseDownPos;
        private int _dragStartTop;
        private const int DragThreshold = 3;

        public bool IsDragging { get; private set; }
        public int DragY { get; private set; }

        public event Action<ReorderableListItem> DragStarted;
        public event Action<ReorderableListItem> DragEnded;

        public ReorderableListItem(IReorderableListItemContent content)
        {
            this.Height = 40;

            // Host content directly
            var ctrl = content.CreateContent();
            ctrl.Parent = this;
            ctrl.Location = new Point(4, 4);
            // Width/Height set by parent list after construction

            this.LeftMouseButtonPressed += (_, _) =>
            {
                _mouseDown = true;
                _mouseDownPos = Input.Mouse.Position;
                _dragStartTop = this.Top;
            };

            this.LeftMouseButtonReleased += (_, _) =>
            {
                _mouseDown = false;
                if (IsDragging)
                {
                    StopDragging();
                    DragEnded?.Invoke(this);
                }
            };
        }
        /// <summary>
        /// Creates a row that hosts an existing <see cref="Control"/> directly.
        /// Use this for simple rows (e.g. a Panel with a Label and a delete button)
        /// that do not need their own <see cref="IReorderableListItemContent"/> implementation.
        /// </summary>
        /// <param name="content">The control to display inside this row.</param>
        public ReorderableListItem(Control content) : this(content, 40) { }

        /// <summary>
        /// Creates a row that hosts an existing <see cref="Control"/> directly with a specific row height.
        /// </summary>
        /// <param name="content">The control to display inside this row.</param>
        /// <param name="rowHeight">The height of the row.</param>
        public ReorderableListItem(Control content, int rowHeight)
        {
            this.Height = rowHeight;
            Debug.WriteLine($"[ReorderableListItem] Ctor: rowHeight={rowHeight}, this.Width={this.Width}, this.Height={this.Height}, content={content.GetType().Name}");

            content.Parent = this;
            content.Location = new Point(4, 4);
            // Width/Height set by parent list after construction

            this.LeftMouseButtonPressed += (_, _) =>
            {
                _mouseDown = true;
                _mouseDownPos = Input.Mouse.Position;
                _dragStartTop = this.Top;
            };

            this.LeftMouseButtonReleased += (_, _) =>
            {
                _mouseDown = false;
                if (IsDragging)
                {
                    StopDragging();
                    DragEnded?.Invoke(this);
                }
            };
        }

        private sealed class DelegateContent : IReorderableListItemContent
        {
            private readonly Control _content;
            public DelegateContent(Control content) => _content = content;
            public Control CreateContent() => _content;
        }

        protected override CaptureType CapturesInput() => CaptureType.Mouse;

        public void StopDragging()
        {
            IsDragging = false;
            ZIndex = 0;
        }

        public void UpdateDragLogic()
        {
            if (_mouseDown && !IsDragging)
            {
                var delta = Input.Mouse.Position - _mouseDownPos;
                if (Math.Abs(delta.Y) >= DragThreshold)
                {
                    IsDragging = true;
                    ZIndex = 10000;
                    DragStarted?.Invoke(this);
                }
            }

            if (IsDragging)
            {
                DragY = _dragStartTop + (Input.Mouse.Position.Y - _mouseDownPos.Y);
                Top = DragY;
            }
        }
    }
}
