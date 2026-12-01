using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace VpnDialer;

internal sealed class ServerPickerForm : Form
{
    private static readonly string[] ServerListJsonUrls =
    [
        "https://chen886688.github.io/vpngate-list-proxy/servers.json",
    ];
    private const string SourcePage = "https://www.vpngate.net/cn/";
    private readonly DataGridView _grid = new();
    private readonly Label _status = new() { AutoSize = true, Text = "正在加载服务器列表…" };
    private readonly Button _refresh = new() { Text = "刷新列表", AutoSize = true };
    private readonly Button _onlineUpdate = new() { Text = "在线更新", AutoSize = true };
    private readonly Button _use = new() { Text = "使用所选服务器", AutoSize = true };
    private readonly Button _openSite = new() { Text = "打开源网站", AutoSize = true };
    private readonly System.Windows.Forms.Timer _autoRefreshTimer = new() { Interval = 15 * 60 * 1000 };

    public string? SelectedIp { get; private set; }

    public ServerPickerForm()
    {
        Text = "VPN Gate 服务器列表（前 15 条）";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new System.Drawing.Size(980, 560);
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;

        var note = new Label
        {
            Text = "综合分：Ping 40% · 速度 35% · 会话数 15% · 源排名 10% · Ping 无响应不一定代表 VPN 不可用",  
            Dock = DockStyle.Top,
            Height = 34,
            TextAlign = System.Drawing.ContentAlignment.MiddleLeft,
            Padding = new Padding(10, 0, 0, 0)
        };

        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.MultiSelect = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.RowHeadersVisible = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "rank", HeaderText = "综合排名", FillWeight = 55 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "score", HeaderText = "综合分", FillWeight = 60 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "sourceRank", HeaderText = "源排名", FillWeight = 55 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "country", HeaderText = "国家/地区", FillWeight = 90 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ip", HeaderText = "服务器 IP", FillWeight = 105 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "ping", HeaderText = "Ping (ms)", FillWeight = 65 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "speed", HeaderText = "速度 (Mbps)", FillWeight = 85 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "sessions", HeaderText = "会话数", FillWeight = 65 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "connectivity", HeaderText = "快速检查", FillWeight = 105 });
        _grid.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) UseSelectedServer(); };

        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 54 };
        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Right,
            AutoSize = true,
            WrapContents = false,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(0, 8, 8, 0)
        };
        buttons.Controls.AddRange([_use, _refresh, _onlineUpdate, _openSite]);
        _status.Location = new System.Drawing.Point(10, 18);
        bottom.Controls.Add(_status);
        bottom.Controls.Add(buttons);

        Controls.Add(_grid);
        Controls.Add(bottom);
        Controls.Add(note);
        _use.Click += (_, _) => UseSelectedServer();
        _refresh.Click += async (_, _) => await LoadServersAsync();
        _onlineUpdate.Click += async (_, _) => await LoadServersDirectAsync();
        _openSite.Click += (_, _) => OpenSourceSite();
        _autoRefreshTimer.Tick += async (_, _) =>
        {
            if (_refresh.Enabled) await LoadServersAsync(silent: true);
        };
        Shown += async (_, _) =>
        {
            _autoRefreshTimer.Start();
            await LoadServersAsync();
        };
        FormClosed += (_, _) =>
        {
            _autoRefreshTimer.Stop();
            _autoRefreshTimer.Dispose();
        };
    }

    private async Task LoadServersAsync(bool silent = false)
    {
        SetLoading(true);
        _status.Text = "正在读取云端 VPN Gate 列表…";
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("VpnDialer/1.0");
            client.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
            List<ServerRow>? servers = null;
            var updatedAt = "未知";
            var errors = new List<string>();
            foreach (var url in ServerListJsonUrls)
            {
                try
                {
                    var json = await client.GetStringAsync(url);
                    (servers, updatedAt) = ParseServerListJson(json);
                    break;
                }
                catch (Exception sourceError)
                {
                    errors.Add($"{url}：{sourceError.Message}");
                }
            }
            if (servers is null)
                throw new HttpRequestException("所有服务器列表地址均读取失败。\r\n" + string.Join("\r\n", errors));

            // Replace visible rows only after a complete JSON response has parsed successfully.
            // If the online mirror is temporarily unavailable, keep the last successful list on screen.
            PopulateGrid(servers);
            _status.Text = $"已加载 {_grid.Rows.Count} 台 · 数据更新于 {updatedAt} · 正在快速 Ping 检查…";
            await RunQuickConnectivityChecksAsync(servers);
            _status.Text = $"已加载 {_grid.Rows.Count} 台 · 数据更新于 {updatedAt} · 检查完成（无响应不等于 VPN 一定不可用）";
        }
        catch (Exception ex)
        {
            _status.Text = silent
                ? "自动刷新暂时失败 · 保留现有列表"
                : "云端列表读取失败；如已有列表则保留旧数据";
            if (!silent)
            {
                MessageBox.Show(this,
                    "无法读取云端 VPN Gate 服务器列表。请检查网络连接后刷新。\r\n" + ex.Message,
                    "服务器列表读取失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        finally { SetLoading(false); }
    }

    private async Task LoadServersDirectAsync()
    {
        SetLoading(true);
        _status.Text = "正在直接访问 VPN Gate 官方网站…";
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) VpnDialer/1.0");
            client.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
            var html = await client.GetStringAsync(SourcePage);
            var servers = ParseTopFifteenL2tpRows(html);

            PopulateGrid(servers);
            _status.Text = $"在线获取到 {_grid.Rows.Count} 台 · 正在快速 Ping 检查…";
            await RunQuickConnectivityChecksAsync(servers);
            _status.Text = $"在线更新成功 · {_grid.Rows.Count} 台 · {DateTime.Now:HH:mm:ss} · 无响应不等于 VPN 一定不可用";
        }
        catch (Exception ex)
        {
            _status.Text = "官网直连失败 · 保留 JSON 列表";
            MessageBox.Show(this,
                "无法直接访问 VPN Gate 官方网站。若该网站在当前网络不可达，请先连接可访问它的网络；已有 JSON 列表会保留。\r\n\r\n" + ex.Message,
                "在线更新失败", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally { SetLoading(false); }
    }

    private static List<ServerRow> ParseTopFifteenL2tpRows(string html)
    {
        const string tablePattern = @"<table\b[^>]*\bid\s*=\s*['\x22]vg_hosts_table_id['\x22][^>]*>(.*?)</table>";
        string? serverTable = null;
        foreach (Match candidate in Regex.Matches(html, tablePattern, RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            var body = candidate.Groups[1].Value;
            if (Regex.IsMatch(body, @"国家\s*/\s*地区") && Regex.IsMatch(body, @"L2TP/IPsec", RegexOptions.IgnoreCase))
            {
                serverTable = body;
                break;
            }
        }
        if (serverTable is null) throw new InvalidDataException("VPN Gate 页面中未找到 L2TP/IPsec 服务器表格。");

        var result = new List<ServerRow>(15);
        var rows = Regex.Matches(serverTable, @"<tr\b[^>]*>(.*?)</tr>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        foreach (Match row in rows)
        {
            var cells = Regex.Matches(row.Groups[1].Value, @"<td\b[^>]*>(.*?)</td>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
            if (cells.Count < 8 || !Regex.IsMatch(cells[5].Groups[1].Value, @"yes_33\.png", RegexOptions.IgnoreCase)) continue;

            var ipText = HtmlCellText(cells[1].Groups[1].Value);
            var ipMatch = Regex.Match(ipText, @"(?<!\d)(?:\d{1,3}\.){3}\d{1,3}(?!\d)");
            if (!ipMatch.Success || !IPAddress.TryParse(ipMatch.Value, out _)) continue;

            var country = HtmlCellText(cells[0].Groups[1].Value);
            var quality = HtmlCellText(cells[3].Groups[1].Value);
            var pingMatch = Regex.Match(quality, @"Ping\s*:\s*(\d+)\s*ms", RegexOptions.IgnoreCase);
            var speedMatch = Regex.Match(quality, @"([\d,.]+)\s*Mbps", RegexOptions.IgnoreCase);
            var sessionsMatch = Regex.Match(HtmlCellText(cells[2].Groups[1].Value), @"(\d+)\s*会话");
            var ping = pingMatch.Success && int.TryParse(pingMatch.Groups[1].Value, out var pingValue) ? pingValue : 0;
            var speed = speedMatch.Success && double.TryParse(speedMatch.Groups[1].Value.Replace(",", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var speedValue) ? speedValue : 0;
            var sessions = sessionsMatch.Success && int.TryParse(sessionsMatch.Groups[1].Value, out var sessionsValue) ? sessionsValue : 0;
            result.Add(new ServerRow(country, ipMatch.Value, ping, speed, sessions, result.Count + 1, 0, "待检测"));
            if (result.Count == 15) break;
        }
        if (result.Count == 0) throw new InvalidDataException("未解析到支持 L2TP/IPsec 的服务器。");
        return RankServers(result);
    }

    private static string HtmlCellText(string html)
    {
        var text = Regex.Replace(html, @"<[^>]+>", " ");
        text = WebUtility.HtmlDecode(text);
        return Regex.Replace(text, @"\s+", " ").Trim();
    }

    private static (List<ServerRow> Servers, string UpdatedAt) ParseServerListJson(string json)
    {
        var document = JsonSerializer.Deserialize<ServerListDocument>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        if (document?.Servers is null || document.Servers.Count == 0)
            throw new InvalidDataException("云端 JSON 中没有服务器列表。");

        var result = new List<ServerRow>(15);
        foreach (var (server, sourceIndex) in document.Servers.Select((item, index) => (item, index)))
        {
            if (!server.L2tpIpsec || string.IsNullOrWhiteSpace(server.Ip) || !IPAddress.TryParse(server.Ip, out _))
                continue;
            result.Add(new ServerRow(
                string.IsNullOrWhiteSpace(server.Country) ? "未知" : server.Country,
                server.Ip,
                server.Ping,
                server.Speed,
                server.Sessions,
                sourceIndex + 1,
                0,
                "待检测"));
            if (result.Count == 15) break;
        }
        if (result.Count == 0)
            throw new InvalidDataException("云端列表中没有确认支持 L2TP/IPsec 的服务器。");

        var updatedAt = "未知";
        if (DateTimeOffset.TryParse(document.UpdatedAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var timestamp))
            updatedAt = timestamp.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.CurrentCulture);
        return (RankServers(result), updatedAt);
    }

    private static List<ServerRow> RankServers(List<ServerRow> servers)
    {
        if (servers.Count <= 1)
            return servers.Select(server => server with { CompositeScore = 100 }).ToList();

        var minPing = servers.Min(server => server.PingMs);
        var maxPing = servers.Max(server => server.PingMs);
        var minSpeed = servers.Min(server => server.SpeedMbps);
        var maxSpeed = servers.Max(server => server.SpeedMbps);
        var minSessions = servers.Min(server => server.Sessions);
        var maxSessions = servers.Max(server => server.Sessions);
        var minSourceRank = servers.Min(server => server.SourceRank);
        var maxSourceRank = servers.Max(server => server.SourceRank);

        static double LowerIsBetter(double value, double min, double max) => max <= min ? 1 : Math.Clamp((max - value) / (max - min), 0, 1);
        static double HigherIsBetter(double value, double min, double max) => max <= min ? 1 : Math.Clamp((value - min) / (max - min), 0, 1);

        return servers
            .Select(server => server with
            {
                CompositeScore = 100 * (
                    0.40 * LowerIsBetter(server.PingMs, minPing, maxPing) +
                    0.35 * HigherIsBetter(server.SpeedMbps, minSpeed, maxSpeed) +
                    0.15 * LowerIsBetter(server.Sessions, minSessions, maxSessions) +
                    0.10 * LowerIsBetter(server.SourceRank, minSourceRank, maxSourceRank))
            })
            .OrderByDescending(server => server.CompositeScore)
            .ThenBy(server => server.SourceRank)
            .ToList();
    }

    private void PopulateGrid(IReadOnlyList<ServerRow> servers)
    {
        _grid.Rows.Clear();
        foreach (var (server, index) in servers.Select((server, index) => (server, index)))
        {
            _grid.Rows.Add(
                index + 1,
                server.CompositeScore.ToString("0", CultureInfo.InvariantCulture),
                server.SourceRank,
                server.Country,
                server.Ip,
                server.PingMs,
                server.SpeedMbps.ToString("0.0", CultureInfo.InvariantCulture),
                server.Sessions,
                server.Connectivity);
        }
        if (_grid.Rows.Count > 0) _grid.Rows[0].Selected = true;
    }

    private async Task RunQuickConnectivityChecksAsync(IReadOnlyList<ServerRow> servers)
    {
        foreach (DataGridViewRow row in _grid.Rows)
            row.Cells["connectivity"].Value = "检查中…";

        using var limiter = new SemaphoreSlim(5);
        var checks = servers.Select(async server =>
        {
            await limiter.WaitAsync();
            try
            {
                using var ping = new Ping();
                var reply = await ping.SendPingAsync(server.Ip, TimeSpan.FromMilliseconds(1200));
                var status = reply.Status == IPStatus.Success
                    ? $"可达 · {reply.RoundtripTime} ms"
                    : "Ping 无响应";
                return (Ip: server.Ip, Status: status);
            }
            catch
            {
                return (Ip: server.Ip, Status: "Ping 无响应");
            }
            finally { limiter.Release(); }
        });

        var results = await Task.WhenAll(checks);
        foreach (var result in results)
        {
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (string.Equals(row.Cells["ip"].Value?.ToString(), result.Ip, StringComparison.Ordinal))
                {
                    row.Cells["connectivity"].Value = result.Status;
                    break;
                }
            }
        }
    }

    private sealed class ServerListDocument
    {
        public string? UpdatedAtUtc { get; set; }
        public List<CloudServer>? Servers { get; set; }
    }

    private sealed class CloudServer
    {
        public string? Country { get; set; }
        public string? Ip { get; set; }
        public int Ping { get; set; }
        public double Speed { get; set; }
        public int Sessions { get; set; }
        public bool L2tpIpsec { get; set; }
    }

    private void UseSelectedServer()
    {
        if (_grid.CurrentRow is null || _grid.CurrentRow.Cells["ip"].Value is not string ip) return;
        SelectedIp = ip;
        DialogResult = DialogResult.OK;
        Close();
    }

    private void OpenSourceSite()
    {
        using var prompt = new Form
        {
            Text = "访问验证",
            StartPosition = FormStartPosition.CenterParent,
            FormBorderStyle = FormBorderStyle.FixedDialog,
            ClientSize = new System.Drawing.Size(340, 132),
            MaximizeBox = false,
            MinimizeBox = false,
            ShowInTaskbar = false
        };
        var label = new Label { Text = "请输入密码后打开源网站：", AutoSize = true, Location = new System.Drawing.Point(16, 16) };
        var password = new TextBox { UseSystemPasswordChar = true, Location = new System.Drawing.Point(18, 43), Width = 304 };
        var ok = new Button { Text = "进入", DialogResult = DialogResult.OK, Location = new System.Drawing.Point(154, 84), Width = 78 };
        var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel, Location = new System.Drawing.Point(244, 84), Width = 78 };
        prompt.Controls.AddRange([label, password, ok, cancel]);
        prompt.AcceptButton = ok;
        prompt.CancelButton = cancel;
        if (prompt.ShowDialog(this) != DialogResult.OK) return;
        if (password.Text != "2046")
        {
            MessageBox.Show(this, "密码错误。", "访问验证", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        try { Process.Start(new ProcessStartInfo(SourcePage) { UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "无法打开网页", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    private void SetLoading(bool loading)
    {
        _refresh.Enabled = _onlineUpdate.Enabled = _use.Enabled = !loading;
        UseWaitCursor = loading;
    }

    private sealed record ServerRow(string Country, string Ip, int PingMs, double SpeedMbps, int Sessions, int SourceRank, double CompositeScore, string Connectivity);
}
