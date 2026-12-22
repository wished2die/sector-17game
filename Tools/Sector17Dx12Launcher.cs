// Compiled as a Windows GUI application by SectorBuild.Windows; not a Unity player copy.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("Sector 17 — DirectX 12")]
[assembly: AssemblyProduct("Сектор 17")]
[assembly: AssemblyDescription("Запуск игры в DirectX 12")]
[assembly: AssemblyVersion("1.0.0.0")]
internal static class Dx12Launcher
{
    // Quote for the Windows argv convention. No shell, environment expansion or PATH search.
    internal static string Quote(string arg)
    {
        var b = new StringBuilder().Append('"'); int slashes = 0;
        foreach (char c in arg)
        {
            if (c == '\\') { slashes++; continue; }
            if (c == '"') b.Append('\\', slashes * 2 + 1);
            else b.Append('\\', slashes);
            b.Append(c); slashes = 0;
        }
        return b.Append('\\', slashes * 2).Append('"').ToString();
    }

    static int Error(string msg, bool unattended, int code)
    {
        Console.Error.WriteLine(msg);
        if (!unattended) MessageBox.Show(msg, "Сектор 17 · DirectX 12",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return code;
    }

    [STAThread]
    static int Main(string[] args)
    {
        bool unattended = Array.Exists(args, delegate(string a) { return String.Equals(a, "-batchmode", StringComparison.OrdinalIgnoreCase); });
        try
        {
            string folder = AppDomain.CurrentDomain.BaseDirectory;
            string player = Path.Combine(folder, "Sector17.exe");
            if (!File.Exists(player)) return Error("Не найден Sector17.exe. Распакуйте игру целиком и оставьте оба файла запуска рядом.", unattended, 2);
            var command = new StringBuilder("-force-d3d12");
            foreach (string a in args)
            {
                string key = a.ToLowerInvariant();
                if (key == "-force-d3d12") continue;
                if (key == "-force-d3d11" || key == "-force-d3d9" || key == "-force-vulkan" || key == "-force-metal" ||
                    key.StartsWith("-force-glcore", StringComparison.Ordinal) || key.StartsWith("-force-gles", StringComparison.Ordinal))
                    return Error("Для выбора другого графического режима запускайте Sector17.exe.", unattended, 2);
                command.Append(' ').Append(Quote(a));
            }
            var info = new ProcessStartInfo(player, command.ToString()) { UseShellExecute = false, WorkingDirectory = folder };
            using (var child = Process.Start(info)) { child.WaitForExit(); return child.ExitCode; }
        }
        catch (Exception ex) { return Error("Не удалось запустить «Сектор 17» в DirectX 12. Попробуйте обычный Sector17.exe.\n\n" + ex.Message, unattended, 1); }
    }
}
