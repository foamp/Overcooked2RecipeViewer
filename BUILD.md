# 构建与验证

本项目为 BepInEx 5、Unity 2017 Mono 的 net35 DLL。只需要 Windows、.NET SDK 8 及合法安装的 Overcooked! 2 和 BepInEx 5。不需要 Python 或其他外部运行库。

~~~powershell
$game = 'D:\SteamLibrary\steamapps\common\Overcooked! 2'
dotnet build .\src\RecipeViewer.csproj -c Release "-p:GameDir=$game"
.\Build-Release.ps1 -GameDir $game
~~~

生成的 DLL 位于 src/bin/Release/net35，管理器兼容 ZIP 顶层仅 BepInEx/plugins/Overcooked2RecipeViewer.dll。安装后首次启动后台提取本机资源，后续验证并复用缓存。不包含游戏原始素材；完整对应源码以 Release 标签为准，第三方说明见 THIRD-PARTY.md。

## 开发验证

~~~powershell
dotnet run --project tests\Tests.csproj -c Release "-p:GameDir=$game" -- (Get-Location).Path $game --smoke
dotnet run --project tests\Tests.csproj -c Release "-p:GameDir=$game" -- (Get-Location).Path $game --managed-regression
dotnet run --project tests\Tests.csproj -c Release "-p:GameDir=$game" -- (Get-Location).Path $game
~~~

Smoke 适用一般安装，完整参考回归要求本机参考安装的 204 关、222 阶段、286 菜谱。测试仅在项目本地生成和读取数据，不改游戏安装。已有经过验证的旧版 src/Assets 参考素材不会覆盖；没有参考时从玩家自己的游戏生成。若和旧版参考比对，使用 --managed-regression 检查目录、卡片结构及 RGBA 像素，并检查缓存复用、损坏恢复和失败升级保留。开发参考素材与测试导出不会提交仓库。

首次加载期间不会阻塞游戏输入。资源会在 BepInEx/config/Overcooked2RecipeViewer-assets 内本地生成；失败后按 Insert 重试，保留此前完整缓存。如果资源尚未准备好就开始对局，完整历史记录从后续对局开始。游戏更新时根据本机资源元数据检测缓存变化及重新提取，其他配置不动。
