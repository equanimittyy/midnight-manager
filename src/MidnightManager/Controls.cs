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

    sealed class Surface : Panel
    {
        public int Radius = 12;

        public Surface()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Surface;
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Theme.Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Theme.FillRound(g, new RectangleF(0, 0, Width, Height), Radius * Theme.Scale, BackColor);
        }
    }

    /// <summary>Line icons on a 24-unit grid with 2-unit round strokes, the grid of the Lucide buttons.</summary>
    static class Glyphs
    {
        public static void Moon(GraphicsPath path)
        {
            // Two circles cut each other at (10.8, 3.1) and (20.9, 13.2): the outer arc runs round the big one, the inner arc back round the bite.
            path.AddArc(3f, 3f, 18f, 18f, 7.49f, 255.02f);
            path.AddArc(10f, -1f, 15f, 15f, 207.16f, -144.32f);
            path.CloseFigure();
        }

        public static void Microphone(GraphicsPath path)
        {
            path.AddArc(9f, 2f, 6f, 6f, 180f, 180f);
            path.AddArc(9f, 8f, 6f, 6f, 0f, 180f);
            path.CloseFigure();
            path.StartFigure();
            path.AddArc(5f, 5f, 14f, 14f, 0f, 180f);
            path.StartFigure();
            path.AddLine(12f, 19f, 12f, 22f);
        }

        public static void Clock(GraphicsPath path)
        {
            path.AddEllipse(3f, 3f, 18f, 18f);
            path.StartFigure();
            path.AddLines(new[] { new PointF(12f, 7f), new PointF(12f, 12f), new PointF(15.5f, 14f) });
        }

        public static void Sliders(GraphicsPath path)
        {
            foreach (var (y, knob) in new[] { (6f, 10f), (12f, 16f), (18f, 8f) })
            {
                path.StartFigure();
                path.AddLine(3f, y, knob - 2f, y);
                path.StartFigure();
                path.AddEllipse(knob - 2f, y - 2f, 4f, 4f);
                path.StartFigure();
                path.AddLine(knob + 2f, y, 21f, y);
            }
        }

        public static void Draw(Graphics g, Action<GraphicsPath> glyph, RectangleF area, Color ink)
        {
            var state = g.Save();
            g.TranslateTransform(area.X, area.Y);
            g.ScaleTransform(area.Width / 24f, area.Height / 24f);
            using (var path = new GraphicsPath())
            using (var pen = new Pen(ink, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                glyph(path);
                g.DrawPath(pen, path);
            }
            g.Restore(state);
        }
    }

    /// <summary>
    /// A button drawn from a Lucide icon (see third_party_notices.txt). Lucide draws on a 24-unit grid with
    /// 2-unit round strokes; subclasses add their shapes in those units.
    /// </summary>
    abstract class LucideButton : SkinnedControl
    {
        protected LucideButton() { Cursor = Cursors.Hand; }

        protected Color Ink => !Enabled ? Theme.Dim : Hot ? Theme.Text : Theme.Muted;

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
            float size = 8 * Theme.Scale;
            int x = (int)(size + 10 * Theme.Scale);
            using (var brush = new SolidBrush(tint))
                g.FillEllipse(brush, 0, (Height - size) / 2, size, size);
            Write(g, Text, Font, new Rectangle(x, 0, Width - x, Height), Theme.Muted,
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
            float width = 36 * Theme.Scale, height = 20 * Theme.Scale, knob = 16 * Theme.Scale, pad = 2 * Theme.Scale;
            var track = new RectangleF(Width - width - 1, (Height - height) / 2, width, height);
            Color fill = on ? (Enabled ? Theme.Accent : Theme.Blend(Theme.Background, Theme.Accent, 0.4f))
                : Enabled && Hot ? Theme.Blend(Theme.Track, Theme.Text, 0.15f) : Enabled ? Theme.Track : Theme.Raised;
            Theme.FillPill(g, track, fill);
            using (var brush = new SolidBrush(!Enabled ? Theme.Dim : on ? Theme.Background : Theme.Text))
                g.FillEllipse(brush, on ? track.Right - pad - knob : track.X + pad, track.Y + pad, knob, knob);
            int room = (int)(Width - width - 12 * Theme.Scale);
            Write(g, Text, Font, new Rectangle(0, 0, room, Height), Enabled ? Theme.Text : Theme.Dim,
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

        int Thumb => (int)(14 * Theme.Scale);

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
            Theme.FillPill(g, track, Theme.Track);
            if (cx > track.X) Theme.FillPill(g, new RectangleF(track.X, track.Y, cx - track.X, track.Height), Enabled ? Theme.Accent : Theme.Dim);
            using (var thumb = new SolidBrush(!Enabled ? Theme.Dim : Hot || dragging ? Color.White : Theme.Text))
                g.FillEllipse(thumb, cx - Thumb / 2f, (Height - Thumb) / 2f, Thumb, Thumb);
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
                    BackColor = Theme.Raised, ForeColor = Theme.Text, Font = Font,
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
            Theme.FillPill(g, ClientRectangle, Theme.Raised);
            DrawButton(g, Minus, false);
            DrawButton(g, Plus, true);
            Write(g, Format(current), Font, new Rectangle(Height, 0, Width - 2 * Height, Height), Enabled ? Theme.Text : Theme.Dim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        void DrawButton(Graphics g, RectangleF area, bool plus)
        {
            bool hot = Enabled && Hot && area.Contains(Pointer);
            if (hot)
                using (var fill = new SolidBrush(Down ? Theme.Track : Theme.Hover))
                    g.FillEllipse(fill, RectangleF.Inflate(area, -3 * Theme.Scale, -3 * Theme.Scale));

            int arm = (int)(area.Height * 0.15f), thickness = Math.Max(2, (int)(2 * Theme.Scale));
            int cx = (int)(area.X + area.Width / 2), cy = Height / 2;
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
            Color fill = !Enabled ? Theme.Raised
                : Primary ? (Down ? Theme.Blend(Theme.Text, Color.Black, 0.15f) : Hot ? Color.White : Theme.Text)
                : Down ? Theme.Track : Hot ? Theme.Hover : Theme.Raised;
            Theme.FillPill(g, ClientRectangle, fill);

            Color ink = !Enabled ? Theme.Dim : Primary ? Theme.Background : Theme.Text;
            if (PlayGlyph)
            {
                float s = Height * 0.2f, cx = Width / 2f + s * 0.15f, cy = Height / 2f;
                using (var brush = new SolidBrush(ink))
                    g.FillPolygon(brush, new[] { new PointF(cx - s * 0.7f, cy - s), new PointF(cx + s, cy), new PointF(cx - s * 0.7f, cy + s) });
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
            Theme.FillPill(g, ClientRectangle, Enabled && Hot ? Theme.Hover : Theme.Raised);

            int left = (int)(Height * 0.5f);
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
            BackColor = Theme.Surface;
            Cursor = Cursors.Hand;
            foreach (var item in items) Items.Add(item);
            Height = ItemHeight * Items.Count;
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            using (var fill = new SolidBrush(e.Index == hot ? Theme.Hover : Theme.Surface))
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
        public override Color ToolStripDropDownBackground => Theme.Surface;
        public override Color ImageMarginGradientBegin => Theme.Surface;
        public override Color ImageMarginGradientMiddle => Theme.Surface;
        public override Color ImageMarginGradientEnd => Theme.Surface;
        public override Color MenuBorder => Theme.Raised;
        public override Color MenuItemBorder => Theme.Hover;
        public override Color MenuItemSelected => Theme.Hover;
        public override Color MenuItemSelectedGradientBegin => Theme.Hover;
        public override Color MenuItemSelectedGradientEnd => Theme.Hover;
        public override Color SeparatorDark => Theme.Raised;
        public override Color SeparatorLight => Theme.Surface;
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
                Theme.FillRound(g, new RectangleF(i * (width + gap), top, width, height), 2 * Theme.Scale,
                    level >= center ? color : Theme.Blend(Parent?.BackColor ?? Theme.Background, color, 0.18f));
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

        public Color[] Dots;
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

        Rectangle TabArea(int index)
        {
            int pad = (int)(3 * Theme.Scale), width = Width - 2 * pad;
            int left = pad + index * width / tabs.Length, right = pad + (index + 1) * width / tabs.Length;
            return new Rectangle(left, pad, right - left, Height - 2 * pad);
        }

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
            Theme.FillPill(g, ClientRectangle, Theme.Raised);
            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
            for (int i = 0; i < tabs.Length; i++)
            {
                var area = TabArea(i);
                bool hot = Hot && area.Contains(Pointer);
                if (i == selected) Theme.FillPill(g, area, Theme.Text);
                else if (hot) Theme.FillPill(g, area, Theme.Hover);
                Color ink = i == selected ? Theme.Background : hot ? Theme.Text : Theme.Muted;

                int text = TextRenderer.MeasureText(g, tabs[i], Font, Size.Empty, flags).Width;
                float dot = Dots == null ? 0 : 8 * Theme.Scale, gap = Dots == null ? 0 : 6 * Theme.Scale;
                float x = area.X + Math.Max(0, (area.Width - dot - gap - text) / 2);
                if (Dots != null)
                    using (var brush = new SolidBrush(Dots[i]))
                        g.FillEllipse(brush, x, area.Y + (area.Height - dot) / 2, dot, dot);
                int left = (int)(x + dot + gap);
                Write(g, tabs[i], Font, new Rectangle(left, area.Y, area.Right - left, area.Height), ink, flags | TextFormatFlags.EndEllipsis);
            }
        }
    }

    sealed class TierTimes : SkinnedControl
    {
        readonly Font name = Theme.Bold(9.5f), detail = Theme.Regular(8.75f);
        readonly string[] times = new string[4];
        int selected;

        public event Action<int> Picked;

        public TierTimes() { Cursor = Cursors.Hand; }

        public void Display(string[] times, int selected)
        {
            Array.Copy(times, this.times, this.times.Length);
            this.selected = selected;
            Invalidate();
        }

        Rectangle Area(int index) => new Rectangle(index * Width / times.Length, 0, (index + 1) * Width / times.Length - index * Width / times.Length, Height);

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left) Picked?.Invoke(Math.Max(0, Math.Min(times.Length - 1, e.X * times.Length / Math.Max(1, Width))));
        }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            int pad = (int)(12 * Theme.Scale), dot = (int)(8 * Theme.Scale), half = Height / 2;
            for (int i = 0; i < times.Length; i++)
            {
                var area = Rectangle.Inflate(Area(i), -(int)(3 * Theme.Scale), 0);
                bool hot = Hot && area.Contains(Pointer);
                if (i == selected || hot)
                    Theme.FillRound(g, area, 10 * Theme.Scale, i == selected ? Theme.Raised : Theme.Blend(Parent?.BackColor ?? Theme.Background, Theme.Raised, 0.5f));
                var tier = (NagTier)i;
                int lineHeight = TextRenderer.MeasureText(g, "Ag", name, Size.Empty, TextFormatFlags.NoPadding).Height, top = half - lineHeight + 1;
                using (var brush = new SolidBrush(Theme.TierColor(tier)))
                    g.FillEllipse(brush, area.X + pad, top + (lineHeight - dot) / 2, dot, dot);
                int left = area.X + pad + dot + (int)(8 * Theme.Scale);
                Write(g, tier.ToString(), name, new Rectangle(left, top, area.Right - left, lineHeight), Theme.Text, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
                Write(g, times[i] ?? "", detail, new Rectangle(left, half + 3, area.Right - left, half - 3), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                name.Dispose();
                detail.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    sealed class SideMenu : SkinnedControl
    {
        const int Pad = 12, FirstItem = 72, ItemHeight = 40, ItemGap = 4;
        readonly (string Name, Action<GraphicsPath> Glyph)[] pages;
        readonly Font bold = Theme.Bold(10f), title = Theme.Bold(10.5f), small = Theme.Regular(8.75f);
        int selected;

        public string Version = "";
        public event EventHandler Changed;

        public SideMenu(params (string Name, Action<GraphicsPath> Glyph)[] pages)
        {
            this.pages = pages;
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

        static int S(float value) => (int)(value * Theme.Scale);

        Rectangle Item(int index) => new Rectangle(S(Pad), S(FirstItem + index * (ItemHeight + ItemGap)), Width - 2 * S(Pad), S(ItemHeight));

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < pages.Length; i++)
                if (Item(i).Contains(e.Location)) Selected = i;
        }

        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            var mark = new RectangleF(S(Pad + 10), S(20), S(30), S(30));
            using (var tile = new SolidBrush(MoonGlyph.Tile))
                MoonGlyph.Paint(g, mark, tile, MoonGlyph.Gold);
            int name = (int)mark.Right + S(12);
            Write(g, "Midnight Manager", title, new Rectangle(name, (int)mark.Y, Width - name, (int)mark.Height), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            for (int i = 0; i < pages.Length; i++)
            {
                var item = Item(i);
                bool hot = Hot && item.Contains(Pointer);
                if (i == selected) Theme.FillRound(g, item, S(10), Theme.Raised);
                else if (hot) Theme.FillRound(g, item, S(10), Theme.Blend(Theme.Background, Theme.Raised, 0.6f));
                Glyphs.Draw(g, pages[i].Glyph, new RectangleF(item.X + S(12), item.Y + (item.Height - S(20)) / 2f, S(20), S(20)), Theme.Text);
                int left = item.X + S(12 + 20 + 16);
                Write(g, pages[i].Name, i == selected ? bold : Font, new Rectangle(left, item.Y, item.Right - left, item.Height), Theme.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }

            Write(g, Version, small, new Rectangle(S(Pad + 12), Height - S(44), Width - S(2 * Pad), S(28)), Theme.Dim,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                bold.Dispose();
                title.Dispose();
                small.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
