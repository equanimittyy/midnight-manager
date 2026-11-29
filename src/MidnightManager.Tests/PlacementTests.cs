using System.Drawing;
using MidnightManager.Core;
using Xunit;

public class PlacementTests
{
    static readonly Rectangle Screen = new Rectangle(100, 50, 1000, 600);
    static readonly Size Block = new Size(200, 100);

    [Fact]
    public void FractionsSpanTheFreeSpace()
    {
        Assert.Equal(new Point(100, 50), Placement.Place(Block, Screen, 0, 0));
        Assert.Equal(new Point(500, 300), Placement.Place(Block, Screen, 0.5, 0.5));
        Assert.Equal(new Point(900, 550), Placement.Place(Block, Screen, 1, 1));
    }

    [Fact]
    public void LocateUndoesPlace()
    {
        var (x, y) = Placement.Locate(new Point(300, 175), Block, Screen);
        Assert.Equal(0.25, x);
        Assert.Equal(0.25, y);
        Assert.Equal(new Point(300, 175), Placement.Place(Block, Screen, x, y));
    }

    [Fact]
    public void DraggingPastAnEdgeStopsAtTheEdge()
    {
        Assert.Equal((0.0, 1.0), Placement.Locate(new Point(-400, 2000), Block, Screen));
    }

    [Fact]
    public void BlockAsWideAsTheScreenSitsAtItsEdge()
    {
        var wide = new Size(Screen.Width, 100);
        Assert.Equal(Screen.Left, Placement.Place(wide, Screen, 0.7, 0).X);
        Assert.Equal(0, Placement.Locate(new Point(Screen.Left, 50), wide, Screen).X);
    }
}
