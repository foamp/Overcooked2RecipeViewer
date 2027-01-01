# Overcooked2RecipeViewer / 菜谱查看器 v1.5.7 (source edition)

A BepInEx 5 mod for Overcooked! 2 that displays the recipes available in a level.
这是 v1.5.7 的**公开源码版**，在原 v0.9.0 仓库历史之上继续开发。公开仓库不附带游戏原版图片、游戏资源、游戏/第三方程序集、旧 DLL、个人配置或二进制发布包。原 v0.8.3 与 v0.9.0 标签仍可查阅。

本版对应本地开发提交 `c90e3f443fe7007c55206f63b0a0cc1d99c8262a`。公开提交不是同一 Git 根历史：插件运行时代码保留，构建与素材准备改为可在用户自己游戏安装中再生成。由于生成资源随安装内容变化，DLL 哈希不要求与某台机器的发布 DLL 相同。

## 功能

- Insert 打开/关闭；Esc 优先取消拖动或收起展开工具栏。
- 当前关卡识别、全部关卡目录、收藏，分类排序，原版订单/新版图卡，60%–100% 独立卡片尺寸和四种界面主题。
- 跨行拖拽、整行拖动、自动滚动、每行张数、弹簧式让位和落位保存；布局撤销、保存与导入旧方案。
- 全屏导出分享预览：背景、样式、分辨率、PNG/HTML、直接复制到剪贴板、Windows 另存为及备用手动路径。
- 本机对局历史、原始出单顺序、搜索与复制；不改变游戏出菜机制。
- v1.5.7 调整为文字导航、独立主分享按钮、轻量分组命令栏；排序/布局工具按需展开，默认卡片可见区域比 1.5.6 多 68 个逻辑像素。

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

生成的插件：`src/bin/Release/net35/Overcooked2RecipeViewer.dll`。此 DLL 会嵌入由本机合法安装产生的图像与元数据，供本机离线使用，**不要上传或再分发生成的游戏素材、包含素材的 DLL 或 HTML 导出文件**。游戏和其他第三方内容的权利归其各自权利人，MIT 许可证仅适用于本仓库合法源码。

完整退出游戏，备份现有插件 DLL 到 BepInEx/plugins 之外（保留配置和历史），将生成 DLL 拷贝到游戏 `BepInEx/plugins`，保证 GUID `io.github.overcooked2.recipepreview` 只有一份。游戏插件加载失败时退出游戏并还原原 DLL。

## 验证

~~~powershell
dotnet run --project .\tests\Tests.csproj -c Release "-p:GameDir=$game" -- (Get-Location).Path $game --smoke
~~~

以上 smoke 验证适用一般可提取安装。完整回归使用开发参考安装：204 个可解析关卡、222 阶段、286 个菜谱（含已合法安装的 DIY 资源），该参考数据**不随仓库分发**。若你恰有同样的安装，可执行：

~~~powershell
dotnet run --project .\tests\Tests.csproj -c Release "-p:GameDir=$game" -- (Get-Location).Path $game
~~~

本次公开版已从干净源码重新读取真实安装：204 个关卡、286 个菜谱、272 张图卡画布尺寸与参考版逐项一致、本机金币一致；Release 编译 0 错误、0 警告，8 项 smoke 与 508 项参考回归检查通过。未启动游戏。回归的真实本地预览和导出物只写入 `dist/validation`（忽略追踪）；游戏内真实交互、原生另存窗口与剪贴板需自行实测。此源码构建流程不启动游戏、不安装插件、不连接任何服务器。独立安装器及其历史二进制测试包不随公开源码版发布，安装请遵循上方手动步骤。

## License

MIT，保留原仓库 LICENSE。素材生成脚本仅供合法持有的本地游戏数据使用，第三方依赖各自许可证适用。非官方插件，与游戏开发商无关联。
