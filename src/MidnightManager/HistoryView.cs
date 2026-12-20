using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    /// <summary>One row for each calendar night, newest first, with a bar left (early) or right (late) of that night's ideal bedtime.</summary>
    sealed class HistoryView : Panel
    {
        const int RowHeight = 30, HeaderHeight = 22;
        readonly Panel list;
        readonly Label ideal;

        public HistoryView(Rectangle bounds)
        {
            Bounds = bounds;
            Controls.Add(new Label
            {
                Text = "Dimmed nights are too old to count.", ForeColor = Theme.Muted, Font = Theme.Regular(8.75f),
                TextAlign = ContentAlignment.BottomLeft, Bounds = new Rectangle(0, 0, Width / 2, HeaderHeight),
            });
            list = new Panel { AutoScroll = true, Bounds = new Rectangle(0, HeaderHeight + 6, Width, Height - HeaderHeight - 6) };
            list.HandleCreated += (s, e) => Theme.DarkScrollBars(list.Handle);
            ideal = new Label
            {
                Text = "IDEAL BEDTIME", Font = Theme.Bold(7.5f), ForeColor = Theme.Dim, TextAlign = ContentAlignment.BottomCenter,
                Bounds = new Rectangle(0, 0, 120, HeaderHeight),
            };
            Controls.Add(ideal);
            Controls.Add(list);
        }

        /// <summary>The rows come after the window scaled its controls to the screen, so they scale themselves.</summary>
        public void Display(List<(DateTime Date, DateTime? Bedtime, int? IdealMinute, double? Lateness, bool Paused)> nights)
        {
            list.SuspendLayout();
            while (list.Controls.Count > 0) list.Controls[0].Dispose();
            list.AutoScrollPosition = Point.Empty;
            int width = list.Width - SystemInformation.VerticalScrollBarWidth, height = (int)(RowHeight * Theme.Scale);
            ideal.Left = list.Left + NightRow.BarCenter(width) - ideal.Width / 2;
            for (int i = 0; i < nights.Count; i++)
                list.Controls.Add(new NightRow(nights[i], i >= NightLog.MemoryNights) { Bounds = new Rectangle(0, i * height, width, height) });
            if (nights.Count == 0)
                list.Controls.Add(new Label { Text = "No nights recorded yet.", ForeColor = Theme.Muted, TextAlign = ContentAlignment.MiddleCenter, Dock = DockStyle.Fill });
            list.ResumeLayout();
        }

        public static string DescribeLateness(double minutes)
        {
            int rounded = (int)Math.Round(minutes);
            return rounded == 0 ? "On time" : Math.Abs(rounded) + (rounded > 0 ? " min late" : " min early");
        }
    }

    sealed class NightRow : SkinnedControl
    {
        /// <summary>Lateness at the end of the bar. Later nights fill the bar, and their text gives the exact minutes.</summary>
        const float Reach = 180;
        const float BarStart = 0.72f, BarEnd = 0.98f;
        readonly Font font = Theme.Regular(9f);
        readonly (DateTime Date, DateTime? Bedtime, int? IdealMinute, double? Lateness, bool Paused) night;
        readonly bool old;

        public NightRow((DateTime Date, DateTime? Bedtime, int? IdealMinute, double? Lateness, bool Paused) night, bool old)
        {
            this.night = night;
            this.old = old;
            SetStyle(ControlStyles.Selectable, false);
        }

        public static int BarCenter(int width) => (int)(width * (BarStart + BarEnd) / 2);

        Rectangle Column(float from, float to) => new Rectangle((int)(Width * from), 0, (int)(Width * (to - from)), Height);

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = Begin(e);
            var flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            Color text = old ? Theme.Dim : Theme.Text, detail = old ? Theme.Dim : Theme.Muted;
            Write(g, night.Date.ToString("ddd d MMM", CultureInfo.InvariantCulture), font, Column(0.02f, 0.17f), text, flags);
            if (night.Bedtime != null)
            {
                Write(g, TimeWindow.Format((int)night.Bedtime.Value.TimeOfDay.TotalMinutes), font, Column(0.18f, 0.31f), text, flags);
                Write(g, HistoryView.DescribeLateness(night.Lateness.Value), font, Column(0.32f, 0.46f), detail, flags);
                Write(g, "vs " + TimeWindow.Format(night.IdealMinute.Value), font, Column(0.47f, 0.60f), Theme.Dim, flags);
                if (night.Paused) Write(g, "Paused", font, Column(0.61f, 0.71f), old ? Theme.Dim : Theme.Amber, flags);
            }
            else
            {
                Write(g, "No record", font, Column(0.18f, 0.46f), Theme.Dim, flags);
            }

            float center = BarCenter(Width), half = Width * (BarEnd - BarStart) / 2;
            using (var line = new Pen(Theme.Line))
                g.DrawLine(line, center, Height * 0.15f, center, Height * 0.85f);
            if (night.Lateness == null || Math.Round(night.Lateness.Value) == 0) return;

            double late = night.Lateness.Value;
            float length = (float)Math.Min(1, Math.Abs(late) / Reach) * half, top = Height * 0.3f;
            var bar = new RectangleF(late > 0 ? center : center - length, top, length, Height - 2 * top);
            var color = late < 0 ? Theme.Green : late <= 60 ? Theme.Amber : Theme.Red;
            using (var fill = new SolidBrush(old ? Theme.WithAlpha(color, 90) : color))
                g.FillRectangle(fill, Rectangle.Round(bar));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) font.Dispose();
            base.Dispose(disposing);
        }
    }
}
