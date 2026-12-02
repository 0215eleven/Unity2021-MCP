# MiAO Unity MCP

适用于 Unity 2021.3 的 MiAO Unity MCP 改造版。在同一个 Unity 包内提供 MCP 服务、Timeline 工具和 UI 动画工具。

## 安装

1. 安装 .NET 9 SDK，并确认 Unity 能找到 dotnet 命令。
2. 在 Unity 的 Package Manager 中选择 **Add package from git URL**，粘贴下面的地址。

       https://github.com/0215eleven/Unity2021-MCP.git?path=/Packages/com.miao.mcp

   也可以把仓库的 Packages/com.miao.mcp 目录复制到 Unity 工程的 Packages 目录。安装前请移除旧版 com.miao.mcp 以及原来单独安装的 Timeline 和 UI 动画扩展，避免程序集重复。
3. 在 **Window > MCP Hub > MCP Main Window** 启动或连接服务。HTTP 客户端可连接 **http://localhost:60606/mcp**，实际端口以 Unity 窗口为准。

## 工具

- **Timeline** 支持从 Timeline 资产或带有 PlayableDirector 的预制件解析目标，检查轨道和片段，将轨道移动到组，并验证片段时间范围。
- **UI 动画** 支持查找和检查 AnimationClip，缩放或平移关键帧时间、错峰、设置缓动，以及写入和删除关键帧。Unity 编辑器内也提供节奏工具窗口。

Timeline 使用 Unity 的标准 Timeline 类型。原工程依赖自定义运行时轨道的显隐工具需要原工程的类型，未随本包发布。

## 来源和许可

核心基于 [MiAO MCP for Unity](https://github.com/MiAO-AI-Lab/MiAO-MCP-for-Unity) 的 bb13ea32e4ffac049981403b373c2ea726f134e5，源自 [Ivan Murzak 的 Unity MCP](https://github.com/IvanMurzak/Unity-MCP)。保留 Apache 2.0 许可证、NOTICE 和第三方组件各自的声明。

本版本修改了 HTTP 传输、重连、Windows 启动流程和连接界面，并加入 Timeline 和 UI 动画编辑器工具。
