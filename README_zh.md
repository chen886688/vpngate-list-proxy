# VPN Gate 服务器列表云端中转（GitHub Actions）

此项目由 GitHub Actions 定时从 VPN Gate 官方中文列表页抓取数据，筛选前 10 台明确标记支持 L2TP/IPsec 的服务器，生成公开的 `servers.json`。Windows 客户端读取固定的 GitHub Raw 地址，不需要用户电脑直接访问 VPN Gate。

## 上传到 GitHub

1. 下载并解压本项目 ZIP。列表数据本身是公开服务器信息，不要把密码、令牌或其他私密文件放进仓库。
2. 在 GitHub 网站新建一个 **Public（公开）** 空仓库，例如 `vpngate-list-proxy`（先不要勾选添加 README）。
3. 安装并打开 GitHub Desktop，选择 `File → Clone repository`，克隆刚建的空仓库到电脑。
4. 把 ZIP 解压后**里面的文件和 `.github` 文件夹**复制到刚克隆的仓库根目录。不要把最外层的 `vpngate_cloud_mirror` 文件夹整层嵌进去。回到 GitHub Desktop，写提交说明（例如 `Add VPN Gate list updater`），点 `Commit to main`，再点 `Push origin`。
   - 若熟悉命令行，也可在克隆下来的仓库里复制这些文件，然后运行 `git add .`、`git commit -m "Add VPN Gate list updater"`、`git push`。
5. 在 GitHub 仓库的 **Settings → Actions → General → Workflow permissions** 中，选择 **Read and write permissions** 并保存。若仓库页面出现启用 Actions 的提示，选择允许运行工作流。
6. 打开仓库 **Actions** 标签页，点 `Update VPN Gate server list` → `Run workflow`，手动执行一次。
7. 查看这次运行是否绿色成功，并确认仓库根目录出现 `servers.json`。后续计划每 6 小时尝试更新一次；GitHub 的计划任务可能延迟，源站不可用或页面结构变化时会保留上一次成功的数据。

## 固定数据地址

仓库发布后，列表的固定链接为：

`https://raw.githubusercontent.com/GITHUB用户名/vpngate-list-proxy/main/servers.json`

把 `GITHUB用户名` 换成你的 GitHub 用户名，并按实际仓库名调整。该文件包含 `source`、`updatedAtUtc` 和最多 10 台 L2TP/IPsec 服务器的 `country`、`ip`、`ping`、`speed`、`sessions` 字段。

## 完成客户端接入

将你的 GitHub 用户名和仓库名发给项目维护者，以便把 Windows 程序的服务器列表读取地址改成上述 Raw URL。程序应显示数据更新时间，并在云端列表暂时不可达时保留已有列表。

## 注意

- 本方案让 GitHub Actions 运行端访问 VPN Gate；不保证 GitHub Actions 永远能抓到源站。如果工作流失败，请看 Actions 日志。
- Windows 电脑仍需能够访问 `raw.githubusercontent.com`。若该域名也被网络拦截，可改用其他可达的托管/中转方式。
- 公共 VPN 中继会频繁上下线；列表更新不代表每台服务器当时一定能连接。
- 此工作区已检查脚本语法，并用当时可访问的官方页面结构验证解析逻辑；没有访问你的 GitHub 账号、创建仓库或部署工作流。
