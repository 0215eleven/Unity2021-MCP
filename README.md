# Unity MCP

A Model Context Protocol server and editor integration for Unity. The Unity 2021.3 packages in this repository connect an MCP client to tools for working with scenes, GameObjects, assets, components, animation, and Timeline.

## Install

1. Install the .NET 9 SDK and make sure Unity can find the dotnet CLI.
2. Clone this repository. Copy both directories under its Packages folder into the Packages folder of a Unity 2021.3 project.
3. In Unity, open **Window > MCP Hub > MCP Main Window** and start or connect to the server.
4. Point your MCP client at the loopback HTTP URL, for example **http://localhost:60606/mcp**. Use the port shown in Unity.

The Core package provides the transport and tool registration. Essential adds the Unity editor tools and declares the Timeline, Unity UI, and Newtonsoft JSON dependencies.

## Upstream and license

This distribution retains the Apache 2.0 licenses, notices, and attribution from [MiAO MCP for Unity](https://github.com/MiAO-AI-Lab/MiAO-MCP-for-Unity) and [Unity MCP Essential Tools](https://github.com/MiAO-AI-Lab/Unity-MCP-Tools-Essential), based on [Ivan Murzak's Unity MCP](https://github.com/IvanMurzak/Unity-MCP). Third-party components retain their individual notices.

The Core package is based on upstream revision bb13ea32e4ffac049981403b373c2ea726f134e5 and includes local changes to HTTP transport, connection retries, Windows server startup, the connector UI, and Unity plugin import metadata. Essential is based on revision 2c22f83d2260bf79377197dec4e80e13cd87b23e and adds an editor assembly definition and its Unity package dependencies.
