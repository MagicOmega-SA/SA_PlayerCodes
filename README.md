# SA_PlayerCodes

《心灵终结》玩家识别码监视工具。从 `Client\client.log` 识别玩家 ID 和机器码，自动去重并保存到本地。

- 「全部记录」在打开时加载一次，之后点击「刷新」更新。
- 白名单和黑名单支持按 ID 或机器码匹配，可添加、移除、转移和编辑备注。
- 「我的房间」实时显示自建 CnCNet 房间内的名单命中情况，发现黑名单玩家时可发出 Windows 通知。

## 使用

1. 从 [Releases](https://github.com/MagicOmega-SA/SA_PlayerCodes/releases) 下载 `SA_PlayerCodes.nolog.GUI.exe` 和 `SA_PlayerCodes.nolog.dll`，放在游戏根目录并双击 EXE。也可以在心灵终结管理器里打开「玩家识别码监视」。
2. 监测其他客户端时，在 PowerShell 中指定日志路径。

   ```powershell
   .\SA_PlayerCodes.nolog.GUI.exe 'D:\Mental Omega\Client\client.log'
   ```

玩家记录和名单默认保存在日志所在目录的 `SA_PlayerCodes.tsv` 和 `SA_PlayerCodes.tsv.lists.tsv`。

## 构建

在 Windows 上安装 .NET 8 SDK 后运行 `.\Build-Plugin.ps1`。构建产物位于 `dist`。

## 许可证

本项目采用 [MIT 许可证](LICENSE)。
