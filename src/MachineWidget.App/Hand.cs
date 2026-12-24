using System.Runtime.InteropServices;
using System.Windows;

namespace MachineWidget.App;

/// <summary>What the person's hands are doing at this moment.</summary>
public interface IHand
{
    /// <summary>In physical pixels.</summary>
    Point Cursor { get; }

    bool CtrlIsDown { get; }
}

/// <summary>Asks Windows itself, because WPF only follows the mouse and the keys while they are meant for one of its windows.</summary>
public sealed class Hand : IHand
{
    private const int CtrlKey = 0x11;

    public Point Cursor
    {
        get
        {
            var at = System.Windows.Forms.Cursor.Position;
            return new Point(at.X, at.Y);
        }
    }

    public bool CtrlIsDown => GetAsyncKeyState(CtrlKey) < 0;

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);
}
