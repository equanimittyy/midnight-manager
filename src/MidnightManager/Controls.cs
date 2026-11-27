using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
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

    sealed class Card : Panel
    {
        public Card()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Card;
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Theme.Background);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 14 * Theme.Scale))
            using (var fill = new SolidBrush(BackColor))
            using (var edge = new Pen(Theme.Line))
            {
                g.FillPath(fill, shape);
                g.DrawPath(edge, shape);
            }
        }
    }

    sealed class MoonTile : SkinnedControl
    {
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            var area = new RectangleF(0, 0, Width - 1, Height - 1);
            using (var tile = new SolidBrush(MoonGlyph.Tile))
                MoonGlyph.Paint(g, area, tile, MoonGlyph.Gold);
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

    sealed class OpacityButton : LucideButton
    {
        // Lucide "contrast".
        protected override void AddStrokes(GraphicsPath path)
        {
            path.AddEllipse(2, 2, 20, 20);
            path.StartFigure();
            path.AddArc(6, 6, 12, 12, 90, -180);
            path.AddLine(12, 6, 12, 18);
            path.CloseFigure();
        }
    }

    sealed class Pill : SkinnedControl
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
            if (Text.Length > 0) Theme.DrawPill(g, ClientRectangle, Text, tint, Font);
        }
    }

    sealed class Toggle : SkinnedControl
    {
        readonly Timer slide = new Timer { Interval = 15 };
        bool on;
        float knob;

        public event EventHandler Changed;

        public Toggle()
        {
            Cursor = Cursors.Hand;
            slide.Tick += (s, e) =>
            {
                float target = on ? 1 : 0;
                knob += (target - knob) * 0.35f;
                if (Math.Abs(target - knob) < 0.02f)
                {
                    knob = target;
                    slide.Stop();
                }
                Invalidate();
            };
        }

        public bool Checked
        {
            get => on;
            set
            {
                if (on == value) return;
                on = value;
                if (IsHandleCreated && Visible) slide.Start();
                else knob = on ? 1 : 0;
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
            float h = Height * 0.8f, w = h * 1.75f;
            var track = new RectangleF(Width - w - 1, (Height - h) / 2, w, h);
            using (var shape = Theme.Rounded(track, h / 2))
            {
                using (var off = new SolidBrush(Hot ? Theme.FieldHover : Theme.Field))
                    g.FillPath(off, shape);
                if (knob > 0)
                    using (var lit = new SolidBrush(Theme.WithAlpha(Theme.Accent, (int)(255 * knob))))
                        g.FillPath(lit, shape);
                using (var edge = new Pen(Theme.Line))
                    g.DrawPath(edge, shape);
            }

            float inset = h * 0.16f, d = h - 2 * inset;
            float x = track.X + inset + knob * (w - 2 * inset - d);
            using (var dot = new SolidBrush(Theme.Blend(Theme.Muted, Theme.Background, knob)))
                g.FillEllipse(dot, x, track.Y + inset, d, d);

            Write(g, Text, Font, new Rectangle(0, 0, (int)track.X - 8, Height), Enabled ? Theme.Text : Theme.Dim,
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

        float Knob => Height * 0.6f;
        float Halo => Knob * 0.8f;

        RectangleF Track
        {
            get
            {
                // The halo is the widest part, and 1 px more keeps its anti-aliased edge, so neither end clips.
                float thickness = Math.Max(4, Height * 0.18f), inset = Halo + 1;
                return new RectangleF(inset, (Height - thickness) / 2, Width - 2 * inset, thickness);
            }
        }

        void Seek(int x)
        {
            var track = Track;
            float fraction = Math.Max(0, Math.Min(1, (x - track.X) / track.Width));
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
            float d = Knob, cy = Height / 2f;
            float cx = track.X + track.Width * (current - Minimum) / Math.Max(1, Maximum - Minimum);

            using (var shape = Theme.Rounded(track, track.Height / 2))
            using (var empty = new SolidBrush(Theme.Field))
                g.FillPath(empty, shape);

            var filled = new RectangleF(track.X, track.Y, Math.Max(track.Height, cx - track.X), track.Height);
            using (var shape = Theme.Rounded(filled, track.Height / 2))
            using (var fill = new SolidBrush(Enabled ? Theme.Accent : Theme.Dim))
                g.FillPath(fill, shape);

            if (Enabled && (Hot || dragging))
                using (var halo = new SolidBrush(Theme.WithAlpha(Theme.Accent, 50)))
                    g.FillEllipse(halo, cx - Halo, cy - Halo, Halo * 2, Halo * 2);
            using (var knob = new SolidBrush(Enabled ? Color.White : Theme.Muted))
                g.FillEllipse(knob, cx - d / 2, cy - d / 2, d, d);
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
            using (var shape = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), (Height - 1.5f) / 2))
            using (var fill = new SolidBrush(Theme.Field))
            using (var edge = new Pen(Theme.Line))
            {
                g.FillPath(fill, shape);
                g.DrawPath(edge, shape);
            }
            DrawButton(g, Minus, false);
            DrawButton(g, Plus, true);
            Write(g, Format(current), Font, new Rectangle(Height, 0, Width - 2 * Height, Height), Enabled ? Theme.Text : Theme.Dim,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        void DrawButton(Graphics g, RectangleF area, bool plus)
        {
            bool hot = Enabled && Hot && area.Contains(Pointer);
            var circle = RectangleF.Inflate(area, -area.Height * 0.16f, -area.Height * 0.16f);
            if (hot)
                using (var fill = new SolidBrush(Down ? Theme.Line : Theme.FieldHover))
                    g.FillEllipse(fill, circle);

            float arm = area.Height * 0.15f, cx = area.X + area.Width / 2, cy = area.Y + area.Height / 2;
            using (var pen = new Pen(!Enabled ? Theme.Dim : hot ? Theme.Text : Theme.Muted, Math.Max(1.5f, area.Height * 0.055f)))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                g.DrawLine(pen, cx - arm, cy, cx + arm, cy);
                if (plus) g.DrawLine(pen, cx, cy - arm, cx, cy + arm);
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
            var area = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var shape = Theme.Rounded(area, Height * 0.28f))
            {
                if (Primary && Enabled)
                {
                    Color fill = !Hot ? Theme.Accent : Down ? Theme.Blend(Theme.Accent, Color.Black, 0.15f) : Theme.Blend(Theme.Accent, Color.White, 0.2f);
                    using (var brush = new SolidBrush(fill))
                        g.FillPath(brush, shape);
                }
                else
                {
                    using (var fill = new SolidBrush(!Enabled ? Theme.Field : Down ? Theme.Line : Hot ? Theme.FieldHover : Theme.Field))
                        g.FillPath(fill, shape);
                    using (var edge = new Pen(Theme.Line))
                        g.DrawPath(edge, shape);
                }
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
            using (var shape = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Height * 0.28f))
            using (var fill = new SolidBrush(Enabled && Hot ? Theme.FieldHover : Theme.Field))
            using (var edge = new Pen(Theme.Line))
            {
                g.FillPath(fill, shape);
                g.DrawPath(edge, shape);
            }

            int left = (int)(Height * 0.4f);
            Write(g, FaceText(), Font, new Rectangle(left, 0, Width - left - Height, Height), Enabled ? Theme.Text : Theme.Dim,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);

            float s = Height * 0.11f, cx = Width - Height * 0.5f, cy = Height / 2f;
            using (var pen = new Pen(Enabled ? Theme.Muted : Theme.Dim, Math.Max(1.5f, Height * 0.05f)))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new[] { new PointF(cx - s, cy - s / 2), new PointF(cx, cy + s / 2), new PointF(cx + s, cy - s / 2) });
            }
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
                DrawCheckBox(e.Graphics, new Rectangle(text.X, text.Y + (text.Height - box) / 2, box, box), current);
                text.X += indent;
                text.Width -= indent;
            }
            if (Removable(e.Index))
            {
                var remove = RemoveArea(e.Bounds);
                text.Width = remove.X - text.X;
                DrawCross(e.Graphics, remove, e.Index == hot ? Theme.Text : Theme.Muted);
            }
            TextRenderer.DrawText(e.Graphics, (string)Items[e.Index], current ? bold : Font, text, current ? Theme.Accent : Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        static void DrawCheckBox(Graphics g, Rectangle area, bool on)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = Theme.Rounded(area, area.Height * 0.25f))
            {
                if (!on)
                {
                    using (var edge = new Pen(Theme.Dim))
                        g.DrawPath(edge, shape);
                    return;
                }
                using (var fill = new SolidBrush(Theme.Accent))
                    g.FillPath(fill, shape);
            }
            using (var pen = new Pen(Theme.Background, Math.Max(1.5f, area.Height * 0.14f)))
            {
                pen.StartCap = pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                g.DrawLines(pen, new[]
                {
                    new PointF(area.X + area.Width * 0.26f, area.Y + area.Height * 0.52f),
                    new PointF(area.X + area.Width * 0.44f, area.Y + area.Height * 0.70f),
                    new PointF(area.X + area.Width * 0.75f, area.Y + area.Height * 0.32f),
                });
            }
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
        readonly Font big = Theme.Bold(28f), small = Theme.Regular(9.5f), pill = Theme.Bold(9f);
        string headline = "–", suffix = "", state = "";
        Color stateColor = Theme.Muted;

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
            int top = (Height - size.Height) / 2;
            Write(g, headline, big, new Rectangle(0, top, size.Width + 4, size.Height), Theme.Text, flags);

            if (suffix.Length > 0)
            {
                int baseline = (int)(top + Ascent(g, big));
                var suffixSize = TextRenderer.MeasureText(g, suffix, small, Size.Empty, TextFormatFlags.NoPadding);
                var at = new Rectangle(size.Width + (int)(6 * Theme.Scale), baseline - (int)Ascent(g, small), suffixSize.Width + 4, suffixSize.Height);
                Write(g, suffix, small, at, Theme.Dim, flags);
            }

            if (state.Length > 0) Theme.DrawPill(g, ClientRectangle, state, stateColor, pill);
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
                var segment = new RectangleF(i * (width + gap), top, width, height);
                using (var shape = Theme.Rounded(segment, Math.Min(width, height) * 0.3f))
                using (var fill = new SolidBrush(level >= center ? color : Theme.Blend(Theme.Card, color, 0.14f)))
                    g.FillPath(fill, shape);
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

        RectangleF TabArea(int index)
        {
            float width = (Width - 1f) / tabs.Length;
            return new RectangleF(index * width, 0, width, Height - 1);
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
            using (var shape = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Height / 2f))
            using (var fill = new SolidBrush(Theme.Card))
            using (var edge = new Pen(Theme.Line))
            {
                g.FillPath(fill, shape);
                g.DrawPath(edge, shape);
            }

            for (int i = 0; i < tabs.Length; i++)
            {
                var area = TabArea(i);
                if (i == selected)
                {
                    var inner = RectangleF.Inflate(area, -3, -3);
                    using (var shape = Theme.Rounded(inner, inner.Height / 2))
                    using (var fill = new SolidBrush(Theme.Accent))
                        g.FillPath(fill, shape);
                }
                bool hot = Hot && area.Contains(Pointer);
                Color ink = i == selected ? Theme.Background : hot ? Theme.Text : Theme.Muted;
                Write(g, tabs[i], Font, Rectangle.Round(area), ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }
    }

    sealed class TierRow : SkinnedControl
    {
        readonly Font name = Theme.Bold(9.5f), detail = Theme.Regular(8.75f);
        string title = "", time = "", description = "";
        Color dot = Theme.Muted;
        bool current;

        public void Display(string title, string time, string description, Color dot, bool current)
        {
            this.title = title;
            this.time = time;
            this.description = description;
            this.dot = dot;
            this.current = current;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            if (current)
                using (var shape = Theme.Rounded(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Height * 0.25f))
                using (var fill = new SolidBrush(Theme.Field))
                    g.FillPath(fill, shape);

            float d = Height * 0.22f, pad = Height * 0.25f;
            using (var brush = new SolidBrush(dot))
                g.FillEllipse(brush, pad, Height * 0.3f - d / 2, d, d);

            int textX = (int)(pad * 2 + d), half = Height / 2;
            var nameSize = TextRenderer.MeasureText(g, title, name, Size.Empty, TextFormatFlags.NoPadding);
            Write(g, title, name, new Rectangle(textX, 0, nameSize.Width + 2, half + 2), Theme.Text, TextFormatFlags.Left | TextFormatFlags.Bottom);
            Write(g, time, detail, new Rectangle(textX + nameSize.Width + (int)(8 * Theme.Scale), 0, Width, half + 1), Theme.Muted, TextFormatFlags.Left | TextFormatFlags.Bottom);
            Write(g, description, detail, new Rectangle(textX, half + 2, Width - textX, half - 2), Theme.Dim, TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);
        }
    }
}
