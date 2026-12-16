# 社区美术与个人版

- 上游：[白饭鱼 & 小龙女](https://github.com/3108944309zpc-ctrl/baifanyu-xiaolongnv/tree/6101706b979b509b9df4d1bdaaade6ae0538cdb6)，固定提交 `6101706b979b509b9df4d1bdaaade6ae0538cdb6`。
- 大肥鱼的角色、美术和交互原作者为 [LIN428924379](https://github.com/LIN428924379)；小龙女来自衍生版。见上游 README 的作者及素材说明。
- 上游 [LICENSE](https://github.com/3108944309zpc-ctrl/baifanyu-xiaolongnv/blob/6101706b979b509b9df4d1bdaaade6ae0538cdb6/LICENSE) 将美术排除在 MIT 代码许可之外，仅允许个人非商业使用。本仓库和公开安装包不包含这些美术。请勿重新公开上传个人版安装包或其中的素材。
- 公开版中，用户可主动选择「小龙女 · 白露」或「大肥鱼 · 女仆装」。确认后从上游固定提交下载该套七张原图，逐张校验尺寸及 SHA-256，全部成功后才写入本机缓存。缓存按当前 Windows 用户用 DPAPI 加密，分别存放在 `%LOCALAPPDATA%\BailuPet\art-dragon.bin` 和 `art-whale-maid.bin`。重启后无需联网；文件缺失或校验失败时可重新下载。饭盆头只临时载入，不写缓存。
- 个人版的 `BailuPet.exe` 内嵌三套表情图的原件和高清处理版本，不随安装目录散发 PNG 或 ZIP。高清版本为对原画的放大和透明边缘优化，不是另一个角色或重画的立绘。

本地构建若已取得授权并备齐对应校验值的文件，龙娘 PNG 放在 `assets/original-skin/`，其高清图在 `hd/`；大肥鱼在 `assets/original-skin/whale/maid/` 和 `assets/original-skin/whale/basin/`，各自带 `hd/`。构建完成后可由可信个人安装包中的宿主复用资源，无需保留散图。此树已纳入 `.gitignore`，不得提交。
