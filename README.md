# 白露桌宠 · Windows x64

一个轻量的个人桌面宠物。白露会在桌面上走动、贴边探头、趴在屏幕底边、打盹和换表情。它不是 OpenAI 官方产品，不读取你的桌面内容、ChatGPT 历史、Codex 数据或浏览器 Cookie。

## 第一次使用

1. 用 Windows 10/11 x64 双击 `.msi` 安装；无需 Python、Node.js 或管理员权限。系统需要 .NET Framework 4.8（或更新兼容版本）。安装包未做 Authenticode 签名，Windows 可能显示未知发布者。
2. 从开始菜单启动 **白露桌宠**。拖动白露可以换位置；**单击**换表情或叫醒，**双击**打开聊天，**右键**打开动作菜单。托盘左键会把她召回鼠标附近。右键菜单有「出去走走」「躲起来」和自动溜达开关。
3. **个人版**安装包自带图示的七张透明原图，离线可用。**公开版**不带社区美术，最初显示原创云朵。在「外观皮肤」选「从原项目下载」即可按个人非商业许可导入，或导入本机的 `reference-skin.zip`。默认在显示时减淡紫色，取消勾选恢复原色，不改源文件。

## 登录和聊天

在「账号与连接」三选一，选择支持文本的模型后点「测试连接」。收到真正的模型回复才算通过，不用把密码或密钥发给别人。

| 方式 | 怎样配置 |
| --- | --- |
| ChatGPT 套餐 | 点「使用 ChatGPT 继续」，在 OpenAI 官方页面登录并授权使用套餐。回到程序获取当前账号可用的模型，测试连接。账号、工作区或地区未获授权时，可改用 API 或网关。 |
| OpenAI API | 填 **OpenAI API 项目密钥**，选模型，用 Responses 接口。ChatGPT 套餐和 API 用量是独立的。 |
| 自定义网关 | 填 OpenAI 兼容 Base URL（如 `https://你的网关/v1`）、该网关的 Bearer Token/API Key 与模型 ID。无认证本机网关可留空；远端只允许 HTTPS，默认使用 Chat Completions，支持切换到 Responses。有些网关不提供模型列表，可手填 ID。未提供厂商专属网页登录。 |

ChatGPT 授权只发往 OpenAI 官方接口。API 与网关使用各自的凭据，HTTPS 请求不会跟随重定向转发密钥。密钥与 OAuth 凭据经 Windows DPAPI 加密存放在 `%LOCALAPPDATA%\BailuPet\account.bin`；仅用于当前 Windows 用户。对话不落盘，关闭程序后清除；发送时文本会交给当前选中的服务。连通测试可能消耗该服务的用量。切换账号或连接方式时清空对话上下文。

## 升级与卸载

- 默认仓库：`yyt315/longniang`。已发布匹配的正式 Release 后，可在「版本更新」检查并下载；也能开启/关闭启动时自动检查。没有 Release 时仍可使用桌宠。
- 程序检查 GitHub 返回的下载来源、文件大小和 SHA-256，也检查 MSI 产品升级 ID 和版本。下载后由你确认安装。只使用你信任的公开仓库，SHA-256 不等同于作者数字签名。
- 也可以先退出白露，再直接双击可信的较新 MSI 覆盖安装，两种方式都保留皮肤、配置和登录。卸载请用 Windows「已安装的应用」。若要清除账号数据，先断开 ChatGPT，退出程序，再手动处理 `%LOCALAPPDATA%\BailuPet`。不要分享这个数据目录。

## 构建和发布

在 Windows x64 的 PowerShell 中运行 `./build.ps1 -RunTests`。构建脚本使用系统 C# 编译器及固定版本和 SHA-256 的 WiX，生成到 `dist/`；`assets/original-skin/` 存在时默认构建个人版。`./build.ps1 -Public -RunTests` 始终不带美术。也可以用 `-WixDir` 指向已解压的 WiX 3.14.1。

GitHub Actions 在推送与 `VERSION` 一致的 `vX.Y.Z` 标签时构建公开 MSI，发布正式 Release，附件名固定为 `Bailu-X.Y.Z-x64.msi`。也可将本地生成的公开 MSI 手动上传到匹配标签的正式 Release。只上传公开构建；**不要上传个人版 MSI、带原图的本机源码包、账号或密钥**。发布流程会拒绝带 `assets/original-skin/` 的公开仓库工作树。

## 来源

- 桌面交互灵感来自 [Codex 白龙桌宠](https://github.com/Wunsch2048/codex-bailong-desktop-pet)。
- 形象和动作参考 [白饭鱼 & 小龙女](https://github.com/3108944309zpc-ctrl/baifanyu-xiaolongnv)。七张原画属于社区同人创作，不包含在本项目的 MIT 代码许可内，见 [素材说明](assets/README.md)。
- ChatGPT 套餐连接使用 [OpenAI 官方面向本地开源应用的授权流程](https://developers.openai.com/siwc/token-sharing-open-source)。
