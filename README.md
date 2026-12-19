# WinAuth Reborn

**简体中文** | [English](README.en.md)

[![Latest Release](https://img.shields.io/github/v/release/1234205a/winauth-reborn?label=Release)](https://github.com/1234205a/winauth-reborn/releases/latest)
[![License: GPL-3.0](https://img.shields.io/badge/License-GPL%20v3.0-blue.svg)](LICENSE)
[![Platform](https://img.shields.io/badge/Platform-Windows%20(.NET%204.5%2B)-0078D4.svg)](https://dotnet.microsoft.com/)

原版 [WinAuth](https://github.com/winauth/winauth) 自 2019 年停止维护后，Steam 停用了旧的登录接口导致交易确认失效，在高分屏下界面也一直模糊发虚。因为自己日常一直在用 WinAuth，索性把 Steam 交易确认协议重写了一遍，顺便修好了高分屏渲染、补全了简体中文，并加上了现代品牌高清图标与自动匹配。如果你也在找还能正常用的 WinAuth，可以直接拿去用。

> **[前往 Releases 下载最新版（WinAuth Reborn v3.7.0）](https://github.com/1234205a/winauth-reborn/releases/latest)**

---

## WinAuth 是什么？

**WinAuth** 是一款经典的开源、免安装 Windows 桌面两步验证器（2FA Authenticator），不需要掏出手机，直接在电脑上统一管理和生成各类账号的动态验证码。

- **绿色开源、纯本地存储**：无安装器、不依赖任何第三方云服务，所有密钥仅加密保存在你的电脑本地，源码完全公开可审计。
- **广泛的协议与平台支持**：兼容通用 RFC 6238（TOTP，如 Google / Microsoft / GitHub / Cloudflare / 各类网站与交易所）和 HOTP 计数器令牌，同时原生支持 **Steam（动态码 + 交易/市场确认）**、Battle.net（战网）、Guild Wars 2、Trion / Glyph、RuneScape、SWTOR 等游戏平台。
- **高效的桌面操作体验**：同屏管理多个验证器，支持按需点击显示或自动刷新、双击一键复制、全局快捷键绑定（弹通知 / 复制到剪贴板 / 自动输入到指定窗口）。
- **多重加密与便携模式**：支持主密码加密、绑定当前 Windows 账号或本机硬件、单条验证器独立加密保护；支持便携模式及标准 `otpauth://`（KeyUriFormat）批量导入导出。

---

## 为什么有 WinAuth Reborn？（v3.7.0 改进）

- **Steam 交易确认恢复可用**：兼容 Steam 现行认证与确认接口，支持重新登录、自动刷新会话、拉取市场/交易确认并批准或取消。
- **高分屏清晰渲染**：启用系统 DPI 感知，重做主列表和弹窗排版，修复交易确认窗口底部栏被裁切的问题，文字和图标不再发糊。
- **完整简体中文化**：补全全部 170 条简体中文词条（相对英文 0 缺失），覆盖交易确认、密钥、恢复代码、导出、更新等弹窗，并让 Steam 确认页优先返回中文。
- **80+ 现代品牌高清图标与自动匹配**：按中文分类内置 AI、社交、游戏、云服务、自托管与支付等常用品牌图标；未手动指定图标时会按名称自动匹配（不会把括号里的 `@gmail.com` 误判成 Gmail），自定义导入清晰度提升到 `128×128`。
- **无缝替换原版**：继续使用 `%APPDATA%\WinAuth\winauth.xml`，所有已有账号、密钥和验证器直接沿用，无需重新绑定。

---

## 快速开始

1. **先备份配置**：把 `%APPDATA%\WinAuth\winauth.xml` 复制一份留作备份。
2. **退出旧版**：完全退出正在运行的旧版 WinAuth（包括右下角系统托盘图标）。
3. **解压运行**：从 [Releases](https://github.com/1234205a/winauth-reborn/releases/latest) 下载 `WinAuth-Reborn-3.7.0-win.zip` 并解压，双击 `WinAuth.exe` 即可（Release 压缩包内已附带 `icons\` 128×128 独立高清图标包）。

> 首次在新版中使用 Steam 交易确认时，右键 Steam 条目选择 **交易确认**，重新登录一次即可保存新会话令牌。

---

## 常见问题（FAQ）

**会不会触发 Steam 交易冷却？**
不会。这里只是更换了客户端和 Steam 网页确认接口，完全沿用你原有的 `shared_secret` / `identity_secret` / `device_id`，不会解绑或重置令牌。

**数据安全吗？会上传到第三方服务器吗？**
不会。所有密钥和配置依然只加密保存在你本地的 `%APPDATA%\WinAuth\winauth.xml` 中。网络请求仅发往 Steam 官方接口（用于同步时间与交易确认），且本地日志已脱敏，不会记录密码、Token 或 Cookie。

**为什么 Windows Defender 或杀毒软件有时会提示？**
因为这是个人维护的开源编译包，没有购买商业代码签名证书。所有源码完全公开在当前仓库，不放心的话可以用下面的 `build.ps1` 一键自行编译。

---

## 已知限制

- 本次重写仅针对**已有 Steam 令牌的交易确认**（登录、刷新、拉取列表、确认/取消），**未重写**“首次全新绑定 Steam 令牌（Enroll）”流程。
- 原版仓库未包含 C++ 编译生成的 YubiKey 原生 DLL（`WinAuth.YubiKey.x86/x64.dll`），因此本发行版未内嵌该原生库，加载时已加入安全判空提示。

---

## 从源码一键编译（无需 Visual Studio）

在 Windows PowerShell 中直接运行仓库根目录的 `build.ps1`：

```powershell
.\build.ps1
```

脚本会自动：
1. 从 NuGet 恢复所需的 7 个依赖包及 `Microsoft.NETFramework.ReferenceAssemblies.net45`（1.0.3）；
2. 调用 Windows 自带的 `MSBuild.exe`（v4.0.30319）与 `csc.exe` 编译 `WinAuth.exe` 以及 `zh-CN` / `de` 卫星程序集；
3. 输出到 `dist\WinAuth\`（可用 `-OutDir` 指定路径，`-CleanSymbols` 剔除 `.pdb` / `.xml` 符号文件）。

---

<details>
<summary><strong>展开查看协议与界面技术改动细节</strong></summary>

### Steam 新协议（`Authenticator/SteamClient.cs`）
- 将已停用的 `/mobilelogin/dologin`、`GetWGToken`、`mobileconf/conf` HTML 流程替换为：
  - `IAuthenticationService/GetPasswordRSAPublicKey/v1/`
  - `IAuthenticationService/BeginAuthSessionViaCredentials/v1/`
  - `IAuthenticationService/UpdateAuthSessionWithSteamGuardCode/v1/`
  - `IAuthenticationService/PollAuthSessionStatus/v1/`
  - `IAuthenticationService/GenerateAccessTokenForApp/v1/`（自动刷新 `access_token`，临期尝试续期 `refresh_token`）
- 交易确认改用 `mobileconf/getlist` JSON 接口（`m=react`）与 `mobileconf/ajaxop`（`tag=accept` / `tag=reject`），详情页增加摘要卡片降级保护。
- 向后兼容旧 `winauth.xml`：遗留失效的 `oauthtoken` 会自动判为未登录，不会卡死。
- 会话 Cookie 随当前界面语言自动附带 `Steam_Language=schinese` / `tchinese` / `english`。

### High-DPI 与排版
- `WinAuth/Properties/app.manifest`：启用 `dpiAware=true` / `dpiAwareness=System` 与 Windows 10/11 兼容性声明。
- `MetroFramework`：按 DPI 动态缩放字体、窗体标题栏/边距、按钮、复选框、单选框与下拉框箭头。
- `AuthenticatorListBox`：按 DPI 缩放行高、图标、进度饼图、点击命中区域与重命名框，启用 `HighQualityBicubic` 与 `ClearTypeGridFit`（保留原版 `48×48` 刷新圆圈图标）。
- `ShowSteamTradesForm`：重写动态布局 `LayoutControlsForDpi()`，关闭外层多余滚动条，解决高分屏底部轮询栏裁切与控件重叠。

### 图标与本地化
- `WinAuth/Resources/strings.zh-CN.resx`：补全 170 条词条（相对英文 127 条 0 缺失）。
- `WinAuth/ResourceForm.cs`：修复读取资源时误用 `CurrentCulture` 的问题，改为 `CurrentUICulture`。
- `WinAuth/WinAuthAuthenticator.cs`：增加 `ResolveAutoIconByName()`，按条目括号前的服务名优先匹配品牌图标。
- `WinAuth/Resources/`：原地升级 34 个常用默认品牌图标（`48×48` → `96×96`），重绘 `64×64` 矢量设置齿轮，并内嵌 80+ 现代品牌高清 PNG（右键菜单一级中文分类）。

</details>

---

## 致谢与协议

- 原项目：[WinAuth](https://github.com/winauth/winauth) by Colin Mackie
- 现代品牌图标来源：[homarr-labs/dashboard-icons](https://github.com/homarr-labs/dashboard-icons)
- 开源协议：[GNU General Public License v3.0](LICENSE)
