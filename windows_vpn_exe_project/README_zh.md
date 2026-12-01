# Windows VPN 拨号器（.NET WinForms）

这是一个原生 Windows GUI 项目，界面只让使用者填写服务器地址；账号、密码、VPN 名称和 L2TP/IPsec PSK 固定写在 `Program.cs` 中。点击“连接”会调用 Windows 内置 L2TP/IPsec VPN/RAS。

## 固定参数

账号、密码和 L2TP/IPsec 预共享密钥（PSK）均按你提供的值设为 `vpn`。如果服务器实际使用的 PSK 不同，请在 `Program.cs` 修改 `L2tpIpsecPsk` 后重新构建。若服务器采用证书认证而非 PSK，需要改用对应的 VPN 配置方式。

拨号时程序调用 Windows 自带的 `rasdial.exe`，显式传入程序内置账号和密码，不依赖 Windows 设置页中显示/保存的登录凭据；因此设置页的用户名/密码可能仍为空。注意：账号和密码会短暂出现在本机 `rasdial.exe` 进程参数中，具备本机进程监控权限的人可能查看到。共享密钥由 Windows VPN 配置保存。

## 生成单文件 EXE

需要一台 Windows 10/11 电脑，并安装 **.NET 8 SDK**：

1. 解压本项目文件夹。
2. 如有 PSK，按上面说明更新 `Program.cs`。
3. 双击 `build_windows.bat`。该脚本生成框架依赖型单文件 EXE，减少首次构建需要下载的运行时组件。
4. 编译成功后，生成的单文件程序位于 `VpnDialer.exe`。运行该 EXE 的电脑需要安装 .NET 8 Desktop Runtime。

## 安全与限制

- Windows RAS 直接拨号使用程序内固定凭据；密码不会作为 `rasdial.exe` 命令行参数传递。
- `.exe` 中嵌入的账号、密码和 PSK 并非不可提取；能拿到程序文件的人可能通过逆向分析获取。请只在可信设备分发，并保护文件。
- 使用当前 Windows 用户的 VPN 配置；是否需要管理员权限取决于设备策略。
- 默认启用全流量通过 VPN，认证方式为 MS-CHAPv2，隧道为 L2TP/IPsec。
- “检测延迟”按钮会向填写的服务器地址发送 4 次 ICMP Ping，并显示平均往返时间和响应次数；若服务器或网络屏蔽 ICMP，会显示无响应，这不一定代表 VPN 故障。该数值是到服务器地址的 Ping RTT，不等同于 VPN 隧道内某个网站的端到端延迟。
- “刷新列表”默认读取与手机网页相同的 GitHub Pages JSON：`https://chen886688.github.io/vpngate-list-proxy/servers.json`；如果不可用，再尝试 GitHub Raw 备用地址。列表窗口打开期间每 15 分钟自动读取一次 JSON。
- 新增“在线更新”按钮，直接从 VPN Gate 官方中文页面 `https://www.vpngate.net/cn/` 抓取并筛选前 15 台标记支持 L2TP/IPsec 的服务器；如果电脑当前网络不能访问官网（例如需要先连接 VPN），更新会失败但保留 JSON 列表。
- 列表按综合分排序：Ping 40%、速度 35%、会话数 15%、VPN Gate 源排名 10%。加载/在线更新后会并发做快速 ICMP Ping 检查，显示“可达”或“Ping 无响应”。部分中继可能屏蔽 ICMP，因此无响应只表示 Ping 未收到回复，不等同于 L2TP 一定不可用。
- GitHub Actions 的 JSON 备用列表按仓库定时规则更新。时间戳显示 JSON 实际更新时间；公共服务器可能随时离线。
- “打开源网站”会要求输入密码 `2046`，通过后同样打开官方页面 `https://www.vpngate.net/cn/`。这是界面访问门槛，不是强加密；密码硬编码在 EXE 中，能查看/逆向程序的人可能提取。
- 公共志愿者中继的可用性会变化，请勿用于敏感流量。
- EXE 文件、主窗口和系统托盘图标统一使用醒目的蓝底白色 `V` 图标。点击最小化时主窗口隐藏到系统托盘；双击 `V` 可恢复窗口，右键菜单可连接、断开或退出。
- 关闭/退出程序时会尝试断开 VPN 并删除名为 `My VPN` 的用户级配置。如果清理失败，会提示你选择留在程序里重试或仍然退出。
- 此工作区没有 Windows/.NET SDK，无法在这里编译或实测 Windows `.exe`；请在 Windows 上运行构建脚本。源码是完整项目，可本机编译。
