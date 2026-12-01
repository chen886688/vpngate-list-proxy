using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.Http;
using System.Globalization;
using System.Windows.Forms;

namespace VpnDialer;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}

internal sealed class MainForm : Form
{
    // Fixed credentials are intentionally embedded in this app as requested.
    // Fixed L2TP/IPsec credentials are embedded; the UI exposes server address only.
    private const string VpnUsername = "vpn";
    private const string VpnPassword = "vpn";
    private const string L2tpIpsecPsk = "vpn";
    private const string ProfileName = "My VPN";

    private readonly TextBox _server = new() { Text = "219.100.37.200", PlaceholderText = "vpn.example.com 或 IP", Width = 360 };
    private readonly Label _status = new() { AutoSize = false, Text = "就绪", TextAlign = System.Drawing.ContentAlignment.MiddleCenter };
    private readonly Button _connect = new() { Text = "连接", AutoSize = true };
    private readonly Button _disconnect = new() { Text = "断开", AutoSize = true };
    private readonly Button _check = new() { Text = "检测延迟", AutoSize = true };
    private readonly Button _servers = new() { Text = "服务器列表", AutoSize = true };
    private readonly Icon _appIcon;
    private readonly NotifyIcon _trayIcon;

    public MainForm()
    {
        Text = "VPN 拨号";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = true;
        ClientSize = new System.Drawing.Size(630, 270);
        Font = new System.Drawing.Font("Segoe UI", 10F);

        var title = new Label
        {
            Text = "Windows L2TP/IPsec VPN",
            AutoSize = true,
            Font = new System.Drawing.Font("Segoe UI", 16F, System.Drawing.FontStyle.Bold),
            Location = new System.Drawing.Point(24, 20)
        };
        var serverLabel = new Label { Text = "服务器地址", AutoSize = true, Location = new System.Drawing.Point(26, 78) };
        _server.Location = new System.Drawing.Point(130, 73);
        var profile = new Label
        {
            Text = $"连接配置：{ProfileName} · 账号由程序固定配置",
            AutoSize = true,
            ForeColor = System.Drawing.Color.DimGray,
            Location = new System.Drawing.Point(130, 106)
        };
        var buttons = new FlowLayoutPanel
        {
            Location = new System.Drawing.Point(126, 145),
            AutoSize = true,
            WrapContents = false
        };
        buttons.Controls.AddRange([_connect, _disconnect, _check, _servers]);
        var closeNote = new Label
        {
            Text = "关闭程序会断开 VPN 并删除 My VPN 配置",
            AutoSize = false,
            TextAlign = System.Drawing.ContentAlignment.MiddleCenter,
            ForeColor = System.Drawing.Color.DimGray,
            Location = new System.Drawing.Point(20, 190),
            Size = new System.Drawing.Size(590, 24),
            Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
        };
        _status.Location = new System.Drawing.Point(20, 220);
        _status.Size = new System.Drawing.Size(590, 30);
        _status.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        _status.AutoEllipsis = true;
        _status.ForeColor = System.Drawing.Color.DarkSlateGray;

        Controls.AddRange([title, serverLabel, _server, profile, buttons, closeNote, _status]);
        closeNote.BringToFront();
        _status.BringToFront();
        AcceptButton = _connect;

        _connect.Click += (_, _) => RunUiAction(ConnectVpn);
        _disconnect.Click += (_, _) => RunUiAction(DisconnectVpn);
        _check.Click += (_, _) => RunUiAction(CheckLatency);
        _servers.Click += (_, _) => OpenServerPicker();
        FormClosing += OnFormClosing;
        Resize += OnMainFormResize;

        _appIcon = CreateVIcon();
        Icon = _appIcon;
        var trayMenu = new ContextMenuStrip();
        trayMenu.Items.Add("显示 VPN 拨号器", null, (_, _) => RestoreFromTray());
        trayMenu.Items.Add("连接", null, (_, _) => RunUiAction(ConnectVpn));
        trayMenu.Items.Add("断开", null, (_, _) => RunUiAction(DisconnectVpn));
        trayMenu.Items.Add(new ToolStripSeparator());
        trayMenu.Items.Add("退出（断开并删除 My VPN）", null, (_, _) => Close());
        _trayIcon = new NotifyIcon { Icon = _appIcon, Text = "VPN 拨号器 · V", ContextMenuStrip = trayMenu, Visible = true };
        _trayIcon.DoubleClick += (_, _) => RestoreFromTray();
        FormClosed += (_, _) => { _trayIcon.Visible = false; _trayIcon.Dispose(); _appIcon.Dispose(); };

    }

    private void OnMainFormResize(object? sender, EventArgs e)
    {
        if (WindowState == FormWindowState.Minimized)
        {
            // Restore the form state before hiding so Windows removes its taskbar button;
            // the tray icon remains as the single visible app entry.
            ShowInTaskbar = false;
            WindowState = FormWindowState.Normal;
            Hide();
            _trayIcon.Visible = true;
        }
    }

    private void RestoreFromTray()
    {
        ShowInTaskbar = true;
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private static Icon CreateVIcon()
    {
        using var bitmap = new System.Drawing.Bitmap(32, 32);
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
        {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.Clear(System.Drawing.Color.Transparent);
            using var background = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(0, 120, 215));
            graphics.FillEllipse(background, 1, 1, 30, 30);
            using var font = new System.Drawing.Font("Arial", 20, System.Drawing.FontStyle.Bold, System.Drawing.GraphicsUnit.Pixel);
            TextRenderer.DrawText(graphics, "V", font, new System.Drawing.Rectangle(1, 1, 30, 30),
                System.Drawing.Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        var handle = bitmap.GetHicon();
        try
        {
            using var temporaryIcon = Icon.FromHandle(handle);
            return (Icon)temporaryIcon.Clone();
        }
        finally { DestroyIcon(handle); }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr handle);

    private void RunUiAction(Action action)
    {
        SetBusy(true);
        try { action(); }
        catch (Exception ex)
        {
            _status.Text = "操作失败";
            MessageBox.Show(this, ex.Message, "VPN 拨号失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { SetBusy(false); }
    }

    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        UseWaitCursor = true;
        try
        {
            RunPowerShell(BuildPayloadScript(new { name = ProfileName }, CleanupScript));
        }
        catch (Exception ex)
        {
            UseWaitCursor = false;
            var choice = MessageBox.Show(this,
                "自动断开或删除“My VPN”配置失败：\r\n" + ex.Message + "\r\n\r\n仍要退出吗？选择“否”可留在程序中重试。",
                "退出清理未完成", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
            if (choice == DialogResult.No) e.Cancel = true;
        }
    }

    private void SetBusy(bool busy)
    {
        _connect.Enabled = _disconnect.Enabled = _check.Enabled = _servers.Enabled = !busy;
        UseWaitCursor = busy;
        Application.DoEvents();
    }

    private string GetServer()
    {
        var server = _server.Text.Trim();
        if (string.IsNullOrWhiteSpace(server) || server.Length > 253 || server.Any(char.IsControl))
            throw new InvalidOperationException("请填写有效的服务器地址。");
        return server;
    }

    private void OpenServerPicker()
    {
        using var picker = new ServerPickerForm();
        if (picker.ShowDialog(this) == DialogResult.OK && !string.IsNullOrWhiteSpace(picker.SelectedIp))
        {
            _server.Text = picker.SelectedIp;
            _status.Text = $"已选择服务器：{picker.SelectedIp}";
            _status.ForeColor = System.Drawing.Color.DarkSlateGray;
        }
    }

    private void ConnectVpn()
    {
        if (L2tpIpsecPsk.StartsWith("CHANGE_ME_", StringComparison.Ordinal))
            throw new InvalidOperationException("此程序尚未配置 L2TP/IPsec 预共享密钥（PSK）。请联系程序管理员配置后重新生成 EXE。");

        var cfg = new VpnProfile(ProfileName, GetServer(), L2tpIpsecPsk);
        RunPowerShell(BuildPayloadScript(cfg, ProfileAndCredentialsScript));
        RunRasDial();
        _status.Text = "VPN 已发起拨号连接";
    }

    private void DisconnectVpn()
    {
        var result = RunPowerShell(BuildPayloadScript(new { name = ProfileName }, DisconnectScript));
        _status.Text = result.Contains("DISCONNECTED", StringComparison.OrdinalIgnoreCase) ? "已断开 VPN" : "VPN 当前未连接";
    }

    private void CheckLatency()
    {
        var host = GetServer();
        var samples = new List<long>();
        using var ping = new Ping();
        for (var i = 0; i < 4; i++)
        {
            try
            {
                var reply = ping.Send(host, 1500);
                if (reply.Status == IPStatus.Success) samples.Add(reply.RoundtripTime);
            }
            catch (PingException)
            {
                // Continue the remaining probes; the target may block ICMP or fail DNS resolution.
            }
        }
        if (samples.Count == 0)
        {
            _status.Text = "Ping 无响应（服务器可能禁 Ping）";
            _status.ForeColor = System.Drawing.Color.Firebrick;
            return;
        }
        var average = samples.Average();
        _status.Text = $"服务器延迟：{average:0} ms（{samples.Count}/4 次响应）";
        _status.ForeColor = System.Drawing.Color.ForestGreen;
    }

    private static string BuildPayloadScript<T>(T payload, string body)
    {
        var json = JsonSerializer.Serialize(payload);
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(json));
        return "$ErrorActionPreference = 'Stop'\r\n" +
               "$d = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('" + base64 + "')) | ConvertFrom-Json\r\n" +
               body;
    }

    private static string RunPowerShell(string script)
    {
        // PowerShell 5.1 can misread redirected stdin in some Windows locales.
        // A short-lived UTF-8-with-BOM script avoids that parser/encoding issue.
        var tempScript = Path.Combine(Path.GetTempPath(), $"VpnDialer-{Guid.NewGuid():N}.ps1");
        File.WriteAllText(tempScript, "[Console]::OutputEncoding = New-Object System.Text.UTF8Encoding $false\r\n" + script,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -File \"" + tempScript + "\"",
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            using var process = Process.Start(psi) ?? throw new InvalidOperationException("无法启动 Windows PowerShell。");
            var stdoutTask = process.StandardOutput.ReadToEndAsync();
            var stderrTask = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(60_000))
            {
                try { process.Kill(true); } catch { }
                throw new TimeoutException("Windows VPN 操作超时。");
            }
            Task.WaitAll(stdoutTask, stderrTask);
            var output = stdoutTask.Result.Trim();
            var error = stderrTask.Result.Trim();
            if (process.ExitCode != 0)
            {
                var detail = string.IsNullOrWhiteSpace(error) ? output : error;
                throw new InvalidOperationException(string.IsNullOrWhiteSpace(detail) ? "Windows VPN 操作失败。" : detail);
            }
            return output;
        }
        finally
        {
            try { File.Delete(tempScript); } catch { }
        }
    }

    private static void RunRasDial()
    {
        var rasdialPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "rasdial.exe");
        var psi = new ProcessStartInfo
        {
            FileName = rasdialPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.Default,
            StandardErrorEncoding = Encoding.Default
        };
        // ArgumentList quotes values safely; Windows RAS receives the fixed credentials directly.
        psi.ArgumentList.Add(ProfileName);
        psi.ArgumentList.Add(VpnUsername);
        psi.ArgumentList.Add(VpnPassword);
        using var process = Process.Start(psi) ?? throw new InvalidOperationException("无法启动 Windows rasdial.exe。");
        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(60_000))
        {
            try { process.Kill(true); } catch { }
            throw new TimeoutException("VPN 拨号超时。");
        }
        Task.WaitAll(stdoutTask, stderrTask);
        if (process.ExitCode != 0)
        {
            var detail = (stderrTask.Result + "\r\n" + stdoutTask.Result).Trim();
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(detail) ? $"rasdial 失败，退出代码 {process.ExitCode}。" : detail);
        }
    }

    private sealed record VpnProfile(string name, string server, string psk);

    private const string ProfileAndCredentialsScript = @"
$name = [string]$d.name
$server = [string]$d.server
$psk = [string]$d.psk
$split = $false
$existing = Get-VpnConnection -Name $name -ErrorAction SilentlyContinue
if ($existing) {
  Set-VpnConnection -Name $name -ServerAddress $server -TunnelType L2tp -L2tpPsk $psk -AuthenticationMethod MSChapv2 -EncryptionLevel Required -SplitTunneling $split -RememberCredential $false -Force | Out-Null
} else {
  Add-VpnConnection -Name $name -ServerAddress $server -TunnelType L2tp -L2tpPsk $psk -AuthenticationMethod MSChapv2 -EncryptionLevel Required -SplitTunneling:$split -Force | Out-Null
}
Write-Output 'PROFILE_OK'
";

    private const string DisconnectScript = @"
$name = [string]$d.name
$rasdial = Join-Path $env:SystemRoot 'System32\rasdial.exe'
$null = & $rasdial $name '/disconnect' 2>&1
if ($LASTEXITCODE -eq 0) { Write-Output 'DISCONNECTED' } else { Write-Output 'NOT_CONNECTED' }
";

    private const string CleanupScript = @"
$name = [string]$d.name
$rasdial = Join-Path $env:SystemRoot 'System32\rasdial.exe'
$profile = Get-VpnConnection -Name $name -ErrorAction SilentlyContinue
if ($null -ne $profile) {
  $null = & $rasdial $name '/disconnect' 2>&1
  Start-Sleep -Milliseconds 300
  Remove-VpnConnection -Name $name -Force -ErrorAction Stop
}
Write-Output 'CLEANED'
";

}
