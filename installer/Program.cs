using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace QuickTranslateAISetup;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var isUninstall = args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase));
        var isSilent = args.Any(a =>
            a.Equals("--silent", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("/S", StringComparison.OrdinalIgnoreCase) ||
            a.Equals("/SILENT", StringComparison.OrdinalIgnoreCase));

        if (isUninstall)
        {
            RunUninstall(isSilent);
            return;
        }

        if (isSilent)
        {
            RunSilentInstall();
            return;
        }

        ApplicationConfiguration.Initialize();
        Application.Run(new SetupForm());
    }

    internal static void RegisterUninstallEntry(string installDir, string targetExe, string setupCopy)
    {
        var ver = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "2.9.0";
        var sizeKb = File.Exists(targetExe) ? (int)Math.Max(1, new FileInfo(targetExe).Length / 1024) : 0;

        using var uninstKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\QuickTranslateAI");
        uninstKey.SetValue("DisplayName", "NativKey (QuickTranslate AI)");
        uninstKey.SetValue("DisplayVersion", ver);
        uninstKey.SetValue("Publisher", "sofyanol");
        uninstKey.SetValue("DisplayIcon", $"{targetExe},0");
        uninstKey.SetValue("InstallLocation", installDir);
        uninstKey.SetValue("URLInfoAbout", "https://github.com/sofyanol/NativKey");
        if (sizeKb > 0)
        {
            uninstKey.SetValue("EstimatedSize", sizeKb, RegistryValueKind.DWord);
        }
        uninstKey.SetValue("UninstallString", $"\"{setupCopy}\" --uninstall");
        uninstKey.SetValue("QuietUninstallString", $"\"{setupCopy}\" --uninstall --silent");
        uninstKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
        uninstKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
    }

    private static void RunSilentInstall()
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("QuickTranslateAI"))
            {
                try { p.Kill(); p.WaitForExit(3000); } catch { }
            }

            var installDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                "QuickTranslateAI");
            Directory.CreateDirectory(installDir);

            var targetExe = Path.Combine(installDir, "QuickTranslateAI.exe");
            var setupCopy = Path.Combine(installDir, "QuickTranslateAI-Setup.exe");

            using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("QuickTranslateAI.exe")
                ?? throw new InvalidOperationException("Embedded QuickTranslateAI.exe not found.");

            // Retry briefly in case Windows still holds a lock on the exiting process executable.
            for (var attempt = 0; attempt < 8; attempt++)
            {
                try
                {
                    stream.Position = 0;
                    using var fs = File.Create(targetExe);
                    stream.CopyTo(fs);
                    break;
                }
                catch (IOException) when (attempt < 7)
                {
                    Thread.Sleep(350);
                }
            }

            var currentExe = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(currentExe) && !currentExe.Equals(setupCopy, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Copy(currentExe, setupCopy, overwrite: true); } catch { }
            }

            try
            {
                RegisterUninstallEntry(installDir, targetExe, setupCopy);
            }
            catch { }

            Process.Start(new ProcessStartInfo(targetExe)
            {
                WorkingDirectory = installDir,
                UseShellExecute = true
            });
        }
        catch
        {
            // Silent update should never crash with an unhandled dialog.
        }
    }

    private static void RunUninstall(bool silent)
    {
        try
        {
            foreach (var p in Process.GetProcessesByName("QuickTranslateAI"))
            {
                p.Kill();
                p.WaitForExit(2000);
            }
        }
        catch { }

        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            runKey?.DeleteValue("QuickTranslateAI", false);
        }
        catch { }

        try
        {
            using var uninstKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall", true);
            uninstKey?.DeleteSubKeyTree("QuickTranslateAI", false);
        }
        catch { }

        var desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "QuickTranslate AI.lnk");
        var startLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "QuickTranslate AI.lnk");
        try { if (File.Exists(desktopLnk)) File.Delete(desktopLnk); } catch { }
        try { if (File.Exists(startLnk)) File.Delete(startLnk); } catch { }

        var installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "QuickTranslateAI");
        if (!silent)
        {
            MessageBox.Show(
                $"QuickTranslate AI has been uninstalled.\n\nIf any files remain in:\n{installDir}\nyou can delete that folder safely.",
                "QuickTranslate AI Uninstaller",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }
    }
}

internal sealed class SetupForm : Form
{
    private static readonly Color BgDark = Color.FromArgb(20, 21, 25);
    private static readonly Color CardBg = Color.FromArgb(30, 32, 38);
    private static readonly Color BorderColor = Color.FromArgb(48, 51, 61);
    private static readonly Color CoralAccent = Color.FromArgb(224, 122, 95);
    private static readonly Color CoralHover = Color.FromArgb(240, 140, 112);
    private static readonly Color TextPrimary = Color.FromArgb(241, 243, 247);
    private static readonly Color TextMuted = Color.FromArgb(156, 163, 175);

    private readonly CheckBox _desktopCheck;
    private readonly CheckBox _startMenuCheck;
    private readonly CheckBox _startupCheck;
    private readonly CheckBox _launchCheck;
    private readonly ProgressBar _progressBar;
    private readonly Label _statusLabel;
    private readonly Button _installBtn;
    private readonly Button _cancelBtn;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint hwnd, int attr, ref int attrValue, int attrSize);

    public SetupForm()
    {
        Text = "QuickTranslate AI — Setup";
        ClientSize = new Size(480, 390);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        BackColor = BgDark;
        ForeColor = TextPrimary;
        Font = new Font("Segoe UI", 9.5F);

        var header = new Panel
        {
            Dock = DockStyle.Top,
            Height = 76,
            BackColor = Color.FromArgb(25, 26, 31),
            Padding = new Padding(22, 16, 22, 12)
        };
        header.Controls.Add(new Label
        {
            Text = "Install QuickTranslate AI v2.0.0",
            Font = new Font("Segoe UI", 13F, FontStyle.Bold),
            ForeColor = TextPrimary,
            Dock = DockStyle.Top,
            Height = 28
        });
        header.Controls.Add(new Label
        {
            Text = "Instant background AI translation powered by Google Gemini",
            Font = new Font("Segoe UI", 8.8F),
            ForeColor = TextMuted,
            Dock = DockStyle.Fill
        });

        var body = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(22, 16, 22, 12),
            BackColor = BgDark
        };

        var card = new Panel
        {
            Dock = DockStyle.Top,
            Height = 165,
            BackColor = CardBg,
            Padding = new Padding(16, 12, 16, 12)
        };
        card.Paint += (_, e) =>
        {
            using var pen = new Pen(BorderColor, 1);
            e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
        };

        var stack = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            BackColor = CardBg
        };

        var installPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "QuickTranslateAI");

        stack.Controls.Add(new Label
        {
            Text = $"Install folder: {installPath}",
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.2F),
            AutoSize = true,
            Margin = new Padding(0, 0, 0, 10)
        });

        _desktopCheck = CreateCheck("Create Desktop shortcut", true);
        _startMenuCheck = CreateCheck("Create Start Menu shortcut", true);
        _startupCheck = CreateCheck("Start automatically with Windows", true);
        _launchCheck = CreateCheck("Launch QuickTranslate AI after setup", true);

        stack.Controls.Add(_desktopCheck);
        stack.Controls.Add(_startMenuCheck);
        stack.Controls.Add(_startupCheck);
        stack.Controls.Add(_launchCheck);
        card.Controls.Add(stack);

        _statusLabel = new Label
        {
            Text = "Ready to install.",
            ForeColor = TextMuted,
            Font = new Font("Segoe UI", 8.5F),
            Dock = DockStyle.Bottom,
            Height = 22
        };

        _progressBar = new ProgressBar
        {
            Dock = DockStyle.Bottom,
            Height = 8,
            Style = ProgressBarStyle.Continuous,
            Value = 0
        };

        body.Controls.Add(card);
        body.Controls.Add(_statusLabel);
        body.Controls.Add(_progressBar);

        var footer = new Panel
        {
            Dock = DockStyle.Bottom,
            Height = 60,
            BackColor = Color.FromArgb(25, 26, 31),
            Padding = new Padding(22, 12, 22, 12)
        };

        _installBtn = new Button
        {
            Text = "Install Now",
            Width = 132,
            Height = 36,
            Dock = DockStyle.Right,
            BackColor = CoralAccent,
            ForeColor = Color.FromArgb(20, 20, 24),
            FlatStyle = FlatStyle.Flat,
            Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
            Cursor = Cursors.Hand
        };
        _installBtn.FlatAppearance.BorderSize = 0;
        _installBtn.FlatAppearance.MouseOverBackColor = CoralHover;
        _installBtn.Click += async (_, _) => await RunInstallAsync(installPath);

        _cancelBtn = new Button
        {
            Text = "Cancel",
            Width = 90,
            Height = 36,
            Dock = DockStyle.Left,
            BackColor = Color.FromArgb(40, 42, 50),
            ForeColor = TextPrimary,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand
        };
        _cancelBtn.FlatAppearance.BorderSize = 0;
        _cancelBtn.Click += (_, _) => Close();

        footer.Controls.Add(_installBtn);
        footer.Controls.Add(_cancelBtn);

        Controls.Add(body);
        Controls.Add(footer);
        Controls.Add(header);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            int dark = 1;
            DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
            int round = 2;
            DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
        }
        catch { }
    }

    private static CheckBox CreateCheck(string text, bool isChecked) => new()
    {
        Text = text,
        Checked = isChecked,
        ForeColor = TextPrimary,
        AutoSize = true,
        Margin = new Padding(0, 2, 0, 4)
    };

    private async Task RunInstallAsync(string installDir)
    {
        _installBtn.Enabled = false;
        _cancelBtn.Enabled = false;

        try
        {
            _statusLabel.Text = "Stopping any running instance...";
            _progressBar.Value = 15;
            await Task.Run(() =>
            {
                foreach (var p in Process.GetProcessesByName("QuickTranslateAI"))
                {
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                }
            });

            Directory.CreateDirectory(installDir);
            var targetExe = Path.Combine(installDir, "QuickTranslateAI.exe");
            var setupCopy = Path.Combine(installDir, "QuickTranslateAI-Setup.exe");

            _statusLabel.Text = "Extracting QuickTranslateAI.exe...";
            _progressBar.Value = 50;

            await Task.Run(() =>
            {
                using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("QuickTranslateAI.exe")
                    ?? throw new InvalidOperationException("Embedded QuickTranslateAI.exe not found.");
                using var fs = File.Create(targetExe);
                stream.CopyTo(fs);

                var currentExe = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(currentExe) && !currentExe.Equals(setupCopy, StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(currentExe, setupCopy, overwrite: true);
                }
            });

            _statusLabel.Text = "Creating shortcuts...";
            _progressBar.Value = 80;

            if (_desktopCheck.Checked)
            {
                var desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "QuickTranslate AI.lnk");
                CreateShortcut(desktopLnk, targetExe, installDir);
            }

            if (_startMenuCheck.Checked)
            {
                var startLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "QuickTranslate AI.lnk");
                CreateShortcut(startLnk, targetExe, installDir);
            }

            if (_startupCheck.Checked)
            {
                using var runKey = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
                runKey?.SetValue("QuickTranslateAI", $"\"{targetExe}\"");
            }

            // Register Add/Remove Programs & UniGetUI metadata
            Program.RegisterUninstallEntry(installDir, targetExe, setupCopy);

            _progressBar.Value = 100;
            _statusLabel.ForeColor = Color.FromArgb(52, 211, 153);
            _statusLabel.Text = "Installation complete!";

            if (_launchCheck.Checked)
            {
                Process.Start(new ProcessStartInfo(targetExe) { WorkingDirectory = installDir, UseShellExecute = true });
            }

            await Task.Delay(700);
            Close();
        }
        catch (Exception ex)
        {
            _statusLabel.ForeColor = Color.FromArgb(248, 113, 113);
            _statusLabel.Text = $"Install failed: {ex.Message}";
            _installBtn.Enabled = true;
            _cancelBtn.Enabled = true;
        }
    }

    private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell");
        if (shellType is null) return;
        dynamic shell = Activator.CreateInstance(shellType)!;
        dynamic shortcut = shell.CreateShortcut(shortcutPath);
        shortcut.TargetPath = targetPath;
        shortcut.WorkingDirectory = workingDir;
        shortcut.Description = "QuickTranslate AI — Instant Gemini Translator";
        shortcut.Save();
    }
}
