using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace HXLauncher;

internal static class UpdateService
{
    private const string ManifestUrl =
        "https://raw.githubusercontent.com/VEYRONSTUDIOS/HX-Launcher/main/updates/latest.json";

    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromMinutes(10)
    };

    private sealed class UpdateManifest
    {
        public string Version { get; set; } = "";
        public string DownloadUrl { get; set; } = "";
        public string Sha256 { get; set; } = "";
        public string ReleaseNotes { get; set; } = "";
    }

    public static async Task CheckAsync(Form owner)
    {
        try
        {
            using var response = await Client.GetAsync(ManifestUrl);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var manifest = JsonSerializer.Deserialize<UpdateManifest>(
                json,
                new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                });

            if (manifest == null ||
                !Version.TryParse(manifest.Version, out var latest) ||
                !Uri.TryCreate(manifest.DownloadUrl, UriKind.Absolute, out var uri) ||
                uri.Scheme != Uri.UriSchemeHttps ||
                !System.Text.RegularExpressions.Regex.IsMatch(
                    manifest.Sha256, "^[a-fA-F0-9]{64}$"))
                throw new InvalidDataException("The update manifest is invalid.");

            var current = Assembly.GetExecutingAssembly()
                .GetName().Version ?? new Version(1, 0, 0);

            if (latest <= current) return;

            string updater = Path.Combine(
                AppContext.BaseDirectory, "HXUpdater.exe");

            if (!File.Exists(updater))
            {
                MessageBox.Show(
                    "The HX Updater is missing. Please reinstall HX Launcher.",
                    "HX Launcher Update");
                return;
            }

            string notes = string.IsNullOrWhiteSpace(manifest.ReleaseNotes)
                ? "A newer version is available."
                : manifest.ReleaseNotes;

            if (MessageBox.Show(
                $"HX Launcher {manifest.Version} is available.\n\n" +
                notes + "\n\nWould you like to update now?",
                "HX Launcher Update",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information) != DialogResult.Yes)
                return;

            string zip = Path.Combine(
                Path.GetTempPath(),
                "HXLauncher_" + Guid.NewGuid().ToString("N") + ".zip");

            using var progressWindow = new UpdateProgressForm();
            progressWindow.Show(owner);
            progressWindow.Refresh();

            try
            {
                using var download = await Client.GetAsync(
                    uri, HttpCompletionOption.ResponseHeadersRead);

                download.EnsureSuccessStatusCode();

                long total = download.Content.Headers.ContentLength ?? -1;
                long received = 0;

                await using var input =
                    await download.Content.ReadAsStreamAsync();

                await using var output = new FileStream(
                    zip, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, 81920, true);

                byte[] buffer = new byte[81920];
                int read;

                while ((read = await input.ReadAsync(buffer)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read));
                    received += read;

                    if (total > 0)
                        progressWindow.SetProgress(
                            received * 100.0 / total,
                            $"Downloading update... {received / 1048576.0:F1} MB");
                    else
                        progressWindow.SetProgress(0,
                            $"Downloading update... {received / 1048576.0:F1} MB");
                }
            }
            catch
            {
                try { File.Delete(zip); } catch { }
                throw;
            }

            progressWindow.SetProgress(100, "Verifying update...");

            await using var package = File.OpenRead(zip);
            string actualHash = Convert.ToHexString(
                await SHA256.HashDataAsync(package));

            if (!actualHash.Equals(
                manifest.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(zip);
                throw new InvalidDataException(
                    "Update verification failed. The downloaded file did not match its SHA-256 hash.");
            }

            progressWindow.Close();

            var start = new ProcessStartInfo(updater)
            {
                UseShellExecute = false,
                CreateNoWindow = true
            };

            start.ArgumentList.Add(AppContext.BaseDirectory);
            start.ArgumentList.Add(zip);
            start.ArgumentList.Add(Environment.ProcessId.ToString());
            start.ArgumentList.Add(Application.ExecutablePath);

            Process.Start(start);
            Application.Exit();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                "Unable to check or install updates.\n\n" + ex.Message,
                "HX Launcher Update",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }
}

internal sealed class UpdateProgressForm : Form
{
    private readonly Label message = new();
    private readonly ProgressBar progress = new();

    public UpdateProgressForm()
    {
        Text = "Updating HX Launcher";
        Size = new Size(480, 165);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = Color.FromArgb(10, 15, 29);
        ForeColor = Color.White;

        message.SetBounds(24, 25, 410, 25);
        message.Text = "Preparing update...";
        message.ForeColor = Color.White;

        progress.SetBounds(24, 65, 410, 20);
        progress.Style = ProgressBarStyle.Continuous;

        Controls.Add(message);
        Controls.Add(progress);
    }

    public void SetProgress(double value, string text)
    {
        if (IsDisposed) return;

        message.Text = text;
        progress.Style = ProgressBarStyle.Continuous;
        progress.Value = Math.Clamp((int)value, 0, 100);
        Refresh();
    }
}
