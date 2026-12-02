# Unity2021-MCP

适用于 Unity 2021.3 的编辑器 MCP 插件。一个安装包包含 MCP 连接、Timeline 和 UI 动画工具。Unity 侧通过精简的 **MCP Connection** 窗口连接服务，AI 对话和工具调用在外部 MCP 客户端进行。

## 安装

1. 安装 .NET 9 SDK，确保 Unity 能调用 dotnet。
2. 在 Unity 的 Package Manager 里选择 **Add package from git URL**，输入下方地址。已有同名包或单独安装的 Timeline、UI 动画扩展时，先移除旧包，避免程序集重复。

       https://github.com/0215eleven/Unity2021-MCP.git?path=/Packages/com.miao.mcp

也可以把仓库里的 Packages/com.miao.mcp 目录复制到 Unity 工程的 Packages 目录。

## 连接 Unity 和 MCP 客户端

1. 在 Unity 选择 **Tools > MCP Hub > MCP Plugin > Build and Start** 构建并启动本机服务。
2. 打开 **Window > MCP Hub > MCP Main Window**。在 **MCP Connection** 的 **Server URL** 拿到或填入服务地址，默认是 **http://localhost:60606**。如果状态显示 **Disconnected**，点击 **Connect**，等待状态变为 **Connected**。
3. 在支持 HTTP MCP 的客户端添加服务器，默认端点为 **http://localhost:60606/mcp**。如果改过端口，客户端也要使用相同的端口。

Unity 窗口填写服务地址，外部客户端使用带有 **/mcp** 的端点。断开时可修改 Unity 窗口的地址。

## 可用工具

| 模块 | 操作 |
| --- | --- |
| Timeline | 从 Timeline 资产或带 PlayableDirector 的预制件定位目标，检查轨道和片段，移动轨道到组，校验结构与片段。 |
| UI 动画 | 查找和检查 AnimationClip，缩放、平移或错峰关键帧时间，设置缓动，写入和删除关键帧。也可以在 Unity 里打开 **Window > UI 动画节奏**。 |

Timeline 工具使用 Unity 标准 Timeline 类型，发布包不包含原工程的资产和自定义轨道实现。

## 来源与许可证

基于 [MiAO MCP for Unity](https://github.com/MiAO-AI-Lab/MiAO-MCP-for-Unity) 的 1.0.2 核心改造，源自 [Ivan Murzak 的 Unity MCP](https://github.com/IvanMurzak/Unity-MCP)。发布包沿用连接、服务启动和工具注册所需的运行时代码与依赖。许可证为 [Apache 2.0](LICENSE)，署名及第三方声明见 [NOTICE](Packages/com.miao.mcp/NOTICE) 和各依赖目录。
