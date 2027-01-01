# 构建与验证 / Build and verification

v1.6.0 支持 Windows x64 管理器一键安装：预编译 DLL 从本机 BepInEx/config/Overcooked2RecipeViewer-assets 读取，缺失时使用随包的官方 Python 运行时异步生成素材。UI、布局、历史和导出核心逻辑不变。

## Windows 本地构建

需已合法安装 Overcooked! 2（本工具的离线解析针对 Unity 2017.4.8f1 / Windows 资源格式）、BepInEx 5，.NET SDK 8，Python 3.12（或有对应 BC7 解码器 wheel 的版本）。所有游戏资源和程序集由**当前电脑**已有安装读取；不会下载或修改游戏、不会复制到公开 Git 仓库。DIY 自定义关卡仅在本机安装且资源可解析时纳入。构建期 Python 依赖仅为 `texture2ddecoder` MIT（DIY BC7 解码）与 Pillow（透明边界/画布处理），无需额外 API 或联网运行游戏。

在仓库根目录执行 PowerShell，先在 Python 3.12 环境安装构建依赖（不编入插件）：

~~~powershell
py -3.12 -m venv .venv
.\.venv\Scripts\python.exe -m pip install --only-binary=:all: -r tools\requirements.txt
$game = 'D:\SteamLibrary\steamapps\common\Overcooked! 2' # 改为你的实际游戏目录
.\tools\Prepare-Assets.ps1 -GameDir $game -AssetPython '.\.venv\Scripts\python.exe'
dotnet build .\src\RecipeViewer.csproj -c Release "-p:GameDir=$game"
~~~

也可使用现有 Python 环境，或者通过 `-ImagePython` 指定另一已有 Pillow 的 Python。素材准备对游戏安装只读；先生成至忽略追踪的 `.local-assets`，验证通过再生成 `src/Assets`、`tests/alpha-bounds.csv`。更新素材请使用 `-Refresh`（原生成内容保存至本次本地临时目录的 previous-assets）。若游戏版本不匹配、缺少某真实菜谱的素材或解码失败，脚本明确失败，不猜测、不生成伪造图标。

生成的插件：`src/bin/Release/net35/Overcooked2RecipeViewer.dll`。此 DLL 不包含游戏图像或元数据。**不要上传或再分发生成的游戏素材或包含素材的 HTML 导出文件**。游戏和其他第三方内容的权利归其各自权利人，AGPL-3.0-only 许可证仅适用于本仓库合法源码。

完整退出游戏，备份现有插件 DLL 到 BepInEx/plugins 之外（保留配置和历史），将生成的 src/Assets 文件夹复制为 BepInEx/config/Overcooked2RecipeViewer-assets，再将生成 DLL 拷贝到游戏 `BepInEx/plugins`，保证 GUID `io.github.overcooked2.recipepreview` 只有一份。游戏插件加载失败时退出游戏并还原原 DLL。

## 验证

~~~powershell
dotnet run --project .\tests\Tests.csproj -c Release "-p:GameDir=$game" -- (Get-Location).Path $game --smoke
~~~

以上 smoke 验证适用一般可提取安装。完整回归使用开发参考安装：204 个可解析关卡、222 阶段、286 个菜谱（含已合法安装的 DIY 资源），该参考数据**不随仓库分发**。若你恰有同样的安装，可执行：

~~~powershell
dotnet run --project .\tests\Tests.csproj -c Release "-p:GameDir=$game" -- (Get-Location).Path $game
~~~

本次公开版已从干净源码重新读取真实安装：204 个关卡、286 个菜谱、272 张图卡画布尺寸与参考版逐项一致、本机金币一致；Release 编译 0 错误、0 警告，8 项 smoke 与 514 项参考回归检查通过。未启动游戏。回归的真实本地预览和导出物只写入 `dist/validation`（忽略追踪）；游戏内真实交互、原生另存窗口与剪贴板需自行实测。此源码构建流程不启动游戏、不安装插件、不连接任何服务器。安装包已验证可从真实游戏安装生成资源并部署至独立测试目录；未改动实际游戏安装。


发布构建：在本仓库运行 `./Build-Release.ps1 -GameDir $game`，生成不含游戏素材的 DLL 和安装 ZIP。安装程序从玩家本机合法安装中读取资源，生成后复制到本地 config 子目录，并在游戏关闭时替换 DLL。此手动安装包不包含 Python、BepInEx 或原版游戏素材。

## 管理器发行 ZIP

从 [第三方声明](THIRD-PARTY.md) 所列官方来源获取三个固定版本的发行文件，保留原文件名并放在一个本地目录。运行以下打包命令；脚本核对每个归档 SHA-256。

~~~powershell
py -3.13 tools/pack_modhub.py --runtime .local-assets/modhub-runtime --dll src/bin/Release/net35/Overcooked2RecipeViewer.dll --out dist/Overcooked2RecipeViewer-v1.6.0-modhub.zip
~~~

ZIP 顶层只有 BepInEx 目录，插件 DLL 在 plugins 下；Python 和素材生成工具在 RecipeViewer-runtime 下。运行时无网络安装，不需要额外 Python，不修改游戏资源。首次提取期间游戏仍可继续游玩，失败后按 Insert 重试。若在首次资源准备期间已开始对局，历史记录从后续对局开始完整采集。生成的素材位于 config，管理器更新或卸载不会删除其他配置和历史。
