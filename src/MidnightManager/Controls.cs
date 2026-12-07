using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    abstract class SkinnedControl : Control
    {
        protected bool Hot, Down;
        protected Point Pointer;

        protected SkinnedControl()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected Graphics Begin(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Theme.Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            return g;
        }

        protected static void Write(Graphics g, string text, Font font, Rectangle bounds, Color color, TextFormatFlags flags)
        {
            TextRenderer.DrawText(g, text, font, bounds, color, flags | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }

        protected override void OnMouseEnter(EventArgs e) { Hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { Hot = Down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseMove(MouseEventArgs e) { Pointer = e.Location; base.OnMouseMove(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            // Taking focus on click makes an open text box elsewhere (a stepper being typed into) lose focus and save.
            if (CanFocus) Focus();
            if (e.Button == MouseButtons.Left) { Down = true; Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e) { Down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    }

    /// <summary>A square frame with its caption (the Text) in the top edge, like a group box.</summary>
    sealed class Card : Panel
    {
        readonly Font caption = Theme.Bold(9f);

        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
            var size = TextRenderer.MeasureText(g, Text, caption, Size.Empty, flags);
            int top = size.Height / 2, x = (int)(10 * Theme.Scale), pad = (int)(5 * Theme.Scale);
            Theme.Box(g, new Rectangle(0, top, Width, Height - top), BackColor, Theme.Line);
            using (var gap = new SolidBrush(BackColor))
                g.FillRectangle(gap, x, 0, size.Width + 2 * pad, size.Height);
            TextRenderer.DrawText(g, Text, caption, new Rectangle(x + pad, 0, size.Width + 2, size.Height), Theme.Muted, flags);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) caption.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// A button drawn from a Lucide icon (see third_party_notices.txt). Lucide draws on a 24-unit grid with
    /// 2-unit round strokes; subclasses add their shapes in those units.
    /// </summary>
    abstract class LucideButton : SkinnedControl
    {
        protected LucideButton() { Cursor = Cursors.Hand; }

        protected Color Ink => !Enabled ? Theme.Dim : Hot ? Color.White : Theme.Accent;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            float size = Math.Min(Width, Height);
            g.TranslateTransform((Width - size) / 2, (Height - size) / 2);
            g.ScaleTransform(size / 24f, size / 24f);
            using (var path = new GraphicsPath())
            using (var pen = new Pen(Ink, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                AddStrokes(path);
                g.DrawPath(pen, path);
            }
            PaintFills(g);
        }

        protected abstract void AddStrokes(GraphicsPath path);

        protected virtual void PaintFills(Graphics g) { }
    }

    sealed class PaletteButton : LucideButton
    {
        // Lucide "palette". Its SVG arcs are all axis-aligned, so each is stored as a GDI+ arc: bounding box, start angle, sweep.
        static readonly float[][] Outline =
        {
            new[] { 2f, 2f, 20f, 20f, 90f, 180f },
            new[] { 2f, 2f, 20f, 18f, -90f, 90f },
            new[] { 12f, 6f, 10f, 10f, 0f, 90f },
            new[] { 13f, 16f, 3.5f, 3.5f, -90f, -126.87f },
            new[] { 10.5f, 18.5f, 3.5f, 3.5f, -36.87f, 126.87f },
        };
        static readonly PointF[] Dots = { new PointF(13.5f, 6.5f), new PointF(17.5f, 10.5f), new PointF(6.5f, 12.5f), new PointF(8.5f, 7.5f) };
        Color color;

        public Color Color
        {
            get => color;
            set { color = value; Invalidate(); }
        }

        protected override void AddStrokes(GraphicsPath path)
        {
            foreach (var arc in Outline) path.AddArc(arc[0], arc[1], arc[2], arc[3], arc[4], arc[5]);
            path.CloseFigure();
        }

        protected override void PaintFills(Graphics g)
        {
            using (var paint = new SolidBrush(Enabled ? color : Theme.Dim))
                foreach (var dot in Dots)
                    g.FillEllipse(paint, dot.X - 1.5f, dot.Y - 1.5f, 3f, 3f);
        }
    }

    sealed class TextButton : LucideButton
    {
        // Lucide "type".
        protected override void AddStrokes(GraphicsPath path)
        {
            path.AddLine(12, 4, 12, 20);
            path.StartFigure();
            path.AddLine(4, 7, 4, 5);
            path.AddArc(4, 4, 2, 2, 180, 90);
            path.AddLine(5, 4, 19, 4);
            path.AddArc(18, 4, 2, 2, 270, 90);
            path.AddLine(20, 5, 20, 7);
            path.StartFigure();
            path.AddLine(9, 20, 15, 20);
        }
    }

    sealed class StatusText : SkinnedControl
    {
        Color tint = Theme.Muted;

        public Color Tint
        {
            get => tint;
            set { tint = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            int size = (int)(10 * Theme.Scale), x = size + (int)(8 * Theme.Scale);
            using (var brush = new SolidBrush(tint))
                g.FillRectangle(brush, 0, (Height - size) / 2, size, size);
            Write(g, Text, Font, new Rectangle(x, 0, Width - x, Height), Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    sealed class Toggle : SkinnedControl
    {
        bool on;

        public event EventHandler Changed;

        public Toggle() { Cursor = Cursors.Hand; }

        public bool Checked
        {
            get => on;
            set
            {
                if (on == value) return;
                on = value;
                Invalidate();
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            int size = (int)(16 * Theme.Scale), x = size + (int)(8 * Theme.Scale);
            Theme.CheckBox(g, new Rectangle(0, (Height - size) / 2, size, size), on, Enabled, Hot);
            Write(g, Text, Font, new Rectangle(x, 0, Width - x, Height), Enabled ? Theme.Text : Theme.Dim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        }
    }

    sealed class Slider : SkinnedControl
    {
        int current;
        bool dragging;

        public int Minimum = 0, Maximum = 100;
        public event EventHandler Changed;
        public event EventHandler Released;

        public Slider() { Cursor = Cursors.Hand; }

        public int Value
        {
            get => current;
            set
            {
                int clamped = Math.Max(Minimum, Math.Min(Maximum, value));
                if (clamped == current) return;
                current = clamped;
                Invalidate();
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        int Thumb => (int)(10 * Theme.Scale);

        /// <summary>Inset by half the thumb, so the thumb stays inside the control at both ends.</summary>
        Rectangle Track
        {
            get
            {
                int thickness = Math.Max(4, (int)(4 * Theme.Scale));
                return new Rectangle(Thumb / 2, (Height - thickness) / 2, Width - Thumb, thickness);
            }
        }

        void Seek(int x)
        {
            var track = Track;
            float fraction = Math.Max(0, Math.Min(1, (x - track.X) / (float)track.Width));
            Value = Minimum + (int)Math.Round(fraction * (Maximum - Minimum));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            dragging = true;
            Seek(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) Seek(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging) return;
            dragging = false;
            Released?.Invoke(this, EventArgs.Empty);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Enabled) Value += Math.Sign(e.Delta);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            var track = Track;
            int cx = track.X + track.Width * (current - Minimum) / Math.Max(1, Maximum - Minimum);
            Theme.Box(g, track, Theme.Field, Theme.Line);
            using (var fill = new SolidBrush(Enabled ? Theme.Accent : Theme.Dim))
                g.FillRectangle(fill, track.X, track.Y, cx - track.X, track.Height);

            int height = (int)(Height * 0.7f);
            Color thumb = !Enabled ? Theme.Muted : Hot || dragging ? Color.White : Theme.Text;
            Theme.Box(g, new Rectangle(cx - Thumb / 2, (Height - height) / 2, Thumb, height), thumb, Theme.Background);
        }
    }

    sealed class Stepper : SkinnedControl
    {
        readonly Timer repeat = new Timer();
        int current, direction;

        public int Minimum = 0, Maximum = 100, Step = 1;
        /// <summary>When set, the range is [Minimum, Maximum) and stepping past either end comes round, as on a clock.</summary>
        public bool Wraps;
        public Func<int, string> Format = v => v.ToString();
        /// <summary>When set, double-clicking the value opens a text box for typing it.</summary>
        public Func<string, int?> Parse;
        /// <summary>When set, − and + move between these ascending values instead of snapping to multiples of Step.</summary>
        public int[] Stops;
        public event EventHandler Changed;
        TextBox editor;

        public Stepper()
        {
            Cursor = Cursors.Hand;
            repeat.Tick += (s, e) =>
            {
                repeat.Interval = 80;
                Value = Next(direction);
            };
        }

        public int Value
        {
            get => current;
            set
            {
                int span = Maximum - Minimum;
                int next = Wraps ? ((value - Minimum) % span + span) % span + Minimum : Math.Max(Minimum, Math.Min(Maximum, value));
                if (next == current) return;
                current = next;
                Invalidate();
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        RectangleF Minus => new RectangleF(0, 0, Height, Height);
        RectangleF Plus => new RectangleF(Width - Height, 0, Height, Height);

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || !Enabled) return;
            direction = Minus.Contains(e.Location) ? -1 : Plus.Contains(e.Location) ? 1 : 0;
            if (direction == 0) return;
            Value = Next(direction);
            repeat.Interval = 400;
            repeat.Start();
        }

        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); repeat.Stop(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); repeat.Stop(); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Invalidate(); }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Enabled && e.Delta != 0) Value = Next(Math.Sign(e.Delta));
        }

        int Next(int direction) => Stops != null ? Stepping.ToStop(current, Stops, direction) : Stepping.Snap(current, Step, direction);

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (Parse == null || !Enabled || Minus.Contains(e.Location) || Plus.Contains(e.Location)) return;
            if (editor == null)
            {
                editor = new TextBox
                {
                    Visible = false, BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Center,
                    BackColor = Theme.FieldHover, ForeColor = Theme.Text, Font = Font,
                };
                editor.KeyDown += (s, a) =>
                {
                    if (a.KeyCode != Keys.Enter && a.KeyCode != Keys.Escape) return;
                    a.SuppressKeyPress = true;
                    CloseEditor(a.KeyCode == Keys.Enter);
                };
                editor.LostFocus += (s, a) => CloseEditor(true);
                Controls.Add(editor);
            }
            editor.SetBounds(Height, (Height - editor.Height) / 2, Width - 2 * Height, editor.Height);
            editor.Text = Format(current);
            editor.Visible = true;
            editor.Focus();
            editor.SelectAll();
        }

        void CloseEditor(bool save)
        {
            if (editor == null || !editor.Visible) return;
            int? typed = save ? Parse(editor.Text) : null;
            editor.Visible = false;
            if (typed != null) Value = typed.Value;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            Theme.Box(g, ClientRectangle, Theme.Field, Theme.Line);
            DrawButton(g, Minus, false);
            DrawButton(g, Plus, true);
            Write(g, Format(current), Font, new Rectangle(Height, 0, Width - 2 * Height, Height), Enabled ? Theme.Text : Theme.Dim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        void DrawButton(Graphics g, RectangleF area, bool plus)
        {
            bool hot = Enabled && Hot && area.Contains(Pointer);
            var cell = Rectangle.Round(area);
            using (var edge = new SolidBrush(Theme.Line))
                g.FillRectangle(edge, plus ? cell.X : cell.Right - 1, 0, 1, Height);
            if (hot)
                using (var fill = new SolidBrush(Down ? Theme.Line : Theme.FieldHover))
                    g.FillRectangle(fill, cell.X + 1, 1, cell.Width - 2, Height - 2);

            int arm = (int)(area.Height * 0.15f), thickness = Math.Max(2, (int)(2 * Theme.Scale));
            int cx = cell.X + cell.Width / 2, cy = Height / 2;
            using (var ink = new SolidBrush(!Enabled ? Theme.Dim : hot ? Theme.Text : Theme.Muted))
            {
                g.FillRectangle(ink, cx - arm, cy - thickness / 2, 2 * arm, thickness);
                if (plus) g.FillRectangle(ink, cx - thickness / 2, cy - arm, thickness, 2 * arm);
            }
        }
    }

    sealed class FlatButton : SkinnedControl
    {
        public bool Primary;
        public bool PlayGlyph;

        public FlatButton() { Cursor = Cursors.Hand; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            if (Primary && Enabled)
            {
                Color fill = !Hot ? Theme.Accent : Down ? Theme.Blend(Theme.Accent, Color.Black, 0.15f) : Theme.Blend(Theme.Accent, Color.White, 0.15f);
                Theme.Box(g, ClientRectangle, fill, fill);
            }
            else
            {
                Theme.Box(g, ClientRectangle, !Enabled ? Theme.Field : Down ? Theme.Line : Hot ? Theme.FieldHover : Theme.Field,
                    Enabled && Hot ? Theme.Dim : Theme.Line);
            }

            Color ink = !Enabled ? Theme.Dim : Primary ? Theme.Background : Theme.Text;
            if (PlayGlyph)
            {
                float s = Height * 0.2f, cx = Width / 2f + s * 0.15f, cy = Height / 2f;
                using (var fill = new SolidBrush(ink))
                    g.FillPolygon(fill, new[] { new PointF(cx - s * 0.7f, cy - s), new PointF(cx + s, cy), new PointF(cx - s * 0.7f, cy + s) });
            }
            else
            {
                Write(g, Text, Font, ClientRectangle, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    sealed class Dropdown : SkinnedControl
    {
        public readonly List<string> Items = new List<string>();
        int selected = -1;
        bool[] checks;

        public event EventHandler Changed;
        /// <summary>Raised before the list opens, so the owner can refresh <see cref="Items"/>.</summary>
        public event EventHandler Opening;
        public event Action<int> Removed;
        /// <summary>When set, each item it returns true for has a remove button.</summary>
        public Func<int, bool> CanRemove;

        public Dropdown() { Cursor = Cursors.Hand; }

        /// <summary>When set, each item is a check box with this state, and a click ticks or clears it without closing the list.</summary>
        public bool[] Checks
        {
            get => checks;
            set
            {
                checks = value;
                Invalidate();
            }
        }

        public int SelectedIndex
        {
            get => selected;
            set
            {
                if (selected == value) return;
                selected = value;
                Invalidate();
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        public string SelectedItem => selected >= 0 && selected < Items.Count ? Items[selected] : null;

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            if (!Enabled) return;
            Opening?.Invoke(this, EventArgs.Empty);

            // Not a ContextMenuStrip: it sizes rows to the longest text, so a menu stretched to this width
            // leaves a dead strip to the right of short items.
            var list = new DropdownList(Items, selected, checks, CanRemove, Font) { Width = Width - 2 };
            var host = new ToolStripControlHost(list) { AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty, Size = list.Size };
            var popup = new ToolStripDropDown { Renderer = new DarkMenuRenderer(), Padding = new Padding(1) };
            popup.Items.Add(host);
            list.Picked += index =>
            {
                if (checks != null)
                {
                    checks[index] = !checks[index];
                    list.Invalidate();
                    Invalidate();
                    Changed?.Invoke(this, EventArgs.Empty);
                    return;
                }
                popup.Close();
                SelectedIndex = index;
            };
            list.Removed += index =>
            {
                popup.Close();
                Removed?.Invoke(index);
            };
            popup.Closed += (s, a) => BeginInvoke(new Action(popup.Dispose));
            popup.Show(this, new Point(0, Height + 4));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            Theme.Box(g, ClientRectangle, Enabled && Hot ? Theme.FieldHover : Theme.Field, Enabled && Hot ? Theme.Dim : Theme.Line);

            int left = (int)(Height * 0.4f);
            Write(g, FaceText(), Font, new Rectangle(left, 0, Width - left - Height, Height), Enabled ? Theme.Text : Theme.Dim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            float s = Height * 0.11f, cx = Width - Height * 0.5f, cy = Height / 2f;
            using (var pen = new Pen(Enabled ? Theme.Muted : Theme.Dim, Math.Max(1.5f, Height * 0.05f)))
                g.DrawLines(pen, new[] { new PointF(cx - s, cy - s / 2), new PointF(cx, cy + s / 2), new PointF(cx + s, cy - s / 2) });
        }

        string FaceText()
        {
            if (checks == null) return SelectedItem ?? "";
            var ticked = new List<string>();
            for (int index = 0; index < Items.Count; index++)
                if (checks[index]) ticked.Add(Items[index]);
            return ticked.Count > 0 ? string.Join(" + ", ticked) : "None";
        }
    }

    sealed class DropdownList : ListBox
    {
        readonly int selected;
        readonly bool[] checks;
        readonly Func<int, bool> canRemove;
        readonly Font bold;
        int hot = -1;

        public event Action<int> Picked, Removed;

        public DropdownList(IEnumerable<string> items, int selected, bool[] checks, Func<int, bool> canRemove, Font font)
        {
            this.selected = selected;
            this.checks = checks;
            this.canRemove = canRemove;
            Font = font;
            bold = new Font(font, FontStyle.Bold);
            BorderStyle = BorderStyle.None;
            IntegralHeight = false;
            DrawMode = DrawMode.OwnerDrawFixed;
            ItemHeight = font.Height + (int)(14 * Theme.Scale);
            BackColor = Theme.Card;
            Cursor = Cursors.Hand;
            foreach (var item in items) Items.Add(item);
            Height = ItemHeight * Items.Count;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            using (var fill = new SolidBrush(e.Index == hot ? Theme.FieldHover : Theme.Card))
                e.Graphics.FillRectangle(fill, e.Bounds);
            int pad = (int)(12 * Theme.Scale);
            var text = new Rectangle(e.Bounds.X + pad, e.Bounds.Y, e.Bounds.Width - 2 * pad, e.Bounds.Height);
            bool current = checks != null ? checks[e.Index] : e.Index == selected;
            if (checks != null)
            {
                int box = (int)(14 * Theme.Scale), indent = box + pad * 3 / 4;
                Theme.CheckBox(e.Graphics, new Rectangle(text.X, text.Y + (text.Height - box) / 2, box, box), current, true, e.Index == hot);
                text.X += indent;
                text.Width -= indent;
            }
            else if (current)
            {
                using (var bar = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(bar, e.Bounds.X, e.Bounds.Y, (int)(3 * Theme.Scale), e.Bounds.Height);
            }
            if (Removable(e.Index))
            {
                var remove = RemoveArea(e.Bounds);
                text.Width = remove.X - text.X;
                DrawCross(e.Graphics, remove, e.Index == hot ? Theme.Text : Theme.Muted);
            }
            TextRenderer.DrawText(e.Graphics, (string)Items[e.Index], current ? bold : Font, text, Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        static void DrawCross(Graphics g, Rectangle area, Color color)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = area.Height * 0.14f, cx = area.X + area.Width / 2f, cy = area.Y + area.Height / 2f;
            using (var pen = new Pen(color, Math.Max(1.5f, area.Height * 0.06f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(pen, cx - s, cy - s, cx + s, cy + s);
                g.DrawLine(pen, cx - s, cy + s, cx + s, cy - s);
            }
        }

        bool Removable(int index) => canRemove != null && canRemove(index);

        static Rectangle RemoveArea(Rectangle row) => new Rectangle(row.Right - row.Height, row.Y, row.Height, row.Height);

        void SetHot(int index)
        {
            if (index == hot) return;
            if (hot >= 0) Invalidate(GetItemRectangle(hot));
            hot = index;
            if (hot >= 0) Invalidate(GetItemRectangle(hot));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            SetHot(IndexFromPoint(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetHot(-1);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            int index = IndexFromPoint(e.Location);
            if (index < 0) return;
            if (Removable(index) && RemoveArea(GetItemRectangle(index)).Contains(e.Location)) Removed?.Invoke(index);
            else Picked?.Invoke(index);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) bold.Dispose();
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Shows its built-in text (Cue) greyed out while it is empty. Windows draws a cue banner only in a single-line
    /// text box, so this box paints its own, inside the edit control's formatting rectangle so that it lines up with typed text.
    /// </summary>
    sealed class CueTextBox : TextBox
    {
        const int WmPaint = 0x000F, EmGetRect = 0x00B2;

        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, ref Rect lParam);

        string cue = "";

        public string Cue
        {
            get => cue;
            set { cue = value; Invalidate(); }
        }

        // The edit control repaints only the lines it changed, which would leave stale cue text on the other lines.
        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            Invalidate();
        }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg != WmPaint || TextLength > 0 || cue.Length == 0) return;
            var area = new Rect();
            SendMessage(Handle, EmGetRect, IntPtr.Zero, ref area);
            using (var g = CreateGraphics())
                TextRenderer.DrawText(g, cue, Font, Rectangle.FromLTRB(area.Left, area.Top, area.Right, area.Bottom), Theme.Dim,
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
        }
    }

    sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkMenuColors()) { RoundedEdges = false; }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Dim;
            base.OnRenderItemText(e);
        }
    }

    sealed class DarkMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Card;
        public override Color ImageMarginGradientBegin => Theme.Card;
        public override Color ImageMarginGradientMiddle => Theme.Card;
        public override Color ImageMarginGradientEnd => Theme.Card;
        public override Color MenuBorder => Theme.Line;
        public override Color MenuItemBorder => Theme.FieldHover;
        public override Color MenuItemSelected => Theme.FieldHover;
        public override Color MenuItemSelectedGradientBegin => Theme.FieldHover;
        public override Color MenuItemSelectedGradientEnd => Theme.FieldHover;
        public override Color SeparatorDark => Theme.Line;
        public override Color SeparatorLight => Theme.Card;
    }

    sealed class Readout : SkinnedControl
    {
        readonly Font big = Theme.Bold(28f), small = Theme.Regular(9.5f), tag = Theme.Bold(9f);
        string headline = "–", suffix = "", state = "";
        Color stateColor = Theme.Muted;

        /// <summary>
        /// When set, the headline sits at the right end, and the state is coloured text of the same size in the rest of the
        /// line, instead of a tag. A state too long for that room is drawn smaller rather than cut off.
        /// </summary>
        public bool StateFirst;

        public void Display(string headline, string suffix, string state, Color stateColor)
        {
            this.headline = headline;
            this.suffix = suffix;
            this.state = state;
            this.stateColor = stateColor;
            Invalidate();
        }

        static float Ascent(Graphics g, Font font)
        {
            var family = font.FontFamily;
            return font.SizeInPoints * g.DpiY / 72f * family.GetCellAscent(font.Style) / family.GetEmHeight(font.Style);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.Top;
            var size = TextRenderer.MeasureText(g, headline, big, Size.Empty, TextFormatFlags.NoPadding);
            var suffixSize = suffix.Length > 0 ? TextRenderer.MeasureText(g, suffix, small, Size.Empty, TextFormatFlags.NoPadding) : Size.Empty;
            int gap = (int)(6 * Theme.Scale), top = (Height - size.Height) / 2, baseline = (int)(top + Ascent(g, big));
            int left = StateFirst ? Width - size.Width - (suffix.Length > 0 ? gap + suffixSize.Width : 0) - 4 : 0;
            Write(g, headline, big, new Rectangle(left, top, size.Width + 4, size.Height), Theme.Text, flags);
            if (suffix.Length > 0)
                Write(g, suffix, small, new Rectangle(left + size.Width + gap, baseline - (int)Ascent(g, small), suffixSize.Width + 4, suffixSize.Height), Theme.Dim, flags);

            if (state.Length == 0) return;
            if (!StateFirst)
            {
                Theme.DrawTag(g, ClientRectangle, state, stateColor, tag);
                return;
            }
            int room = left - 3 * gap, wide = TextRenderer.MeasureText(g, state, big, Size.Empty, TextFormatFlags.NoPadding).Width;
            using (var shrunk = wide <= room ? null : new Font(big.FontFamily, big.SizeInPoints * room / wide, big.Style))
            {
                var font = shrunk ?? big;
                int y = baseline - (int)Ascent(g, font);
                Write(g, state, font, new Rectangle(0, y, room + 4, Height - y), stateColor, flags);
            }
        }
    }

    /// <summary>Level, Marker, and the argument of ColorAt all run from 0 to 100.</summary>
    sealed class SegmentBar : SkinnedControl
    {
        const int Segments = 30;
        double level;
        double marker = -1;

        public Func<double, Color> ColorAt = _ => Theme.Green;

        public double Level
        {
            get => level;
            set { level = value; Invalidate(); }
        }

        /// <summary>A value below 0 hides the marker.</summary>
        public double Marker
        {
            get => marker;
            set { marker = value; Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            float top = marker >= 0 ? Height * 0.24f : 0, gap = Math.Max(2f, Width / 150f);
            float width = (Width - gap * (Segments - 1)) / Segments, height = Height - top;

            for (int i = 0; i < Segments; i++)
            {
                double center = (i + 0.5) * 100 / Segments;
                Color color = ColorAt(center);
                using (var fill = new SolidBrush(level >= center ? color : Theme.Blend(Theme.Background, color, 0.14f)))
                    g.FillRectangle(fill, i * (width + gap), top, width, height);
            }

            if (marker < 0) return;
            float x = Math.Max(2, Math.Min(Width - 2, (float)(marker / 100 * Segments) * (width + gap) - gap / 2));
            float arrow = top * 0.9f;
            g.FillPolygon(Brushes.White, new[] { new PointF(x - arrow / 2, 0), new PointF(x + arrow / 2, 0), new PointF(x, top * 0.8f) });
            using (var pen = new Pen(Color.FromArgb(230, Color.White), Math.Max(1.5f, Width / 220f)))
                g.DrawLine(pen, x, top, x, Height);
        }
    }

    sealed class TabStrip : SkinnedControl
    {
        readonly string[] tabs;
        int selected;

        /// <summary>When set, the strip sits on the accent bar, and the selected tab takes the window colour so that it joins the page below.</summary>
        public bool OnBar;
        public event EventHandler Changed;

        public TabStrip(params string[] tabs)
        {
            this.tabs = tabs;
            Cursor = Cursors.Hand;
        }

        public int Selected
        {
            get => selected;
            set
            {
                if (selected == value) return;
                selected = value;
                Invalidate();
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }

        Rectangle TabArea(int index) => new Rectangle(index * Width / tabs.Length, 0, (index + 1) * Width / tabs.Length - index * Width / tabs.Length, Height);

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
                Selected = Math.Max(0, Math.Min(tabs.Length - 1, e.X * tabs.Length / Math.Max(1, Width)));
        }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            if (!OnBar) Theme.Box(g, ClientRectangle, Theme.Card, Theme.Line);
            for (int i = 0; i < tabs.Length; i++)
            {
                var area = TabArea(i);
                bool hot = Hot && area.Contains(Pointer);
                if (i == selected || hot)
                {
                    Color fill = OnBar ? (i == selected ? Theme.Background : Theme.Blend(Theme.Accent, Color.White, 0.35f))
                        : i == selected ? Theme.Accent : Theme.FieldHover;
                    using (var brush = new SolidBrush(fill))
                        g.FillRectangle(brush, OnBar ? area : Rectangle.Intersect(area, Rectangle.Inflate(ClientRectangle, -1, -1)));
                }
                Color ink = OnBar ? (i == selected ? Theme.Text : Theme.Background) : i == selected ? Theme.Background : hot ? Theme.Text : Theme.Muted;
                Write(g, tabs[i], Font, area, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    sealed class TierRow : SkinnedControl
    {
        readonly Font name = Theme.Bold(9.5f), detail = Theme.Regular(8.75f);
        string title = "", time = "", description = "";
        Color color = Theme.Muted;
        bool dimmed;

        public void Display(string title, string time, string description, Color color, bool dimmed)
        {
            this.title = title;
            this.time = time;
            this.description = description;
            this.color = color;
            this.dimmed = dimmed;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            using (var fill = new SolidBrush(dimmed ? Theme.Blend(Theme.Background, color, 0.3f) : color))
                g.FillRectangle(fill, ClientRectangle);

            Color ink = dimmed ? Theme.Muted : Theme.Background;
            int textX = (int)(Height * 0.3f), half = Height / 2;
            var nameSize = TextRenderer.MeasureText(g, title, name, Size.Empty, TextFormatFlags.NoPadding);
            Write(g, title, name, new Rectangle(textX, 0, nameSize.Width + 2, half + 2), ink, TextFormatFlags.Left | TextFormatFlags.Bottom);
            Write(g, time, detail, new Rectangle(textX + nameSize.Width + (int)(8 * Theme.Scale), 0, Width, half + 1), ink, TextFormatFlags.Left | TextFormatFlags.Bottom);
            Write(g, description, detail, new Rectangle(textX, half + 2, Width - 2 * textX, half - 2), ink, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
        }
    }
}
