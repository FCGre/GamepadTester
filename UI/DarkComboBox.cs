using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Pure custom-drawn dark/light dropdown control built directly on Control (no Win32 COMBOBOX HWND),
    /// eliminating OS white 1px non-client borders across Windows 7, 8, 10, and 11.
    /// </summary>
    public sealed class DarkComboBox : Control
    {
        public static bool IsAnyPopupOpen { get; private set; }

        public sealed class ObjectCollection : IEnumerable
        {
            private readonly DarkComboBox _owner;
            private readonly List<object> _list = new List<object>();

            internal ObjectCollection(DarkComboBox owner)
            {
                _owner = owner;
            }

            public int Count { get { return _list.Count; } }

            public object this[int index]
            {
                get { return _list[index]; }
                set { _list[index] = value; _owner.Invalidate(); }
            }

            public void Clear()
            {
                _list.Clear();
                _owner.OnItemsCleared();
            }

            public int Add(object item)
            {
                _list.Add(item);
                _owner.Invalidate();
                return _list.Count - 1;
            }

            public void AddRange(object[] items)
            {
                if (items == null || items.Length == 0) return;
                _list.AddRange(items);
                _owner.Invalidate();
            }

            public IEnumerator GetEnumerator()
            {
                return _list.GetEnumerator();
            }
        }

        private readonly ObjectCollection _items;
        private int _selectedIndex = -1;
        private bool _hovered;
        private bool _popupOpen;
        private int _lastClosedTick;
        private int _itemHeight = 25;
        private int _maxDropDownItems = 8;
        private DarkPopupDropDown _dropDown;
        private PopupListBox _listBox;

        public event EventHandler SelectedIndexChanged;

        public ObjectCollection Items { get { return _items; } }
        public ComboBoxStyle DropDownStyle { get; set; }
        public int DropDownWidth { get; set; }

        public int ItemHeight
        {
            get { return _itemHeight; }
            set { _itemHeight = Math.Max(18, value); }
        }

        public int MaxDropDownItems
        {
            get { return _maxDropDownItems; }
            set { _maxDropDownItems = Math.Max(1, value); }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int next = value;
                if (next < -1) next = -1;
                if (next >= _items.Count) next = _items.Count - 1;
                if (next != _selectedIndex)
                {
                    _selectedIndex = next;
                    Invalidate();
                    OnSelectedIndexChanged(EventArgs.Empty);
                }
            }
        }

        public object SelectedItem
        {
            get { return (_selectedIndex >= 0 && _selectedIndex < _items.Count) ? _items[_selectedIndex] : null; }
        }

        public bool IsPopupOpen { get { return _popupOpen; } }

        public bool DroppedDown
        {
            get { return _popupOpen; }
            set
            {
                if (value) OpenCustomPopup();
                else CloseCustomPopup();
            }
        }

        public DarkComboBox()
        {
            _items = new ObjectCollection(this);
            DropDownStyle = ComboBoxStyle.DropDownList;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint
                   | ControlStyles.UserPaint
                   | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw
                   | ControlStyles.SupportsTransparentBackColor
                   | ControlStyles.Selectable, true);
            BackColor = Theme.BgControl;
            ForeColor = Theme.TextPrimary;
            Cursor = Cursors.Hand;
            Size = new Size(160, 26);
        }

        private void OnItemsCleared()
        {
            _selectedIndex = -1;
            CloseCustomPopup();
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CloseCustomPopup();
                if (_dropDown != null)
                {
                    _dropDown.Dispose();
                    _dropDown = null;
                }
                if (_listBox != null)
                {
                    _listBox.Dispose();
                    _listBox = null;
                }
            }
            base.Dispose(disposing);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hovered = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hovered = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            Invalidate();
        }

        private void OnSelectedIndexChanged(EventArgs e)
        {
            if (SelectedIndexChanged != null)
                SelectedIndexChanged(this, e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                Focus();
                ToggleCustomPopup();
            }
            base.OnMouseDown(e);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Up || keyData == Keys.Down || keyData == Keys.Home || keyData == Keys.End)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (Enabled && (e.KeyCode == Keys.F4 || (e.Alt && (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)) || e.KeyCode == Keys.Enter))
            {
                e.Handled = true;
                ToggleCustomPopup();
                return;
            }
            if (Enabled && _items.Count > 0)
            {
                if (e.KeyCode == Keys.Down)
                {
                    e.Handled = true;
                    SelectedIndex = Math.Min(_items.Count - 1, _selectedIndex + 1);
                    return;
                }
                if (e.KeyCode == Keys.Up)
                {
                    e.Handled = true;
                    SelectedIndex = Math.Max(0, _selectedIndex - 1);
                    return;
                }
            }
            base.OnKeyDown(e);
        }

        private static bool IsControllerLabel(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return text.IndexOf("[Controller]", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("DualShock", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void ToggleCustomPopup()
        {
            if (_popupOpen)
            {
                CloseCustomPopup();
                return;
            }
            if (Environment.TickCount - _lastClosedTick < 180)
                return;
            OpenCustomPopup();
        }

        private void EnsurePopupCreated()
        {
            if (_dropDown != null) return;

            _listBox = new PopupListBox(this);
            _listBox.CommitIndex += delegate(int idx)
            {
                if (idx >= 0 && idx < _items.Count && SelectedIndex != idx)
                    SelectedIndex = idx;
                CloseCustomPopup();
            };
            _listBox.CancelRequested += delegate { CloseCustomPopup(); };

            var host = new ToolStripControlHost(_listBox)
            {
                AutoSize = false,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BackColor = Theme.BgCardAlt
            };

            _dropDown = new DarkPopupDropDown
            {
                AutoSize = false,
                Margin = Padding.Empty,
                Padding = new Padding(2),
                DropShadowEnabled = true,
                BackColor = Theme.BgCardAlt
            };
            _dropDown.Items.Add(host);
            _dropDown.Closed += delegate
            {
                _popupOpen = false;
                IsAnyPopupOpen = false;
                _lastClosedTick = Environment.TickCount;
                Invalidate();
            };
        }

        public void OpenCustomPopup()
        {
            if (!Enabled || _items.Count == 0 || !IsHandleCreated) return;
            EnsurePopupCreated();

            int rowH = 28;
            int visRows = Math.Min(_items.Count, Math.Max(1, _maxDropDownItems));
            int widestItem = Width;
            for (int i = 0; i < _items.Count; i++)
            {
                string txt = _items[i] != null ? _items[i].ToString() : string.Empty;
                int tw = TextRenderer.MeasureText(txt, Font, new Size(600, rowH), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Width;
                int padW = tw + 34 + (_items.Count > visRows ? 18 : 0);
                if (padW > widestItem) widestItem = padW;
            }
            int listW = Math.Min(440, Math.Max(Math.Max(Width, DropDownWidth), widestItem)) - 4;
            int listH = visRows * rowH;

            _listBox.RightToLeft = RightToLeft;
            _listBox.Font = Font;
            _listBox.ItemHeight = rowH;
            _listBox.BackColor = Theme.BgCardAlt;
            _listBox.ForeColor = Theme.TextPrimary;
            _listBox.BeginUpdate();
            _listBox.Items.Clear();
            for (int i = 0; i < _items.Count; i++)
                _listBox.Items.Add(_items[i]);
            _listBox.SelectedIndex = _selectedIndex;
            _listBox.SetInitialHover(_selectedIndex);
            _listBox.EndUpdate();

            _listBox.Size = new Size(listW, listH);
            if (_dropDown.Items.Count > 0 && _dropDown.Items[0] is ToolStripControlHost)
            {
                var h = (ToolStripControlHost)_dropDown.Items[0];
                h.Size = _listBox.Size;
                h.BackColor = Theme.BgCardAlt;
            }

            _dropDown.BackColor = Theme.BgCardAlt;
            int popW = listW + 4;
            int popH = listH + 4;
            _dropDown.Size = new Size(popW, popH);

            bool rtl = (RightToLeft == RightToLeft.Yes);
            int xOff = rtl ? (Width - popW) : 0;
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            Point screenCheck = PointToScreen(new Point(xOff, Height + 2));
            if (screenCheck.X + popW > wa.Right) xOff -= (screenCheck.X + popW - wa.Right);
            if (screenCheck.X < wa.Left) xOff += (wa.Left - screenCheck.X);
            Point screenBelow = PointToScreen(new Point(xOff, Height + 2));
            int yOff = (screenBelow.Y + popH > wa.Bottom) ? (-popH - 2) : (Height + 2);

            _popupOpen = true;
            IsAnyPopupOpen = true;
            Invalidate();
            _dropDown.Show(this, new Point(xOff, yOff));
            _listBox.Focus();
        }

        public void CloseCustomPopup()
        {
            if (_dropDown != null && _dropDown.Visible)
                _dropDown.Close(ToolStripDropDownCloseReason.CloseCalled);
            _popupOpen = false;
            IsAnyPopupOpen = false;
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
            // All pixels painted seamlessly in OnPaint
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width <= 4 || Height <= 4) return;
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Theme.PaintChildBackdrop(this, g);

            bool isOpen = _popupOpen;
            bool light = Theme.IsLightTheme;
            Color topCol = !Enabled ? (light ? Color.FromArgb(228, 234, 242) : Color.FromArgb(20, 24, 34))
                : (_hovered || isOpen) ? (light ? Color.FromArgb(255, 255, 255) : ControlPaint.Light(Theme.BgControl, 0.16f))
                : (light ? Color.FromArgb(245, 248, 253) : ControlPaint.Light(Theme.BgControl, 0.06f));
            Color botCol = !Enabled ? (light ? Color.FromArgb(216, 224, 234) : Color.FromArgb(15, 19, 27))
                : (light ? Color.FromArgb(222, 230, 242) : ControlPaint.Dark(Theme.BgControl, 0.08f));
            Color borderCol = !Enabled ? Theme.Border
                : isOpen ? Theme.AccentBlue
                : (Focused || _hovered) ? ControlPaint.Light(Theme.AccentBlue, 0.12f)
                : (light ? Theme.Border : Color.FromArgb(62, 76, 106));

            RectangleF rect = new RectangleF(0.5f, 0.5f, Math.Max(4f, Width - 2f), Math.Max(4f, Height - 2f));
            using (var path = Theme.CreateRoundedRectF(rect, 5.5f))
            {
                using (var fill = new LinearGradientBrush(ClientRectangle, topCol, botCol, LinearGradientMode.Vertical))
                {
                    fill.WrapMode = WrapMode.TileFlipXY;
                    g.FillPath(fill, path);
                }

                if (Enabled && Width > 14)
                {
                    GraphicsState st = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    g.DrawLine(Theme.CachedPen(Color.FromArgb(light ? 140 : 26, 255, 255, 255), 1f), 2f, 1.5f, Width - 3f, 1.5f);
                    g.Restore(st);
                }

                g.DrawPath(Theme.CachedPen(borderCol, (Focused || _hovered || isOpen) && Enabled ? 1.35f : 1f), path);
            }

            // Chevron area
            int arrowW = 22;
            bool rtl = (RightToLeft == RightToLeft.Yes);
            int arrowX = rtl ? 2 : (Width - arrowW - 2);
            int cx = arrowX + arrowW / 2;
            int cy = Height / 2;
            int sx = rtl ? (arrowX + arrowW) : arrowX;
            g.DrawLine(Theme.CachedPen(Color.FromArgb(light ? 65 : 40, light ? Theme.Border : Color.White), 1f), sx, 5, sx, Height - 6);
            Pen chev = Theme.CachedPen(Enabled ? Theme.AccentBlue : Theme.TextMuted, 1.7f);
            if (isOpen)
            {
                g.DrawLine(chev, cx - 4f, cy + 2f, cx, cy - 2.5f);
                g.DrawLine(chev, cx, cy - 2.5f, cx + 4f, cy + 2f);
            }
            else
            {
                g.DrawLine(chev, cx - 4f, cy - 2f, cx, cy + 2.5f);
                g.DrawLine(chev, cx, cy + 2.5f, cx + 4f, cy - 2f);
            }

            string text = SelectedItem != null ? SelectedItem.ToString() : Text;
            if (!string.IsNullOrEmpty(text))
            {
                bool isCtrl = IsControllerLabel(text);
                int dotPad = isCtrl ? 27 : 8;
                if (isCtrl)
                {
                    int iconX = rtl ? (Width - 23) : 6;
                    int iconY = (Height - 12) / 2;
                    var kind = GamepadIconRenderer.InferKind(SelectedItem ?? (object)text);
                    GamepadIconRenderer.DrawMiniGamepad(g, new RectangleF(iconX, iconY, 17f, 11.5f), kind, Theme.Green, !light);
                }

                Rectangle textRect = rtl
                    ? new Rectangle(arrowX + arrowW + 4, 1, Math.Max(10, Width - arrowW - dotPad - 8), Height - 2)
                    : new Rectangle(dotPad, 1, Math.Max(10, Width - arrowW - dotPad - 6), Height - 2);

                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                if (rtl) flags |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
                else flags |= TextFormatFlags.Left;

                TextRenderer.DrawText(g, text, Font, textRect, Enabled ? Theme.TextPrimary : Theme.TextMuted, flags);
            }
        }

        private sealed class DarkPopupRenderer : ToolStripRenderer
        {
            protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
            {
                e.Graphics.FillRectangle(Theme.CachedBrush(Theme.BgCardAlt), e.AffectedBounds);
            }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
            {
                Rectangle r = new Rectangle(0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
                e.Graphics.DrawRectangle(Theme.CachedPen(Theme.AccentBlue, 1f), r);
            }
        }

        private sealed class DarkPopupDropDown : ToolStripDropDown
        {
            public DarkPopupDropDown()
            {
                Renderer = new DarkPopupRenderer();
            }
        }

        private sealed class PopupListBox : ListBox
        {
            private readonly DarkComboBox _owner;
            private int _hoverIdx = -1;

            public event Action<int> CommitIndex;
            public event Action CancelRequested;

            public PopupListBox(DarkComboBox owner)
            {
                _owner = owner;
                DrawMode = DrawMode.OwnerDrawFixed;
                BorderStyle = BorderStyle.None;
                IntegralHeight = false;
                BackColor = Theme.BgCardAlt;
                ForeColor = Theme.TextPrimary;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            }

            public void SetInitialHover(int idx)
            {
                _hoverIdx = idx;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                int idx = IndexFromPoint(e.Location);
                if (idx != _hoverIdx)
                {
                    _hoverIdx = idx;
                    Invalidate();
                }
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                if (_hoverIdx != -1)
                {
                    _hoverIdx = -1;
                    Invalidate();
                }
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                base.OnMouseUp(e);
                if (e.Button != MouseButtons.Left) return;
                int idx = IndexFromPoint(e.Location);
                if (idx >= 0 && idx < Items.Count && CommitIndex != null)
                    CommitIndex(idx);
            }

            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                if (keyData == Keys.Escape)
                {
                    if (CancelRequested != null) CancelRequested();
                    return true;
                }
                if (keyData == Keys.Enter || keyData == Keys.Space)
                {
                    int idx = SelectedIndex >= 0 ? SelectedIndex : _hoverIdx;
                    if (idx >= 0 && idx < Items.Count && CommitIndex != null)
                        CommitIndex(idx);
                    else if (CancelRequested != null)
                        CancelRequested();
                    return true;
                }
                return base.ProcessCmdKey(ref msg, keyData);
            }

            protected override void OnDrawItem(DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= Items.Count)
                {
                    e.Graphics.FillRectangle(Theme.CachedBrush(Theme.BgCardAlt), e.Bounds);
                    return;
                }

                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                bool isSelected = (e.Index == _owner.SelectedIndex) || ((e.State & DrawItemState.Selected) == DrawItemState.Selected);
                bool isHovered = (e.Index == _hoverIdx);

                g.FillRectangle(Theme.CachedBrush(Theme.BgCardAlt), e.Bounds);

                Color rowFill = Theme.IsLightTheme
                    ? (isHovered ? Color.FromArgb(206, 225, 248) : isSelected ? Color.FromArgb(222, 235, 250) : Theme.BgCardAlt)
                    : (isHovered ? Color.FromArgb(38, 70, 122) : isSelected ? Color.FromArgb(26, 48, 84) : Theme.BgCardAlt);

                if (isHovered || isSelected)
                {
                    Rectangle hi = new Rectangle(e.Bounds.X + 2, e.Bounds.Y + 1, Math.Max(4, e.Bounds.Width - 4), Math.Max(4, e.Bounds.Height - 2));
                    using (var path = Theme.CreateRoundedRect(hi, 4))
                    {
                        g.FillPath(Theme.CachedBrush(rowFill), path);
                        if (isSelected)
                            g.DrawPath(Theme.CachedPen(Color.FromArgb(90, Theme.AccentBlue), 1f), path);
                    }
                }

                if (e.Index < Items.Count - 1)
                    g.DrawLine(Theme.CachedPen(Theme.Border, 1f), e.Bounds.Left + 6, e.Bounds.Bottom - 1, e.Bounds.Right - 6, e.Bounds.Bottom - 1);

                string text = Items[e.Index] != null ? Items[e.Index].ToString() : "";
                bool isCtrl = IsControllerLabel(text);
                bool rtl = (RightToLeft == RightToLeft.Yes);

                int leftPad = isCtrl ? 29 : 10;
                if (isCtrl)
                {
                    int iconX = rtl ? (e.Bounds.Right - 24) : (e.Bounds.X + 7);
                    int iconY = e.Bounds.Y + (e.Bounds.Height - 12) / 2;
                    var kind = GamepadIconRenderer.InferKind(Items[e.Index]);
                    GamepadIconRenderer.DrawMiniGamepad(g, new RectangleF(iconX, iconY, 17f, 11.5f), kind, Theme.Green, !Theme.IsLightTheme);
                }

                Rectangle textRect = rtl
                    ? new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(10, e.Bounds.Width - leftPad - 10), e.Bounds.Height)
                    : new Rectangle(e.Bounds.X + leftPad, e.Bounds.Y, Math.Max(10, e.Bounds.Width - leftPad - 8), e.Bounds.Height);

                TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
                if (rtl) flags |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
                else flags |= TextFormatFlags.Left;

                Color fg = (!Theme.IsLightTheme && (isHovered || isSelected)) ? Color.White : Theme.TextPrimary;
                TextRenderer.DrawText(g, text, Font, textRect, fg, rowFill, flags);
            }
        }
    }
}
