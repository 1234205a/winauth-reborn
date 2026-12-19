# WinAuth Reborn

> Fork 自 [winauth/winauth](https://github.com/winauth/winauth)（原版已于 2019 年停止维护），遵循 GNU GPL v3.0 开源协议。
> 保持与原版 `%APPDATA%\WinAuth\winauth.xml` 配置完全兼容，直接替换运行即可。

**WinAuth Reborn** 是一个持续可用的 Windows 开源两步验证器（RFC 6238 / HOTP / Steam / Battle.net 等）维护分支，重点修复了 Steam 新版交易确认登录接口，并带来高分屏清晰渲染、完整简体中文化以及现代品牌高清图标与智能匹配。

---

## 核心改进（v3.7.0）

### 1. 修复 Steam 交易确认（新协议重写）
- 将已停用的老版 Steam 网页登录流程（`/mobilelogin/dologin`、`GetWGToken`、`mobileconf/conf` HTML）重写为现行 Steam API：
  - `IAuthenticationService/GetPasswordRSAPublicKey/v1/`
  - `IAuthenticationService/BeginAuthSessionViaCredentials/v1/`
  - `IAuthenticationService/UpdateAuthSessionWithSteamGuardCode/v1/`（自动提交手机令牌动态码）
  - `IAuthenticationService/PollAuthSessionStatus/v1/`
  - `IAuthenticationService/GenerateAccessTokenForApp/v1/`（自动刷新 `access_token`，临期续期 `refresh_token`）
- 交易确认列表改用 `mobileconf/getlist` JSON 接口（`m=react`），确认/取消改用 `tag=accept` / `tag=reject` 签名规则，详情页增加摘要卡片降级保护。
- 向后兼容旧版 `winauth.xml`：旧版失效的 `oauthtoken` 自动识别为未登录，不会卡死。
- 日志脱敏：不记录密码、加密密码、`refresh_token`、`access_token` 与 Cookie。

### 2. 高分屏（High-DPI）清晰渲染
- 在 `app.manifest` 中启用 `dpiAware=true` / `dpiAwareness=System` 及 Windows 10/11 兼容性声明。
- 改造 `MetroFramework`（字体、窗体标题栏/边距、按钮、复选框、单选框、下拉框）与主列表 `AuthenticatorListBox`（行高、图标、饼图、命中检测、重命名框），启用 `HighQualityBicubic` 与 `ClearTypeGridFit`。
- 修复 Steam 交易确认窗口在高分屏下底部轮询栏截断、控件重叠的问题，支持窗口缩放自适应排版；主窗口最大尺寸提升至 `3840×2160`。

### 3. 完整简体中文化
- 补全 `strings.zh-CN.resx` 全部 **170 个词条**（相对英文原版 127 个词条 **0 缺失**），涵盖主界面、右键菜单、Steam 交易确认窗口、密钥、恢复代码、导出、检查更新等弹窗。
- 修复 `ResourceForm` 按 `CurrentCulture` 而非 `CurrentUICulture` 读取资源的bug（非中国区域但使用简体中文界面的 Windows 系统也能稳定显示中文）。
- 请求 Steam 社区时自动附带 `Steam_Language=schinese` / `tchinese` Cookie，使 Steam 确认内容优先返回中文。

### 4. 内置 80+ 现代品牌高清图标与智能匹配
- 保留原版经典刷新圆圈图标与游戏老图标风格，同时原地升级 34 个常用默认品牌图标（`48×48` → `96×96`），并将设置齿轮重绘为清晰 `64×64` 矢量图。
- 整合 **80+ 个**开源高清品牌图标（来自 [homarr-labs/dashboard-icons](https://github.com/homarr-labs/dashboard-icons) 等），在右键 **图标** 菜单中按中文分类（`AI 服务`、`社交与通讯`、`游戏平台`、`云服务与开发`、`自托管与工具`、`购物与支付`、`加密货币`、`其他经典图标`）。
- **自动按名称匹配图标**：未手动指定图标（`Skin` 为空）时，会自动根据条目名称匹配品牌图标（优先取括号 `(` 前的服务名，避免被 `(@gmail.com)` 邮箱域名误判）。手动右键选择图标仍拥有最高优先级。
- 自定义导入图标清晰度上限从 `48×48` 提升至 `128×128`，默认打开目录优先指向程序旁的 `icons\` 文件夹。

---

## 使用说明

1. **先备份配置**：运行前建议备份 `%APPDATA%\WinAuth\winauth.xml`。
2. 退出正在运行的旧版 WinAuth（包括系统托盘图标）。
3. 解压发布包，运行 `WinAuth.exe`（需 Windows 自带 .NET Framework 4.5+）。
4. 现有账号、密钥和验证器会直接沿用；如需 Steam 交易确认，右键 Steam 条目选择 **交易确认**，重新登录一次即可保存新会话令牌。

---

## 从源码一键编译（无需安装 Visual Studio）

在 Windows PowerShell 中直接运行仓库根目录的 `build.ps1`：

```powershell
.\build.ps1
```

脚本会自动：
1. 从 NuGet 恢复所需的 7 个依赖包及 `Microsoft.NETFramework.ReferenceAssemblies.net45`（1.0.3）；
2. 调用系统自带的 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe` 与 `csc.exe` 编译 `WinAuth.exe` 以及 `zh-CN` / `de` 多语言卫星程序集；
3. 输出到 `dist\WinAuth\`（可用 `-OutDir` 指定输出目录，`-CleanSymbols` 剔除 `.pdb`/`.xml` 符号文件）。

> **说明**：由于原仓库未包含 C++ 编译生成的 YubiKey 原生 DLL（`WinAuth.YubiKey.x86/x64.dll`），本构建版本未内嵌该原生库，并在加载处添加了安全判空提示。

---

## English Summary

**WinAuth Reborn** is a maintained fork of [winauth/winauth](https://github.com/winauth/winauth) (GPL-3.0), fully compatible with existing `%APPDATA%\WinAuth\winauth.xml` configs:

- **Fixed Steam Trade Confirmations**: Migrated from deprecated `/mobilelogin/dologin` & `GetWGToken` to `IAuthenticationService` + `mobileconf/getlist` JSON + `mobileconf/ajaxop` (`m=react`, `tag=accept`/`reject`).
- **High-DPI Awareness**: System DPI manifest, scaled MetroFramework controls, ClearType & bicubic rendering, and responsive `ShowSteamTradesForm` layout.
- **Complete Simplified Chinese Localization**: 170 localized entries (0 missing vs English), `CurrentUICulture` resource lookup, and `Steam_Language` cookie support.
- **80+ Modern HD Brand Icons & Auto-Matching**: Categorized right-click icon menu, upgraded default brand PNGs, and smart name-based icon auto-matching.
- **One-Command Build without VS**: Run `.\build.ps1` using built-in Windows MSBuild 4.0 and NuGet reference assemblies.

---

## 致谢与协议

- 原项目：[WinAuth](https://github.com/winauth/winauth) by Colin Mackie
- 现代品牌图标库：[homarr-labs/dashboard-icons](https://github.com/homarr-labs/dashboard-icons)
- 许可证：GNU General Public License v3.0（详见 `LICENSE`）
