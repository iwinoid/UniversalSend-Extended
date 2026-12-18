# UniversalSend

UWP 平台的第三方 LocalSend 客户端（Windows 10 Mobile / Windows 10 15063+）。

> **当前分支状态（2026-12-18，WIP）：** 已从旧的 v1/restup 实现迁移到 **LocalSend v2.2 稳定协议**，并接入 **HTTPS/mTLS + 设备自签证书**。全仓审查后完成两轮修复：首轮去死代码与修复（净约 -2055 行），随后按用户决策对齐官方 HTTPS pinning/收藏夹指纹/扫描与 PIN、修复共享（Share Target）、加入简中/英文资源与任务列表 INPC；测试 **127/127**。ARM 包 `1.0.2.10` 已部署到真机 Lumia 950 XL（Win10M 15254.603）并完成启动/TLS/UDP/mTLS 冒烟；**官方 LocalSend ↔ 950 XL 双向 HTTPS 文件传输**在 `1.0.2.7` 上实测通过。**尚未发布**：正式发行者证书/签名与部分功能仍未完成（见下）。

## 这一版做了什么

- **v2.2 协议核心**（`src/UniversalSend.Models/Protocol/`）
  - DTO、`/api/localsend/v2/info`、`register`、`prepare-upload`、`upload`、`cancel`
  - 单一全局接收会话、待确认/活动两阶段、source-IP/session/file-token 绑定
  - PIN 缺失/错误/三次后 429、400/401/403/409/413/422/429/500 状态语义
  - SHA-256 校验（可选字段，提供则验证）、声明大小校验、校验失败重试（最多 3 次）
  - 流式拷贝与增量哈希；HTTP 请求体支持 Content-Length 与 chunked、Expect: 100-continue
  - 纯标准库/C# 的 HTTP/1.1 服务端（替代 restup）+ 发送端
- **HTTPS / mTLS**（默认开启，可在设置里关闭）
  - 首次启动真机本地生成 RSA-2048 自签 X.509 v3 证书（`CN=LocalSend User`，SHA256withRSA；EKU serverAuth+clientAuth），持久化在 App LocalState，不内嵌私钥、不写日志。
  - 服务端：`SslStream` 4.3.2 + TLS 1.2，要求客户端证书；接受任意有效自签证书，再在 `register`/`prepare-upload` 中把声明指纹与该连接的客户端证书 SHA-256 比对（不匹配：register 忽略且仍 200；prepare 返回 403）。
  - 客户端：`Windows.Web.Http.HttpClient` + `HttpBaseProtocolFilter`，按对端 fingerprint 在 TLS 握手阶段校验服务器证书 SHA-256，并使用本机 WinRT 导入的客户端证书（mTLS）。空指纹仅 `/info`、`/register` discovery 可用；prepare/upload/cancel 必须 pin。
  - 协议按当前加密设置二选一（默认 HTTPS，可在设置关闭）；不再自动 HTTP↔HTTPS 降级。收藏夹记录设备指纹并在查询时 pin；旧收藏首次成功查询后自动补写。
  - 设备指纹在 HTTPS 模式下是证书 DER 的 SHA-256（大写 hex）；HTTP 模式仍用持久随机指纹。
- **UWP App 接入**
  - UDP 组播 `224.0.0.167:53317` 发现 + 分阶段扫描：公告/收藏夹优先，1s 内无结果才扫子网（500ms/探测、并发 50）
  - 接收确认页：显示发送方/文件列表，可勾选部分接受或拒绝；接受后直接跳接收页，不再依赖根页事件
  - 快速保存三档：关 / 收藏夹（按收藏设备 IP 自动接受）/ 开（全部自动接受）；已持久化
  - 接收进度、错误/取消状态、历史记录；写入临时文件后提交到接收目录并做安全文件名/去重
  - 发送端准备/上传/取消；PIN 提示；逐文件进度；HTTP 错误不再被吞掉
  - 任务列表实现 INotifyPropertyChanged + UI 线程封送；进度增量更新，不再每次重置 ItemsSource
  - Share Target：共享文件（优先 StorageItems，含文件夹内文件）或文本/链接/图片等 → 送入发送页；保持 ShareOperation 直到发送终态再报告完成/失败
  - 界面文案外提到 `Strings\zh-CN\Resources.resw` 与 `Strings\en-US\Resources.resw`（各 221 键）；常用词采用官方简中/英文文案；任务状态按当前语言显示
  - 默认别名读取手机自定义设备名（`EasClientDeviceInformation.FriendlyName`）；`deviceModel` 读取厂商名（`SystemManufacturer`）；旧默认值自动迁移一次
  - 文本发送/接收为 v2 文件（MIME `text/plain`）；`fileType` 使用 MIME 而非扩展名
  - 诊断日志写到 App `LocalState\runtime.log`（不会记录 token/PIN/私钥；可在 Device Portal 的 LocalAppData→LocalState 查看）
- **工程清理**
  - 移除了对仓库外 restup 的 ProjectReference 与旧 `UniversalSend.Services` 项目
  - 新增 `src/ThirdParty/ThreadPoolShim/`（TLS 所需，小二进制 + 来源说明）；NuGet 包、证书与 shim 均由 README 构建步骤还原
  - 2026-12-18 审查：删除旧 v1 DTO/工具/事件/死控件与旧图标资源；历史记录从 LocalSettings 迁到 `LocalState\history.json`（最多 200 条并释放 FutureAccessList token）；修复 UI 崩溃/竞态、设置项失效、TLS 指纹 fail-open、上传大小上限与失败终态通知等
  - 2026-12-18 晚：按官方对齐 discover/pinned 客户端、收藏夹指纹、扫描参数与 PIN 前置+LRU；同名接收按 `name (N)` 逐个探测并冲突重试；TLS 身份损坏自动备份后原子重建；修复共享

## 已验证 / 尚未完成（重要）

已验证：
- 主机测试 **127/127**：原有 v2.2/HTTP 集成 + 自签证书/PKCS#12 + 上传限制/流式/失败终态/TLS 指纹负例 + PIN 前置/LRU 测试。
- 真机 Lumia 950 XL（Win10M `15254.603` ARM）：ARM Release 包 `1.0.2.10` 部署、启动；`/v2/info` 通过 mTLS 返回证书指纹 `9B94DDF3997EBEDCA11BA35AB8BACE406A217BEB20542D0552F607DFEAA74A05`；运行日志记录 `StartAsync` → TLS 身份复用 → `Server listening ... tls=True` → UDP announce → 局域网设备注册。1.0.2.9 上还验证了历史迁移（6 条旧历史写入 `history.json`）。
- 真机 HTTPS **服务端 mTLS**：主机自签客户端证书握手成功（`mutual=True, Tls12`）→ 200；不带客户端证书没有响应。
- 真机 HTTPS **客户端**：主机临时 HTTPS LocalSend 设备发 announce → 950 XL 通过 WinRT HTTPS 注册，主机看到客户端证书指纹与设备身份一致；随后 950 XL 也成功 HTTPS 注册到 PC 官方 LocalSend 1.19.2（响应中的中文别名 `蛟龙16 Pro` 正确解码）。
- 真机 **UDP 发现**：收到局域网 announce 并完成注册；此前 `GetDataReader()` 后误用 `LoadAsync` 在 Win10M 上抛错的 bug 已修复。局域网中的官方 LocalSend 也已通过 HTTPS 成功向 950 XL 注册。
- **真机完整 HTTPS 传输**：PC 官方 LocalSend → 950 XL 经 HTTPS 发送并保存（runtime.log `Prepare-upload received` → `Accepted incoming upload` → `Upload finished`）；950 XL → PC 官方经 HTTPS 发送成功，官方接收历史出现来自 `Lumia 950xl` 的截图文件（`wp_ss_20261218_0004/0005/0006.png` 等，19:55:51Z）。
- **确认页返回修复经用户复测**：`1.0.2.7` 中接受 → 接收完成 → 点“完成”已能回到接收主页；日志记录 `backstack-before=MainPage>RootPage15063`、导航后 `current=FileReceivingPage`、完成后 `backstack=MainPage>RootPage15063`。

仍未完成：
- **接收端 PIN 设置 UI**（协议/状态机已支持，服务端当前 `pin: null`）。
- 接收文本的展示、download/web-share API；v3/WebRTC（官方 1.19.2 未启用 v3）。
- 真机 `quick save` 自动接受、确认页部分接受/拒绝、取消、校验失败重试、共享文件和文本、英文界面、任务列表进度刷新、收藏夹 pin 等仍需逐项手测（1.0.2.10 仅完成启动/TLS/发现冒烟）。
- 审查剩余：官方式指纹验证页未做；服务端握手/慢客户端超时按“内网不适用”未做；按 IP 连接限额/keepalive 未加；`Tls/*` WinRT 层无主机自动化测试；取消在途上传按官方语义保持不立即中断。
- 发布前：`Package.appxmanifest` 的 `Publisher` 仍是测试签名证书 `CN=Win10MProbe`、`Name` 已改为自己的 `io.github.iwinoid.UniversalSend`；需换正式发行者证书并恢复/确认版本号。
- 证书私钥在 App LocalState 的 PFX 中；PFX 使用 legacy TripleDES/SHA-1 包壳（Win10M 能导入），证书本身为 SHA-256/RSA。固定 PFX 密码不是秘密。
- x86 Debug 测试包还是 1.0.2.0（未包含 TLS）；当前真机验证包是 ARM Release 1.0.2.10。

## 构建

### 环境

- Visual Studio 2019 16.11（UWP workload，.NET Native 1.7）与 Windows 10 SDK **10.0.19041.0**
- 测试需要 .NET SDK 10（`dotnet test`），xUnit / Newtonsoft.Json / `System.Net.Security 4.3.2` 等由 NuGet 还原
- 项目 `TargetPlatformMinVersion` 为 10.0.15063.0；默认 `TargetPlatformVersion` 为 10.0.19041.0

### 主机协议测试

```powershell
cd D:\Documents\proj\Harness\UniversalSend-Extended
dotnet test tests\UniversalSend.Protocol.Tests\UniversalSend.Protocol.Tests.csproj --nologo
```

当前基线：**127/127 通过**。测试项目链接 `src/UniversalSend.Models/Protocol/**/*.cs` 同一份生产源码（外加协议测试），覆盖客户端、回环 HTTP 服务端、router、接收状态机、证书/PKCS#12 生成与上传限制/失败终态/TLS 指纹负例。

### 构建 UWP 测试包

项目默认 `AppxBundle=Never`、`AppxPackageSigningEnabled=False`，所以默认产出未签名 `.appx`，需要外部 `signtool` 签名后才能给设备安装。

> **本机注意：** 仓库位于 `D:\Documents\...` 时，VS2019 的 appx 打包阶段可能把输出 DLL 当成 Internet/受限区域文件并报 `MSB3821`。源码留在本仓库，构建时复制到 `Documents` 之外的普通目录即可：

```powershell
$repo  = 'D:\Documents\proj\Harness\UniversalSend-Extended'
$build = 'D:\DSH-Win10M-Lab\build\UniversalSend-Extended'
robocopy $repo $build /E /XD .git bin obj

$msb = 'D:\Program Files\VS2019\MSBuild\Current\Bin\MSBuild.exe'
Push-Location $build
& $msb 'src\UniversalSend\UniversalSend.csproj' /t:Restore /p:RestorePackagesPath='D:\DSH-Win10M-Lab\us-packages' /nologo
# x86 Debug（模拟器用；当前仓库里的旧包尚未包含最新改动，需自行重建）
& $msb 'src\UniversalSend\UniversalSend.csproj' /t:Build /p:Configuration=Debug /p:Platform=x86 /p:RestorePackagesPath='D:\DSH-Win10M-Lab\us-packages' /nologo
# ARM Release（Lumia 950 XL 用，当前验证版本）
& $msb 'src\UniversalSend\UniversalSend.csproj' /t:Build /p:Configuration=Release /p:Platform=ARM /p:RestorePackagesPath='D:\DSH-Win10M-Lab\us-packages' /nologo
Pop-Location
```

TLS 依赖已写进项目：`System.Net.Security 4.3.2`、`System.Security.Principal.Windows 4.3.0`、`System.Threading 4.3.0`、`System.Threading.ThreadPool 4.3.0`；由于 legacy UWP 的 RID 资产问题，`System.Net.Security.dll` 的 Windows 实现和 `ThreadPoolShim` 作为 Content 拷入 Appx。`src/ThirdParty/ThreadPoolShim/README.md` 说明了 shim 的来源/身份。

包输出在 `src\UniversalSend\AppPackages\...`（依赖在 `Dependencies\<arch>`）。签名证书 Subject 必须等于 `Package.appxmanifest` 的 `Publisher`。当前实验签名：证书 Subject `CN=Win10MProbe`（当前用户代码签名证书），**发布前应换成正式证书并修正 Publisher**。

实验室里当前已签名的包（不属于源码）：
- 最新真机：`D:\DSH-Win10M-Lab\signed\UniversalSend_1.0.2.10_ARM-signed.appx`
- 旧 x86：`D:\DSH-Win10M-Lab\signed\UniversalSend_1.0.2.0_x86_Debug-signed.appx`

## 代码结构

| 路径 | 作用 |
| --- | --- |
| `src/UniversalSend.Models/Protocol/` | 纯 C# v2.2 协议核心：DTO、接收状态机、流式 IO、HTTP 服务端、客户端接口/实现、路由、DER/X.509/PKCS#12 身份生成；同源被测试项目链接 |
| `src/UniversalSend.Models/Tls/` | UWP HTTPS：`TlsDeviceContext`（身份加载/持久化/WinRT 证书导入）、`WinRtLocalSendV2Client`（Windows.Web.Http mTLS+指纹校验）、HTTP/HTTPS 分发客户端 |
| `src/UniversalSend.Models/LocalSendRuntime.cs` | UWP 宿主：服务启停、UDP 发现、接收确认、文件目标、历史记录、设置/指纹、诊断日志 |
| `src/UniversalSend.Models/History.cs` / `Favorite.cs` | 历史文件持久化与收藏夹数据；保持旧设置/JSON 兼容 |
| `src/UniversalSend.Models/Tasks/SendTask.cs` | 发送任务与 v2.2 prepare/upload/cancel 编排 |
| `src/UniversalSend.Models/Tasks/TaskChangeNotifier.cs` | 任务属性变更到 UI Dispatcher 的通知辅助 |
| `src/UniversalSend/ShareOperationSession.cs` | Share Target 生命周期（ReportStarted/DataRetrieved/Completed/Error） |
| `src/UniversalSend/Views/` | 原有 UWP 页面；`ConfirmReceiptPage`、`FileReceivingPage`、`FileSendingPage` 已接新协议 |
| `src/UniversalSend.Models/ReceiveManager.cs` | 快速保存模式（Off/Favorites/On）与会话辅助 |
| `src/UniversalSend/Controls/QuickSaveOptionsControl.xaml(.cs)` | 接收页快速保存三档控件（持久化） |
| `tests/UniversalSend.Protocol.Tests/` | net10 xUnit 主机测试 |

## 外部参考（不是构建依赖）

以下目录是开发时拉取的只读参考，克隆仓库本身不依赖它们：
- `..\localsend-protocol` — 官方 v2.2 规范与 v3 时序图
- `..\localsend-reference` — 官方 LocalSend 1.19.2+67 源码快照
- `..\restup` — 旧实现依赖，**已不再使用**

## 已知问题/下一步

1. 在 1.0.2.10 真机上逐项验证：共享文件/文本、简中/英文、任务列表进度与 INPC、收藏夹指纹 pin、扫描分阶段、手动发送、快速保存/取消/校验重试；有问题保留 `runtime.log`。
2. 接收 PIN 设置 UI、官方式指纹验证页、恢复文本/历史展示、download API。
3. 可选加固：按官方 64/8 连接限额 + keepalive、服务端慢客户端超时（用户判断内网不适用）、TLS WinRT 层自动化测试。
4. 清理测试期临时目录、主机 TlsProbe 安装/测试证书信任与测试改写（实验室 `ls-https-harness` 等）；PC 官方 `flutter.ls_https` 本次被改为 `true`（可保留或恢复）。
5. 发布前换正式代码签名证书、恢复正式 Publisher、按需更新包名/版本号，更新屏/图标/发布说明，并重建 x86 包。

## 原项目

UniversalSend-Extended 基于 [Pigeon-Ming/UniversalSend](https://github.com/Pigeon-Ming/UniversalSend)（UWP 第三方 LocalSend 客户端，原实现为 v1 + restup）。协议参考 [localsend/protocol](https://github.com/localsend/protocol)，官方实现参考 [localsend/localsend](https://github.com/localsend/localsend)。
