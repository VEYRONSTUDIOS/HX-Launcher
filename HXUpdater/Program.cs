using System.Diagnostics;
using System.IO.Compression;

namespace HXUpdater;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            if (args.Length != 4)
                throw new ArgumentException("Invalid updater arguments.");

            string install = Path.GetFullPath(args[0]);
            string zip = Path.GetFullPath(args[1]);
            int parentPid = int.Parse(args[2]);
            string launcher = Path.GetFullPath(args[3]);

            if (!File.Exists(zip))
                throw new FileNotFoundException("Update package not found.", zip);

            try
            {
                using var parent = Process.GetProcessById(parentPid);
                if (!parent.WaitForExit(120000))
                    throw new TimeoutException("Launcher did not close.");
            }
            catch (ArgumentException)
            {
                // Launcher has already exited.
            }

            string stage = Path.Combine(
                Path.GetTempPath(),
                "HXLauncherUpdate_" + Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(stage);

            try
            {
                ZipFile.ExtractToDirectory(zip, stage);

                foreach (string file in Directory.GetFiles(
                    stage, "*", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(stage, file);

                    // The updater cannot overwrite its own running executable.
                    if (string.Equals(relative, "HXUpdater.exe",
                        StringComparison.OrdinalIgnoreCase))
                        continue;

                    string destination = Path.GetFullPath(
                        Path.Combine(install, relative));

                    if (!destination.StartsWith(
                        install.TrimEnd(Path.DirectorySeparatorChar)
                        + Path.DirectorySeparatorChar,
                        StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Invalid update file path.");

                    Directory.CreateDirectory(
                        Path.GetDirectoryName(destination)!);

                    File.Copy(file, destination, true);
                }

                if (!File.Exists(launcher))
                    throw new FileNotFoundException("Launcher executable missing.");

                Process.Start(new ProcessStartInfo(launcher)
                {
                    UseShellExecute = true,
                    WorkingDirectory = install
                });
            }
            finally
            {
                try { Directory.Delete(stage, true); } catch { }
                try { File.Delete(zip); } catch { }
            }

            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "HX Launcher could not complete the update.\n\n" + ex.Message,
                "HX Updater",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);

            return 1;
        }
    }
}
