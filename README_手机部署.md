# iPhone 手机网页部署（GitHub Pages）

这个版本把 iPhone 风格页面直接与同仓库的 `servers.json` 配合。页面打开时加载 JSON，刷新按钮立即重新读取；页面开着时每 15 分钟检查一次。数据文件仍由已有 GitHub Actions 每小时更新。

## 把文件放进你现有仓库

1. 下载并解压此包。
2. 把 `index.html`、`update_servers.py`、`servers.json` 复制到你本地克隆的 `vpngate-list-proxy` 仓库**根目录**，覆盖旧的 `update_servers.py` 和 `servers.json`。
3. 用 GitHub Desktop 提交并推送这些改动。
4. 在 GitHub 网页打开仓库 **Settings → Pages**：
   - Build and deployment 的 Source 选 **Deploy from a branch**。
   - Branch 选 **main**，目录选 **/(root)**，点 **Save**。
5. 等 Pages 发布后，用 iPhone Safari 打开：
   `https://chen886688.github.io/vpngate-list-proxy/`

## 发布后确认

- 在 GitHub Actions 手动运行一次 `Update VPN Gate server list`，确认成功，并检查 `servers.json` 包含 15 台。
- 页面里的“刷新”按钮会重新读取同目录的 JSON；后台更新计划为每小时一次，GitHub 可能延迟。
- 页面是服务器列表和 iPhone 手动配置说明，不会直接启动系统 VPN。
- 如果 Pages 的地址显示 404，先检查仓库是公开的、Pages 使用 `main / (root)`，然后等几分钟再访问。
