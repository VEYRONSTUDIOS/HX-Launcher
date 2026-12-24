using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Net.Http;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace HXLauncher;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new LauncherForm());
    }
}

internal sealed class GameEntry
{
    public required string Name { get; init; }
    public required string AppId { get; init; }
    public required string InstallPath { get; init; }
}

internal sealed class LauncherForm : Form
{
    private const string FeaturedAppId = "4262460";
    private static readonly Color Bg = Color.FromArgb(5, 10, 22);
    private static readonly Color Sidebar = Color.FromArgb(7, 15, 31);
    private static readonly Color Panel = Color.FromArgb(10, 22, 42);
    private static readonly Color Panel2 = Color.FromArgb(13, 29, 54);
    private static readonly Color Border = Color.FromArgb(31, 61, 105);
    private static readonly Color Blue = Color.FromArgb(44, 132, 255);
    private static readonly Color Purple = Color.FromArgb(145, 72, 255);
    private static readonly Color Gold = Color.FromArgb(246, 190, 76);
    private static readonly Color Muted = Color.FromArgb(145, 163, 190);
    private readonly List<GameEntry> games = new();
    private readonly HttpClient http = new();
    private readonly Panel content = new();
    private readonly FlowLayoutPanel gameGrid = new();
    private readonly TextBox search = new();
    private readonly Label libraryCount = new();
    private readonly Label steamStatus = new();
    private readonly Label perfStatus = new();
    private readonly System.Windows.Forms.Timer refreshTimer = new() { Interval = 2500 };
    private string? steamExe;
    private string activePage = "Home / All";
    private string activeFilter = "All Games";
    private bool favoritesOnly;

    public LauncherForm()
    {
        Text = "HX Launcher";
        MinimumSize = new Size(1120, 720);
        Size = new Size(1540, 960);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Bg;
        ForeColor = Color.White;
        Font = new Font("Segoe UI", 9F);
        DoubleBuffered = true;

        var shell = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, BackColor = Bg, Margin = Padding.Empty };
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 226));
        shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        Controls.Add(shell);
        shell.Controls.Add(BuildSidebar(), 0, 0);

        var main = new Panel { Dock = DockStyle.Fill, BackColor = Bg, Padding = new Padding(22, 16, 22, 18) };
        shell.Controls.Add(main, 1, 0);
        content.Dock = DockStyle.Fill;
        content.BackColor = Bg;
        main.Controls.Add(content);
        var topBar = BuildTopBar();
        main.Controls.Add(topBar);
        topBar.BringToFront();

        Shown += async (_, _) =>
        {
            await UpdateService.CheckAsync(this);
            if (IsDisposed) return;
            DetectSteam();
            ScanSteamGames();
            ShowPage("Home / All");
            refreshTimer.Tick += (_, _) => UpdatePerformance();
            refreshTimer.Start();
        };
        FormClosed += (_, _) => { refreshTimer.Stop(); refreshTimer.Dispose(); http.Dispose(); };
    }

    private Control BuildTopBar()
    {
        var bar = new TableLayoutPanel { Dock = DockStyle.Top, Height = 62, ColumnCount = 4, BackColor = Bg, Padding = new Padding(0, 0, 0, 12) };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 48));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 58));
        search.Dock = DockStyle.Fill;
        search.Margin = new Padding(0, 0, 12, 0);
        search.Font = new Font("Segoe UI", 10);
        search.ForeColor = Color.White;
        search.BackColor = Panel;
        search.BorderStyle = BorderStyle.FixedSingle;
        search.PlaceholderText = "âŒ•   Search games, tools and more...";
        search.TextChanged += (_, _) => RenderGames();
        bar.Controls.Add(search, 0, 0);
        var premium = MakeButton("âœ¦  PREMIUM", true, Gold);
        premium.ForeColor = Color.FromArgb(27, 23, 12);
        premium.Margin = new Padding(0, 0, 10, 0);
        premium.Click += (_, _) => MessageBox.Show("HX Premium is not connected yet.", "HX Launcher");
        bar.Controls.Add(premium, 1, 0);
        var bell = MakeButton("â™§", false);
        bell.Margin = new Padding(0, 0, 8, 0);
        bell.Click += (_, _) => MessageBox.Show("You're all caught up.", "Notifications");
        bar.Controls.Add(bell, 2, 0);
        var profile = MakeButton("HX", false);
        profile.Click += (_, _) => ShowPage("Settings");
        bar.Controls.Add(profile, 3, 0);
        return bar;
    }

    private Control BuildSidebar()
    {
        var side = new Panel { Dock = DockStyle.Fill, BackColor = Sidebar, Padding = new Padding(16, 18, 14, 16) };
        var brand = new Panel { Dock = DockStyle.Top, Height = 96 };
        var mark = new Label { Text = "HX", Location = new Point(0, 2), Size = new Size(48, 46), ForeColor = Color.White, Font = new Font("Segoe UI", 22, FontStyle.Bold), TextAlign = ContentAlignment.MiddleCenter, BackColor = Color.FromArgb(33, 65, 123) };
        var name = new Label { Text = "HX LAUNCHER", Location = new Point(59, 5), Size = new Size(135, 24), ForeColor = Color.White, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold) };
        var sub = new Label { Text = "G A M I N G   H U B", Location = new Point(60, 30), Size = new Size(135, 20), ForeColor = Muted, Font = new Font("Segoe UI", 7, FontStyle.Bold) };
        brand.Controls.AddRange(new Control[] { mark, name, sub });
        side.Controls.Add(brand);

        AddNavGroup(side, "MAIN", new[] { ("âŒ‚", "Home / All"), ("â–£", "PS2 / Classic"), ("âŒ•", "Store") });
        AddNavGroup(side, "LIBRARY & PERSONAL", new[] { ("â˜†", "Favorites"), ("â–¤", "Library"), ("â†“", "Downloads") });
        AddNavGroup(side, "COMMUNITY / SOCIAL", new[] { ("â˜·", "Game Suggestions"), ("â—‰", "Join Server") });
        AddNavGroup(side, "UTILITIES", new[] { ("âœ¦", "Premium"), ("âŒ˜", "Controller Studio"), ("âš™", "Settings") });

        var account = new Panel { Dock = DockStyle.Bottom, Height = 62, BackColor = Panel, Padding = new Padding(10) };
        account.Controls.Add(new Label { Text = "HX", Location = new Point(8, 10), Size = new Size(34, 34), BackColor = Color.FromArgb(28, 50, 86), ForeColor = Color.White, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 11, FontStyle.Bold) });
        account.Controls.Add(new Label { Text = Environment.UserName, Location = new Point(51, 8), Size = new Size(125, 20), ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 9) });
        account.Controls.Add(new Label { Text = "LOCAL ACCOUNT", Location = new Point(51, 28), Size = new Size(125, 16), ForeColor = Gold, Font = new Font("Segoe UI", 7, FontStyle.Bold) });
        side.Controls.Add(account);
        return side;
    }

    private void AddNavGroup(Control parent, string title, (string Icon, string Name)[] items)
    {
        var group = new Panel { Dock = DockStyle.Top, Height = 35 + items.Length * 39, BackColor = Sidebar };
        var heading = new Label { Text = title, Dock = DockStyle.Top, Height = 29, ForeColor = Muted, Font = new Font("Segoe UI", 7.5f, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
        group.Controls.Add(heading);
        var stack = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = false, BackColor = Sidebar, Padding = Padding.Empty };
        foreach (var item in items)
        {
            var b = MakeNavButton(item.Icon, item.Name);
            b.Click += (_, _) =>
            {
                if (item.Name == "Favorites") favoritesOnly = true; else favoritesOnly = false;
                if (item.Name == "Store") { OpenUrl("https://store.steampowered.com/"); return; }
                if (item.Name == "Premium" || item.Name == "Join Server" || item.Name == "Game Suggestions" || item.Name == "Controller Studio" || item.Name == "Downloads" || item.Name == "PS2 / Classic")
                { MessageBox.Show($"{item.Name} is planned for a future HX Launcher update.", "HX Launcher"); return; }
                ShowPage(item.Name);
            };
            stack.Controls.Add(b);
        }
        group.Controls.Add(stack);
        parent.Controls.Add(group);
        group.BringToFront();
    }

    private Button MakeNavButton(string icon, string text)
    {
        var b = new Button { Text = $"  {icon}    {text}", Width = 190, Height = 35, TextAlign = ContentAlignment.MiddleLeft, FlatStyle = FlatStyle.Flat, BackColor = Sidebar, ForeColor = Color.FromArgb(203, 216, 236), Font = new Font("Segoe UI Semibold", 8.5f), Cursor = Cursors.Hand, Margin = new Padding(0, 1, 0, 2), Tag = text };
        b.FlatAppearance.BorderSize = 0;
        b.FlatAppearance.MouseOverBackColor = Panel2;
        return b;
    }

    private void ShowPage(string page)
    {
        activePage = page;
        content.SuspendLayout();
        content.Controls.Clear();
        if (page == "Settings") BuildSettings();
        else if (page == "Library" || page == "Favorites" || page == "Home / All") BuildLibraryPage(page);
        else BuildLibraryPage("Home / All");
        content.ResumeLayout(true);
    }

    private void BuildLibraryPage(string page)
    {
        var outer = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Bg };
        content.Controls.Add(outer);

        var hero = new Panel { Dock = DockStyle.Top, Height = 210, BackColor = Panel, Padding = new Padding(28) };
        hero.Paint += (_, e) =>
        {
            using var brush = new LinearGradientBrush(hero.ClientRectangle, Color.FromArgb(9, 28, 56), Color.FromArgb(39, 19, 75), 0f);
            e.Graphics.FillRectangle(brush, hero.ClientRectangle);
            using var pen = new Pen(Color.FromArgb(45, Blue), 1);
            e.Graphics.DrawRectangle(pen, 0, 0, hero.Width - 1, hero.Height - 1);
        };
        var tag = new Label { Text = "HX FEATURED", Location = new Point(28, 20), AutoSize = true, ForeColor = Gold, Font = new Font("Segoe UI", 8, FontStyle.Bold), BackColor = Color.Transparent };
        var headline = new Label { Text = "YOUR NEXT SESSION STARTS HERE", Location = new Point(26, 55), Size = new Size(650, 45), ForeColor = Color.White, Font = new Font("Segoe UI", 23, FontStyle.Bold), BackColor = Color.Transparent };
        var description = new Label { Text = "Your PC game library, organized in one place. Find a game and jump straight in.", Location = new Point(29, 108), Size = new Size(680, 28), ForeColor = Color.FromArgb(190, 207, 231), Font = new Font("Segoe UI", 9.5f), BackColor = Color.Transparent };
        var play = MakeButton("â†—  OPEN STEAM", true);
        play.Location = new Point(28, 151); play.Size = new Size(155, 38);
        play.Click += (_, _) => { if (steamExe != null) Process.Start(new ProcessStartInfo(steamExe) { UseShellExecute = true }); else OpenUrl("https://store.steampowered.com/about/"); };
        hero.Controls.AddRange(new Control[] { tag, headline, description, play });
        outer.Controls.Add(hero);

        var quick = new Panel { Dock = DockStyle.Top, Height = 96, BackColor = Bg, Padding = new Padding(0, 13, 0, 8) };
        var qTitle = new Label { Text = "QUICK FILTERS", Location = new Point(0, 8), Size = new Size(150, 18), ForeColor = Muted, Font = new Font("Segoe UI", 8, FontStyle.Bold) };
        quick.Controls.Add(qTitle);
        var filters = new[] { "All Games", "Installed" };
        int x = 0;
        foreach (var f in filters)
        {
            var b = MakeButton(f, activeFilter == f);
            b.Location = new Point(x, 34); b.Size = new Size(f == "Recently Added" ? 130 : 112, 34);
            b.Click += (_, _) => { activeFilter = f; ShowPage(activePage); };
            quick.Controls.Add(b); x += b.Width + 8;
        }
        var steam = new Label { Text = steamExe == null ? "STEAM NOT DETECTED" : "â— STEAM CONNECTED", Location = new Point(Math.Max(x + 8, 520), 42), AutoSize = true, ForeColor = steamExe == null ? Gold : Color.FromArgb(99, 224, 173), Font = new Font("Segoe UI", 8, FontStyle.Bold) };
        quick.Controls.Add(steam);
        outer.Controls.Add(quick);

        var section = new Panel { Dock = DockStyle.Top, Height = 44, BackColor = Bg };
        libraryCount.Text = $"{(favoritesOnly ? "FAVORITES" : "ALL GAMES")}   {games.Count} GAMES";
        libraryCount.Location = new Point(0, 8); libraryCount.AutoSize = true; libraryCount.ForeColor = Color.White; libraryCount.Font = new Font("Segoe UI", 13, FontStyle.Bold);
        section.Controls.Add(libraryCount);
        var refresh = MakeButton("â†»  RESCAN", false); refresh.Size = new Size(110, 30); refresh.Anchor = AnchorStyles.Top | AnchorStyles.Right; refresh.Location = new Point(Math.Max(200, outer.ClientSize.Width - 130), 4); refresh.Click += (_, _) => { ScanSteamGames(); ShowPage(activePage); };
        section.Controls.Add(refresh);
        outer.Controls.Add(section);

        gameGrid.Dock = DockStyle.Top;
        gameGrid.AutoSize = true;
        gameGrid.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        gameGrid.WrapContents = true;
        gameGrid.FlowDirection = FlowDirection.LeftToRight;
        gameGrid.BackColor = Bg;
        gameGrid.Padding = new Padding(0, 2, 0, 30);
        outer.Controls.Add(gameGrid);
        RenderGames();
    }

    private void RenderGames()
    {
        if (gameGrid.IsDisposed || !gameGrid.IsHandleCreated) return;
        gameGrid.SuspendLayout();
        gameGrid.Controls.Clear();
        IEnumerable<GameEntry> view = games;
        if (favoritesOnly) view = Enumerable.Empty<GameEntry>(); // Favorites are intentionally empty until the user can save them.
        if (activeFilter == "Installed") view = view.Where(g => Directory.Exists(g.InstallPath));
        if (!string.IsNullOrWhiteSpace(search.Text)) view = view.Where(g => g.Name.Contains(search.Text.Trim(), StringComparison.OrdinalIgnoreCase));
        var list = view.ToList();
        libraryCount.Text = $"{(favoritesOnly ? "FAVORITES" : "ALL GAMES")}   {list.Count} GAMES";
        foreach (var game in list) gameGrid.Controls.Add(BuildGameCard(game));
        if (list.Count == 0)
        {
            var empty = new Panel { Size = new Size(600, 130), BackColor = Panel, Margin = new Padding(2, 4, 12, 12) };
            empty.Controls.Add(new Label { Text = favoritesOnly ? "No favorites yet" : (steamExe == null ? "Steam wasn't detected" : "No games match this search"), Location = new Point(20, 25), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 14, FontStyle.Bold) });
            empty.Controls.Add(new Label { Text = favoritesOnly ? "Favorite games will appear here when favorites are enabled." : "Install games through Steam, then select RESCAN to refresh your library.", Location = new Point(21, 60), AutoSize = true, ForeColor = Muted });
            gameGrid.Controls.Add(empty);
        }
        gameGrid.ResumeLayout(true);
    }

    private Control BuildGameCard(GameEntry game)
    {
        var card = new Panel { Size = new Size(194, 208), BackColor = Panel, Margin = new Padding(0, 0, 12, 13), BorderStyle = BorderStyle.FixedSingle };
        var art = new PictureBox { Location = new Point(0, 0), Size = new Size(192, 112), BackColor = Color.FromArgb(19, 37, 69), SizeMode = PictureBoxSizeMode.StretchImage };
        art.Paint += (_, e) =>
        {
            using var brush = new LinearGradientBrush(art.ClientRectangle, Color.FromArgb(25, 65, 112), Color.FromArgb(64, 35, 107), 35f);
            e.Graphics.FillRectangle(brush, art.ClientRectangle);
            using var f = new Font("Segoe UI", 24, FontStyle.Bold);
            TextRenderer.DrawText(e.Graphics, game.Name.Length > 0 ? game.Name[..1].ToUpperInvariant() : "G", f, art.ClientRectangle, Color.FromArgb(130, 190, 225), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        };
        try { art.LoadAsync($"https://cdn.akamai.steamstatic.com/steam/apps/{game.AppId}/header.jpg"); } catch { }
        var title = new Label { Text = game.Name, Location = new Point(9, 119), Size = new Size(174, 30), ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 8.5f), AutoEllipsis = true };
        var category = new Label { Text = "STEAM LIBRARY", Location = new Point(10, 151), AutoSize = true, ForeColor = Muted, Font = new Font("Segoe UI", 7, FontStyle.Bold) };
        var launch = MakeButton("OPEN", true); launch.Location = new Point(9, 172); launch.Size = new Size(132, 27);
        launch.Click += (_, _) => LaunchGame(game);
        var more = MakeButton("Â·Â·Â·", false); more.Location = new Point(147, 172); more.Size = new Size(35, 27);
        more.Click += (_, _) => OpenUrl($"https://store.steampowered.com/app/{game.AppId}/");
        card.Controls.AddRange(new Control[] { art, title, category, launch, more });
        return card;
    }

    private void BuildSettings()
    {
        var title = new Label { Text = "Settings", Location = new Point(4, 8), AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI", 24, FontStyle.Bold) };
        content.Controls.Add(title);
        var card = new Panel { Location = new Point(4, 70), Size = new Size(720, 160), BackColor = Panel, Padding = new Padding(20) };
        card.Controls.Add(new Label { Text = "STEAM CONNECTION", Location = new Point(20, 18), AutoSize = true, ForeColor = Blue, Font = new Font("Segoe UI", 9, FontStyle.Bold) });
        steamStatus.Text = steamExe == null ? "Steam not detected" : steamExe;
        steamStatus.Location = new Point(20, 52); steamStatus.Size = new Size(650, 28); steamStatus.ForeColor = Color.White;
        card.Controls.Add(steamStatus);
        var scan = MakeButton("RESCAN STEAM LIBRARY", true); scan.Location = new Point(20, 94); scan.Size = new Size(190, 36); scan.Click += (_, _) => { DetectSteam(); ScanSteamGames(); steamStatus.Text = steamExe ?? "Steam not detected"; };
        card.Controls.Add(scan);
        content.Controls.Add(card);
        var about = new Label { Text = "HX Launcher â€¢ Windows desktop client\nGame discovery reads locally installed Steam library manifests. Games launch through the Steam client.", Location = new Point(8, 252), Size = new Size(760, 70), ForeColor = Muted };
        content.Controls.Add(about);
    }

    private Button MakeButton(string text, bool primary, Color? custom = null)
    {
        var color = custom ?? (primary ? Purple : Panel2);
        var b = new Button { Text = text, FlatStyle = FlatStyle.Flat, BackColor = color, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 8.2f), Cursor = Cursors.Hand, Height = 34 };
        b.FlatAppearance.BorderColor = primary ? color : Border;
        b.FlatAppearance.BorderSize = primary ? 0 : 1;
        b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(117, 73, 224) : Color.FromArgb(23, 46, 78);
        return b;
    }

    private void DetectSteam()
    {
        string? path = null;
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
            foreach (var key in new[] { @"Software\Valve\Steam", @"Software\WOW6432Node\Valve\Steam" })
            {
                using var k = hive.OpenSubKey(key);
                path ??= k?.GetValue("SteamPath") as string ?? k?.GetValue("InstallPath") as string;
            }
        if (!string.IsNullOrWhiteSpace(path))
        {
            var candidate = Path.Combine(path, "steam.exe");
            if (File.Exists(candidate)) steamExe = candidate;
        }
    }

    private void ScanSteamGames()
    {
        games.Clear();
        if (steamExe == null) return;
        var root = Path.GetDirectoryName(steamExe)!;
        var libraries = new List<string> { root };
        var vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf))
            foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\\\"path\\\"\\s+\\\"([^\\\"]+)\\\""))
                libraries.Add(m.Groups[1].Value.Replace("\\\\", "\\"));
        foreach (var lib in libraries.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var apps = Path.Combine(lib, "steamapps");
            if (!Directory.Exists(apps)) continue;
            foreach (var manifest in Directory.GetFiles(apps, "appmanifest_*.acf"))
            {
                try
                {
                    var data = File.ReadAllText(manifest);
                    var app = Regex.Match(data, "\\\"appid\\\"\\s+\\\"?(\\d+)\\\"?");
                    var name = Regex.Match(data, "\\\"name\\\"\\s+\\\"([^\\\"]+)\\\"");
                    var install = Regex.Match(data, "\\\"installdir\\\"\\s+\\\"([^\\\"]+)\\\"");
                    if (!app.Success || !name.Success || !install.Success) continue;
                    var folder = Path.Combine(apps, "common", install.Groups[1].Value);
                    games.Add(new GameEntry { AppId = app.Groups[1].Value, Name = name.Groups[1].Value, InstallPath = folder });
                }
                catch { }
            }
        }
        games.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
    }

    private void LaunchGame(GameEntry game)
    {
        if (steamExe == null) { MessageBox.Show("Steam was not detected. Install or open Steam, then rescan your library.", "HX Launcher"); return; }
        try { Process.Start(new ProcessStartInfo(steamExe, $"-applaunch {game.AppId}") { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Unable to launch game"); }
    }

    private void UpdatePerformance()
    {
        try
        {
            var running = Process.GetProcesses().Where(p => !p.HasExited).Select(p => p.ProcessName).ToList();
            var gameRunning = games.FirstOrDefault(g => running.Any(p => p.Equals(Path.GetFileName(g.InstallPath), StringComparison.OrdinalIgnoreCase)));
            if (perfStatus.IsHandleCreated) perfStatus.Text = gameRunning == null ? "No tracked game running" : $"Running: {gameRunning.Name}";
        }
        catch { }
    }

    private static void OpenUrl(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "HX Launcher"); }
    }
}

