# Unity2021-MCP 安装包

此包包含 Unity 2021.3 编辑器的 MCP 连接、Timeline 和 UI 动画工具。

## 快速连接

1. 安装 .NET 9 SDK。
2. 在 Unity 选择 **Tools > MCP Hub > MCP Plugin > Build and Start**。
3. 打开 **Window > MCP Hub > MCP Main Window**。在 **MCP Connection** 窗口查看 **Server URL** 和连接状态。默认地址为 **http://localhost:60606**。如果尚未连接，点击 **Connect**。
4. 在支持 HTTP MCP 的外部客户端配置 **http://localhost:60606/mcp**。使用自定义端口时，将两个地址的端口一起修改。

## 工具

- **Timeline** 可定位资产、检查轨道和片段、移动轨道到组并校验 Timeline。
- **UI 动画** 可搜索片段、调整节奏与缓动、编辑关键帧，也可通过 **Window > UI 动画节奏** 操作。

完整说明见 [项目首页](https://github.com/0215eleven/Unity2021-MCP)。本包基于 [MiAO MCP for Unity](https://github.com/MiAO-AI-Lab/MiAO-MCP-for-Unity)，保留 [LICENSE](LICENSE) 和 [NOTICE](NOTICE)。
