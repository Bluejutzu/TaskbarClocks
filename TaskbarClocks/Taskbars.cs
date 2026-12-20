using Forms = System.Windows.Forms;
using static TaskbarClocks.NativeMethods;

namespace TaskbarClocks;

public static class Taskbars
{
    // main taskbar first, then the ones on other monitors
    public static List<IntPtr> All()
    {
        var list = new List<IntPtr>();

        IntPtr main = FindWindow("Shell_TrayWnd", null);
        if (main != IntPtr.Zero)
            list.Add(main);

        IntPtr next = IntPtr.Zero;
        while ((next = FindWindowEx(IntPtr.Zero, next, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
            list.Add(next);

        return list;
    }

    public static List<IntPtr> Selected(string monitor)
    {
        var all = All();
        if (monitor == "*") return all;

        var match = all.Where(t => Forms.Screen.FromHandle(t).DeviceName == monitor).Take(1).ToList();

        // unplugged or never picked, so use the main taskbar
        return match.Count > 0 ? match : all.Take(1).ToList();
    }
}
