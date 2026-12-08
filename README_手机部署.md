# iPhone 手机服务器列表网页（GitHub Pages）

页面适用于手机窄屏：已移除顶部配置助手卡片与搜索框；轻点服务器卡片选中后，卡片内会出现“复制 IP”按钮。页面启动时默认读取与手机网页同源的 GitHub Pages `servers.json`；“刷新列表”手动重新读取该 JSON；“在线更新”按钮通过 Render 中继抓取 VPN Gate 官网。两种更新相互独立，页面不再周期性自动刷新，也不请求旧 Worker 或 GitHub Raw。

## 更新与部署

1. 下载并解压项目包。
2. 将 `index.html`、`manifest.webmanifest`、`update_servers.py`、`servers.json` 和 `icons` 文件夹复制到你本地克隆的 `vpngate-list-proxy` 仓库根目录。
3. 在 GitHub Desktop 提交并推送这些改动；也可在 GitHub 网页上传文件。
4. 在 GitHub 仓库 **Settings → Pages** 确认从 `main` 分支的 `/(root)` 发布。
5. 发布完成后，在 iPhone Safari 打开：
   `https://chen886688.github.io/vpngate-list-proxy/`
6. 在 Safari 点“分享”→“添加到主屏幕”；若出现“作为网页 App 打开 / Open as Web App”，请开启，再点“添加”。以后从主屏幕上的 VPN Gate 图标启动，就会以独立窗口打开，不显示 Safari 地址栏和底部工具栏。
7. 如果之前已添加过旧书签/图标，请先从主屏幕删除，再重新添加一次，让 iPhone 读取新的独立窗口设置。

## 发布后检查

- 更新脚本会解析 VPN Gate 全部可用 L2TP/IPsec 节点，先按 Ping 40%、速度 35%、会话数 15%、源排名 10% 计算综合分，再选取最多 15 名。JSON 附带 `sortOrder: composite-score`、`compositeScore`、`uptimeDays` 与 `sourceRank`。
- 页面打开后，应显示 Pages JSON 的服务器列表和更新时间。
- “刷新列表”应从同仓库的 Pages `servers.json` 更新；“在线更新”则请求 `https://vpngate-list-relay.onrender.com/servers?refresh=1`，状态会区分官网实时抓取、Render 缓存或备用数据。
- 如果 Pages JSON 读取失败，列表会保留现有内容；可稍后重试。Render 免费实例休眠后，在线更新可能需要等待唤醒。
- 当前网页只用于选服务器、复制 IP；不会直接连接 iPhone VPN。VPN Gate 公共中继不建议用于敏感流量。
- 本地 HTML 文件直接打开时，受浏览器跨域限制，在线列表请求可能失败；请通过已发布的 Pages 网址测试。

该改动只修改本地工作区文件，未自动推送 GitHub，也未替你发布网站。
