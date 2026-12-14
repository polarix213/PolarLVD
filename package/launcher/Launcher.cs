// PolarLVD Launcher: finds your game folder, shows its version, sets the NVIDIA shader heap once and starts
// bin\PolarLVD.exe with the PolarLVD settings. Saves, cache, logs and save backups stay in this folder.
// Build (no install needed, .NET Framework 4 ships with Windows):
//   C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /out:"PolarLVD Launcher.exe" /win32icon:polarlvd.ico Launcher.cs
// GPL-3.0-or-later, https://github.com/polarix213/PolarLVD
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new LauncherForm());
    }
}

class LauncherForm : Form
{
    const string Build = "op10";
    const string GameExe = "game_scarlett_master.exe";
    static readonly string[] TestedVersions = { "1.0.2.1" };

    readonly string root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
    string Bin { get { return Path.Combine(root, "bin"); } }
    string Engine { get { return Path.Combine(Bin, "PolarLVD.exe"); } }
    string IniPath { get { return Path.Combine(root, "launcher.ini"); } }

    readonly Color bg = Color.FromArgb(24, 26, 30), panel = Color.FromArgb(34, 37, 43), fg = Color.FromArgb(225, 228, 232),
        dim = Color.FromArgb(140, 146, 156), good = Color.FromArgb(96, 196, 120), warn = Color.FromArgb(230, 180, 80),
        bad = Color.FromArgb(225, 95, 95), accent = Color.FromArgb(70, 130, 220);

    TextBox gameBox; Label versionLabel, statusLabel, gpuLabel; ComboBox modeBox; Button playBtn, browseBtn;
    Dictionary<string, string> ini = new Dictionary<string, string>();
    string gameDir;
    string gpuName = ""; long vramMb; bool nvidia;
    readonly bool autoPlay = Array.IndexOf(Environment.GetCommandLineArgs(), "--play") > 0;

    public LauncherForm()
    {
        Text = "PolarLVD";
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        ClientSize = new Size(560, 400); StartPosition = FormStartPosition.CenterScreen;
        BackColor = bg; ForeColor = fg; Font = new Font("Segoe UI", 9.5f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        Controls.Add(MakeLabel("PolarLVD", 24, 18, new Font("Segoe UI Semibold", 26f), fg));
        Controls.Add(MakeLabel(Build + "  -  GTA VI for Windows", 28, 66, Font, dim));

        Controls.Add(MakeLabel("Game folder", 28, 108, Font, dim));
        gameBox = new TextBox { Left = 28, Top = 130, Width = 400, ReadOnly = true, BackColor = panel, ForeColor = fg, BorderStyle = BorderStyle.FixedSingle };
        Controls.Add(gameBox);
        browseBtn = MakeButton("Browse...", 438, 128, 94, 28, panel);
        browseBtn.Click += delegate { Browse(); };
        Controls.Add(browseBtn);
        versionLabel = MakeLabel("Looking for your game...", 28, 162, Font, dim);
        Controls.Add(versionLabel);

        Controls.Add(MakeLabel("Mode", 28, 200, Font, dim));
        modeBox = new ComboBox { Left = 28, Top = 222, Width = 504, DropDownStyle = ComboBoxStyle.DropDownList, BackColor = panel, ForeColor = fg, FlatStyle = FlatStyle.Flat };
        modeBox.Items.Add("Standard (any card)");
        modeBox.Items.Add("60 FPS - DLSS frame generation (RTX 40 / 50)");
        Controls.Add(modeBox);
        gpuLabel = MakeLabel("", 28, 252, Font, dim);
        Controls.Add(gpuLabel);

        playBtn = MakeButton("PLAY", 28, 290, 504, 50, accent);
        playBtn.Font = new Font("Segoe UI Semibold", 15f);
        playBtn.Click += delegate { Play(); };
        Controls.Add(playBtn);

        statusLabel = MakeLabel("", 28, 348, Font, dim);
        Controls.Add(statusLabel);
        var saves = MakeLink("Saves", 400, 374); saves.Click += delegate { OpenFolder("backups"); };
        var logs = MakeLink("Logs", 460, 374); logs.Click += delegate { OpenFolder("logs"); };
        var sc = MakeLink("Desktop icon", 28, 374); sc.Click += delegate { CreateShortcut(); };
        Controls.Add(sc);
        var nv = MakeLink("NVIDIA fix", 495, 330); nv.Click += delegate { NvidiaFix(true); };
        nv.Visible = false; nv.Tag = "nv";
        Controls.Add(saves); Controls.Add(logs); Controls.Add(nv);

        LoadIni();
        DetectGpu();
        nv.Visible = nvidia; nv.Top = 374; nv.Left = 130;
        string m; int mode = 0;
        if (ini.TryGetValue("mode", out m)) int.TryParse(m, out mode);
        else if (Regex.IsMatch(gpuName, @"RTX\s*(40|50)\d\d")) mode = 1;
        modeBox.SelectedIndex = Math.Max(0, Math.Min(1, mode));
        gpuLabel.Text = gpuName.Length > 0 ? string.Format("{0}, {1} GB", gpuName, Math.Round(vramMb / 1024.0)) : "Graphics card not detected";

        if (!File.Exists(Engine)) { SetStatus("bin\\PolarLVD.exe is missing: unzip the whole PolarLVD folder again.", bad); playBtn.Enabled = false; }
        Shown += delegate { CheckSourceMarker(); FindGame(); };
    }

    // The engine refuses to write caches inside a source checkout (a folder holding ".larp-root"). That happens
    // when the source code zip was unzipped into the same folder as this package: offer to remove the marker.
    void CheckSourceMarker()
    {
        for (var d = new DirectoryInfo(root); d != null; d = d.Parent)
        {
            var marker = Path.Combine(d.FullName, ".larp-root");
            if (!File.Exists(marker)) continue;
            var r = MessageBox.Show(this,
                "This PolarLVD folder is inside a copy of the source code (found " + marker + ").\n\n"
                + "The game refuses to start there (\"inside the larp source tree\"). This happens when the \"Source code\" zip "
                + "was unzipped into the same folder as the FULL package.\n\nDelete the .larp-root marker file now? "
                + "(Or click No and move the PolarLVD folder somewhere else, e.g. C:\\Games\\PolarLVD.)",
                "PolarLVD", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (r == DialogResult.Yes)
            {
                try { File.Delete(marker); SetStatus("Source marker removed: you can press PLAY.", good); }
                catch (Exception ex) { SetStatus("Could not delete " + marker + ": " + ex.Message, bad); }
            }
            else SetStatus("Move the PolarLVD folder out of the source code folder, then start the launcher again.", warn);
            return;
        }
    }

    Label MakeLabel(string text, int x, int y, Font f, Color c)
    { return new Label { Text = text, Left = x, Top = y, AutoSize = true, Font = f, ForeColor = c, BackColor = Color.Transparent }; }

    Button MakeButton(string text, int x, int y, int w, int h, Color c)
    {
        var b = new Button { Text = text, Left = x, Top = y, Width = w, Height = h, FlatStyle = FlatStyle.Flat, BackColor = c, ForeColor = fg, Cursor = Cursors.Hand };
        b.FlatAppearance.BorderSize = 0; return b;
    }

    Label MakeLink(string text, int x, int y)
    { return new Label { Text = text, Left = x, Top = y, AutoSize = true, ForeColor = accent, Cursor = Cursors.Hand, BackColor = Color.Transparent }; }

    void SetStatus(string text, Color c) { statusLabel.Text = text; statusLabel.ForeColor = c; }

    // ---------- settings ----------
    void LoadIni()
    {
        try
        {
            if (!File.Exists(IniPath)) return;
            foreach (var line in File.ReadAllLines(IniPath))
            {
                int i = line.IndexOf('=');
                if (i > 0) ini[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
            }
        }
        catch { }
    }

    void SaveIni()
    {
        try
        {
            var sb = new StringBuilder();
            foreach (var kv in ini) sb.AppendLine(kv.Key + "=" + kv.Value);
            File.WriteAllText(IniPath, sb.ToString());
        }
        catch { }
    }

    // ---------- graphics card ----------
    void DetectGpu()
    {
        try
        {
            using (var cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
            {
                if (cls == null) return;
                foreach (var sub in cls.GetSubKeyNames())
                {
                    if (!Regex.IsMatch(sub, @"^\d{4}$")) continue;
                    using (var k = cls.OpenSubKey(sub))
                    {
                        if (k == null) continue;
                        var name = k.GetValue("DriverDesc") as string ?? "";
                        long mb = 0;
                        var v = k.GetValue("HardwareInformation.qwMemorySize");
                        if (v is long) mb = (long)v / (1024 * 1024);
                        else if (v is byte[] && ((byte[])v).Length >= 8) mb = BitConverter.ToInt64((byte[])v, 0) / (1024 * 1024);
                        if (mb > vramMb) { vramMb = mb; gpuName = name; }
                    }
                }
            }
        }
        catch { }
        nvidia = gpuName.IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    // ---------- game folder ----------
    void FindGame()
    {
        string saved;
        if (ini.TryGetValue("game", out saved) && File.Exists(Path.Combine(saved, GameExe))) { UseGame(saved); return; }
        var txt = Path.Combine(root, "game-dir.txt");
        if (File.Exists(txt))
        {
            var d = File.ReadAllText(txt).Trim();
            if (File.Exists(Path.Combine(d, GameExe))) { UseGame(d); return; }
        }
        versionLabel.Text = "Searching your drives for the game...";
        browseBtn.Enabled = true;
        var t = new Thread(delegate ()
        {
            string found = SearchGame();
            BeginInvoke((MethodInvoker)delegate
            {
                if (found != null) UseGame(found);
                else { versionLabel.Text = "Game not found automatically: click Browse and pick the folder with " + GameExe + "."; versionLabel.ForeColor = warn; }
            });
        });
        t.IsBackground = true; t.Start();
    }

    static string SearchGame()
    {
        var starts = new List<string>();
        var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        starts.Add(Path.Combine(user, "Downloads")); starts.Add(Path.Combine(user, "Desktop")); starts.Add(Path.Combine(user, "Documents"));
        starts.Add(user);
        foreach (var drive in DriveInfo.GetDrives())
        {
            try { if (drive.DriveType == DriveType.Fixed && drive.IsReady) starts.Add(drive.RootDirectory.FullName); } catch { }
        }
        var deadline = DateTime.UtcNow.AddSeconds(20);
        foreach (var s in starts)
        {
            var r = Search(s, 0, 3, deadline);
            if (r != null) return r;
        }
        return null;
    }

    static string Search(string dir, int depth, int max, DateTime deadline)
    {
        if (DateTime.UtcNow > deadline) return null;
        try
        {
            if (File.Exists(Path.Combine(dir, GameExe))) return dir;
            if (depth >= max) return null;
            foreach (var sub in Directory.GetDirectories(dir))
            {
                var n = Path.GetFileName(sub);
                if (n.StartsWith("$") || n.StartsWith(".") || n.Equals("Windows", StringComparison.OrdinalIgnoreCase)
                    || n.Equals("ProgramData", StringComparison.OrdinalIgnoreCase) || n.Equals("AppData", StringComparison.OrdinalIgnoreCase)) continue;
                var r = Search(sub, depth + 1, max, deadline);
                if (r != null) return r;
            }
        }
        catch { }
        return null;
    }

    void Browse()
    {
        using (var dlg = new FolderBrowserDialog { Description = "Pick your unpacked game folder (it contains " + GameExe + ")", ShowNewFolderButton = false })
        {
            if (gameDir != null) dlg.SelectedPath = gameDir;
            while (dlg.ShowDialog(this) == DialogResult.OK)
            {
                if (File.Exists(Path.Combine(dlg.SelectedPath, GameExe))) { UseGame(dlg.SelectedPath); return; }
                MessageBox.Show(this, GameExe + " is not in this folder. Pick the folder that contains it.", "PolarLVD", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }

    void UseGame(string dir)
    {
        gameDir = dir; gameBox.Text = dir;
        ini["game"] = dir; SaveIni();
        string name, version;
        ReadGameInfo(dir, out name, out version);
        if (version == null) { versionLabel.Text = "Game found (version unknown)."; versionLabel.ForeColor = warn; }
        else if (Array.IndexOf(TestedVersions, version) >= 0) { versionLabel.Text = name + " " + version + "  -  supported"; versionLabel.ForeColor = good; }
        else { versionLabel.Text = name + " " + version + "  -  not tested with PolarLVD (tested: " + string.Join(", ", TestedVersions) + ")"; versionLabel.ForeColor = warn; }
        if (autoPlay) { BeginInvoke((MethodInvoker)delegate { Play(); }); return; }
        if (!ini.ContainsKey("shortcut"))
        {
            ini["shortcut"] = "asked"; SaveIni();
            if (MessageBox.Show(this, "Put a \"GTA VI - PolarLVD\" icon on your desktop?\nDouble-click it to start the game directly.", "PolarLVD",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) CreateShortcut();
        }
    }

    // Desktop icon that starts the game directly (launcher --play), with the game's own icon from your game folder.
    void CreateShortcut()
    {
        try
        {
            var lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "GTA VI - PolarLVD.lnk");
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            object sc = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnk });
            var t = sc.GetType();
            t.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { Application.ExecutablePath });
            t.InvokeMember("Arguments", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { "--play" });
            t.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { root });
            var gameIcon = gameDir != null ? Path.Combine(gameDir, GameExe) : null;
            var icon = gameIcon != null && File.Exists(gameIcon) ? gameIcon + ",0" : Application.ExecutablePath + ",0";
            t.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { icon });
            t.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, sc, new object[] { "GTA VI with PolarLVD" });
            t.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, sc, null);
            ini["shortcut"] = "1"; SaveIni();
            SetStatus("Desktop icon \"GTA VI - PolarLVD\" created.", good);
        }
        catch (Exception ex) { SetStatus("Could not create the desktop icon: " + ex.Message, warn); }
    }

    static void ReadGameInfo(string dir, out string name, out string version)
    {
        name = "Game"; version = null;
        foreach (var f in new[] { "MicrosoftGame.config", "appxmanifest.xml" })
        {
            var p = Path.Combine(dir, f);
            if (!File.Exists(p)) continue;
            try
            {
                var x = File.ReadAllText(p);
                var m = Regex.Match(x, @"<Identity\b[^>]*\bVersion=""([^""]+)""");
                if (m.Success) version = m.Groups[1].Value;
                var n = Regex.Match(x, @"DefaultDisplayName=""([^""]+)""");
                if (n.Success) name = n.Groups[1].Value;
                if (version != null) return;
            }
            catch { }
        }
    }

    // ---------- NVIDIA shader heap ----------
    bool NvidiaFix(bool asked)
    {
        if (!nvidia) return true;
        int mb = vramMb >= 11000 ? 2048 : 1024;
        if (!asked)
        {
            var r = MessageBox.Show(this,
                "First start on this PC: PolarLVD raises the NVIDIA shader heap to " + mb + " MB.\n\nWithout it the game can crash right after loading (0x887A0005).\nWindows will ask for administrator rights.",
                "PolarLVD", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
            if (r != DialogResult.OK) return false;
        }
        string output;
        int code = RunNvProfile("--mb " + mb + " --exe PolarLVD.exe", out output);
        if (code != 0 && output.IndexOf("already belongs to existing NVIDIA profile", StringComparison.OrdinalIgnoreCase) >= 0)
            code = RunNvProfile("--mb " + mb + " --exe PolarLVD.exe --allow-existing-profile", out output);   // larp.exe/PolarLVD.exe already in another profile (LarpCity, Profile Inspector)
        if (code == int.MinValue) { SetStatus("NVIDIA fix skipped (administrator rights refused).", warn); return false; }
        if (code != 0)
        {
            SetStatus("NVIDIA fix failed (code " + code + "). Details: logs\\nv-profile.log", warn);
            MessageBox.Show(this, "The NVIDIA fix failed (code " + code + "):\n\n" + Tail(output, 12) + "\n\n(Ctrl+C copies this message.)", "PolarLVD", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        ini["nvheap"] = mb.ToString(); SaveIni();
        SetStatus("NVIDIA shader heap set to " + mb + " MB.", good);
        return true;
    }

    // Runs bin\PolarLVD.exe nv-profile <args> as administrator; its output goes to logs\nv-profile.log.
    // Returns the exit code, or int.MinValue when the admin prompt was refused.
    int RunNvProfile(string args, out string output)
    {
        output = "";
        var log = Path.Combine(Dir("logs"), "nv-profile.log");
        try { File.Delete(log); } catch { }
        try
        {
            var cmd = "/c \"\"" + Engine + "\" nv-profile " + args + " > \"" + log + "\" 2>&1\"";
            var psi = new ProcessStartInfo("cmd.exe", cmd) { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden, WorkingDirectory = Bin };
            int code;
            using (var p = Process.Start(psi)) { p.WaitForExit(); code = p.ExitCode; }
            try { output = File.ReadAllText(log); } catch { }
            return code;
        }
        catch (System.ComponentModel.Win32Exception) { return int.MinValue; }
    }

    static string Tail(string text, int lines)
    {
        var all = (text ?? "").Replace("\r", "").Split('\n');
        var keep = new List<string>();
        for (int i = all.Length - 1; i >= 0 && keep.Count < lines; i--) if (all[i].Trim().Length > 0) keep.Insert(0, all[i].TrimEnd());
        return keep.Count > 0 ? string.Join("\n", keep.ToArray()) : "(no output)";
    }

    static string ReadShared(string path)
    {
        try { using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var r = new StreamReader(fs)) return r.ReadToEnd(); }
        catch { return ""; }
    }

    // ---------- play ----------
    void Play()
    {
        if (gameDir == null || !File.Exists(Path.Combine(gameDir, GameExe))) { SetStatus("Pick your game folder first (Browse).", bad); return; }
        if (Process.GetProcessesByName("PolarLVD").Length > 0) { SetStatus("PolarLVD is already running.", warn); return; }
        bool fg = modeBox.SelectedIndex == 1;
        ini["mode"] = modeBox.SelectedIndex.ToString(); SaveIni();
        if (nvidia && !ini.ContainsKey("nvheap") && !NvidiaFix(false))
        {
            if (MessageBox.Show(this, "Play without the NVIDIA fix? The game may crash after loading.", "PolarLVD", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        }

        string data = Dir("data"), cache = Dir("cache"), logs = Dir("logs"); Dir("backups");
        BackupSaves("-start");

        var game = Path.Combine(gameDir, GameExe);
        string console = fg ? "series-x" : (vramMb >= 11000 ? "series-x" : "series-s");
        var args = "run \"" + game + "\" --console " + console + (fg ? " --stream-budget 2800" : "") + " --execute";
        var psi = new ProcessStartInfo(Engine, args)
        {
            UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Bin,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        var env = psi.EnvironmentVariables;
        env["LARP_DATA_DIR"] = data;
        env["LARP_CACHE_DIR"] = cache;
        env["LARP_SHADER_REPLACE"] = Path.Combine(Bin, "shader-replace");
        env["LARP_DISPLAY_MODE"] = "borderless";
        env["LARP_PRELOAD_THREADS"] = "high";
        env["LARP_PERF_OVERLAY"] = "1";
        env["LARP_PIPELINE_WAIT_MS"] = "8";
        env["LARP_PIPELINE_SKIP_UNTIL_MADE"] = "1";   // anti-freeze
        env["LARP_OPT_COPY_BATCH"] = "0";
        env["LARP_RESOLUTION"] = "1080p";
        if (nvidia) { env["LARP_UPSCALER"] = "dlss"; env["LARP_DLSS_PRESET"] = "K"; env["LARP_UPSCALER_SCALE"] = "balanced"; env["LARP_SHARPENING"] = "0.4"; }
        else { env["LARP_UPSCALER"] = "fsr"; env["LARP_UPSCALER_SCALE"] = "0.77"; env["LARP_SHARPENING"] = "0.5"; }
        if (fg) { env["LARP_FRAME_GENERATION"] = "2x"; env["LARP_FRAME_GENERATOR"] = "dlss"; env["LARP_FRAME_RATE"] = "30"; }

        var logPath = Path.Combine(logs, "polarlvd-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log");
        StreamWriter log;
        try { log = new StreamWriter(logPath, false, new UTF8Encoding(false)) { AutoFlush = true }; }
        catch { log = StreamWriter.Null; }
        var gate = new object();
        DataReceivedEventHandler write = delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) lock (gate) { try { log.WriteLine(e.Data); } catch { } } };

        Process proc;
        try
        {
            proc = new Process { StartInfo = psi, EnableRaisingEvents = true };
            proc.OutputDataReceived += write; proc.ErrorDataReceived += write;
            proc.Start();
            proc.BeginOutputReadLine(); proc.BeginErrorReadLine();
        }
        catch (Exception ex) { log.Dispose(); SetStatus("Could not start the game: " + ex.Message, bad); return; }

        playBtn.Enabled = false; playBtn.Text = "PLAYING...";
        SetStatus("Game running. Your saves are backed up when it closes.", dim);
        WindowState = FormWindowState.Minimized;
        proc.Exited += delegate
        {
            int code = 0; try { code = proc.ExitCode; } catch { }
            Thread.Sleep(500);
            lock (gate) { try { log.Dispose(); } catch { } }
            BeginInvoke((MethodInvoker)delegate
            {
                BackupSaves("-exit");
                playBtn.Enabled = true; playBtn.Text = "PLAY";
                WindowState = FormWindowState.Normal; Activate();
                if (code == 0) SetStatus("Game closed. Saves backed up.", good);
                else
                {
                    SetStatus("Game stopped (code " + code + "). Saves backed up. Log: logs folder.", warn);
                    MessageBox.Show(this, "The game stopped (code " + code + "). Last lines of the log:\n\n" + Tail(ReadShared(logPath), 15)
                        + "\n\nFull log: " + logPath + "\n(Ctrl+C copies this message.)", "PolarLVD", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            });
        };
    }

    string Dir(string name) { var d = Path.Combine(root, name); Directory.CreateDirectory(d); return d; }

    // Copies every title's saves folder to backups\<title>-<date><tag>; keeps the 20 newest copies.
    void BackupSaves(string tag)
    {
        try
        {
            var data = Path.Combine(root, "data"); var backups = Dir("backups");
            if (!Directory.Exists(data)) return;
            foreach (var title in Directory.GetDirectories(data))
            {
                var saves = Path.Combine(title, "saves");
                if (!Directory.Exists(saves)) continue;
                CopyDir(saves, Path.Combine(backups, Path.GetFileName(title) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + tag));
            }
            var all = new List<DirectoryInfo>(new DirectoryInfo(backups).GetDirectories());
            all.Sort(delegate (DirectoryInfo a, DirectoryInfo b) { return b.CreationTimeUtc.CompareTo(a.CreationTimeUtc); });
            for (int i = 20; i < all.Count; i++) { try { all[i].Delete(true); } catch { } }
        }
        catch { }
    }

    static void CopyDir(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
        foreach (var d in Directory.GetDirectories(from)) CopyDir(d, Path.Combine(to, Path.GetFileName(d)));
    }

    void OpenFolder(string name)
    {
        try { Process.Start("explorer.exe", "\"" + Dir(name) + "\""); } catch { }
    }
}
