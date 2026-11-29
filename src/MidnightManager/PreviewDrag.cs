using System;
using System.Drawing;
using System.Windows.Forms;
using MidnightManager.Core;

namespace MidnightManager
{
    sealed class PreviewDrag
    {
        Point grab;
        bool dragging;

        // Both rectangles are in screen coordinates, because the banner moves its whole window and a cover moves a block inside its own.
        public PreviewDrag(Control window, Func<Rectangle> block, Func<Rectangle> area, Action<double, double> move)
        {
            window.MouseDown += (s, e) =>
            {
                var at = window.PointToScreen(e.Location);
                if (e.Button != MouseButtons.Left || !block().Contains(at)) return;
                dragging = true;
                window.Capture = true;
                grab = new Point(at.X - block().X, at.Y - block().Y);
            };
            window.MouseMove += (s, e) =>
            {
                var at = window.PointToScreen(e.Location);
                window.Cursor = dragging || block().Contains(at) ? Cursors.SizeAll : Cursors.Default;
                if (!dragging) return;
                var (x, y) = Placement.Locate(new Point(at.X - grab.X, at.Y - grab.Y), block().Size, area());
                move(x, y);
            };
            window.MouseUp += (s, e) =>
            {
                dragging = false;
                window.Capture = false;
            };
        }
    }
}
