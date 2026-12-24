using System.Diagnostics;

namespace HXInstaller;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new InstallerForm());
    }
}

internal sealed class InstallerForm : Form
{
    private readonly TextBox destination = new() { Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HX Launcher") };
    private readonly ProgressBar progress = new() { Minimum = 0, Maximum = 100, Style = ProgressBarStyle.Continuous };
    private readonly Label status = new() { Text = "Ready when you are.", AutoSize = true, ForeColor = Color.FromArgb(160, 164, 184) };
    private readonly Button installButton = new() { Text = "INSTALL HX LAUNCHER" };
    private readonly string payload = Path.Combine(AppContext.BaseDirectory, "LauncherPayload");

    private static readonly Color Background = Color.FromArgb(10, 11, 17);
    private static readonly Color Surface = Color.FromArgb(20, 22, 32);
    private static readonly Color Purple = Color.FromArgb(143, 92, 255);

    public InstallerForm()
    {
        Text = "HX Launcher Setup";
        Size = new Size(720, 510);
        MinimumSize = Size;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Background;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9.5f);

        var shell = new Panel { Dock = DockStyle.Fill, Padding = new Padding(34), BackColor = Background };
        Controls.Add(shell);

        var brand = new Label { Text = "HX", Location = new Point(34, 28), Size = new Size(58, 54), BackColor = Purple, ForeColor = Color.White, Font = new Font("Segoe UI", 25, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter };
        var title = new Label { Text = "HX LAUNCHER", Location = new Point(110, 29), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 21, FontStyle.Bold) };
        var subtitle = new Label { Text = "INSTALLATION WIZARD  •  WINDOWS", Location = new Point(112, 64), AutoSize = true, ForeColor = Color.FromArgb(151, 155, 174), Font = new Font("Segoe UI", 8, FontStyle.Bold) };
        shell.Controls.AddRange(new Control[] { brand, title, subtitle });

        var card = new Panel { Location = new Point(34, 118), Size = new Size(620, 260), BackColor = Surface, BorderStyle = BorderStyle.FixedSingle };
        shell.Controls.Add(card);
        card.Controls.Add(new Label { Text = "Choose install location", Location = new Point(24, 23), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 12) });
        card.Controls.Add(new Label { Text = "HX Launcher files will be installed to this folder.", Location = new Point(24, 52), AutoSize = true, ForeColor = Color.FromArgb(151, 155, 174) });

        destination.Location = new Point(24, 96);
        destination.Size = new Size(430, 36);
        destination.BackColor = Color.FromArgb(29, 31, 44);
        destination.ForeColor = Color.White;
        destination.BorderStyle = BorderStyle.FixedSingle;
        var browse = MakeButton("BROWSE", 468, 94, 125, 39, false);
        browse.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog { SelectedPath = destination.Text };
            if (dialog.ShowDialog() == DialogResult.OK) destination.Text = dialog.SelectedPath;
        };
        card.Controls.Add(destination); card.Controls.Add(browse);

        progress.Location = new Point(24, 166);
        progress.Size = new Size(570, 12);
        card.Controls.Add(progress);
        status.Location = new Point(24, 195);
        card.Controls.Add(status);

        installButton.Location = new Point(34, 401);
        installButton.Size = new Size(620, 48);
        installButton.FlatStyle = FlatStyle.Flat;
        installButton.FlatAppearance.BorderSize = 0;
        installButton.BackColor = Purple;
        installButton.ForeColor = Color.White;
        installButton.Font = new Font("Segoe UI Semibold", 10);
        installButton.Cursor = Cursors.Hand;
        installButton.Click += async (_, _) => await Install();
        shell.Controls.Add(installButton);

        shell.Controls.Add(new Label { Text = "HX SYSTEMS  •  DESKTOP CLIENT", Location = new Point(36, 463), AutoSize = true, ForeColor = Color.FromArgb(100, 104, 123), Font = new Font("Segoe UI", 7.5f, FontStyle.Bold) });
    }

    private static Button MakeButton(string text, int x, int y, int w, int h, bool primary)
    {
        var b = new Button { Text = text, Location = new Point(x, y), Size = new Size(w, h), FlatStyle = FlatStyle.Flat, BackColor = primary ? Purple : Color.FromArgb(34, 36, 51), ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 8.5f), Cursor = Cursors.Hand };
        b.FlatAppearance.BorderColor = Color.FromArgb(65, 67, 88);
        return b;
    }

    private async Task Install()
    {
        var sourceExe = Path.Combine(payload, "HXLauncher.exe");
        if (!File.Exists(sourceExe))
        {
            MessageBox.Show("Launcher payload is missing. Build the HXLauncher project first, then run Build-Windows.ps1 to create the complete installer package.", "Missing launcher files", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        installButton.Enabled = false;
        try
        {
            var target = destination.Text.Trim();
            if (string.IsNullOrWhiteSpace(target)) throw new InvalidOperationException("Choose an installation folder.");
            Directory.CreateDirectory(target);
            var files = Directory.GetFiles(payload, "*", SearchOption.AllDirectories);
            for (int i = 0; i < files.Length; i++)
            {
                var relative = Path.GetRelativePath(payload, files[i]);
                var output = Path.Combine(target, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(output)!);
                File.Copy(files[i], output, true);
                progress.Value = (i + 1) * 100 / Math.Max(1, files.Length);
                status.Text = $"Installing files... {progress.Value}%";
                await Task.Delay(15);
            }

            var exe = Path.Combine(target, "HXLauncher.exe");
            var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            CreateShortcut(exe, Path.Combine(desktop, "HX Launcher.lnk"));
            var startMenu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "HX Launcher");
            Directory.CreateDirectory(startMenu);
            CreateShortcut(exe, Path.Combine(startMenu, "HX Launcher.lnk"));

            status.Text = "Installation completed successfully.";
            status.ForeColor = Color.FromArgb(108, 220, 166);
            if (MessageBox.Show("HX Launcher is installed. Would you like to open it now?", "HX Installer", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            status.Text = "Installation could not be completed.";
            MessageBox.Show(ex.Message, "Installation failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { installButton.Enabled = true; }
    }

    private static void CreateShortcut(string target, string shortcut)
    {
        Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null) return;
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic link = shell.CreateShortcut(shortcut);
        link.TargetPath = target;
        link.WorkingDirectory = Path.GetDirectoryName(target);
        link.Description = "HX Launcher";
        link.Save();
    }
}
