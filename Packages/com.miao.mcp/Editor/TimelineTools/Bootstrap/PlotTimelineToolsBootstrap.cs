using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using com.MiAO.MCP;
using com.MiAO.MCP.Common;

namespace com.MiAO.MCP.PlotTimeline.Bootstrap
{
    [InitializeOnLoad]
    public static class PlotTimelineToolsBootstrap
    {
        private static readonly Assembly ToolAssembly = typeof(PlotTimelineToolsBootstrap).Assembly;

        static PlotTimelineToolsBootstrap()
        {
            EditorApplication.delayCall += Initialize;
        }

        private static void Initialize()
        {
            try
            {
                var moduleName = ToolAssembly.GetName().Name;
                var toolCount = McpPluginUnity.ToolInjector.RegisterToolPackage(moduleName, ToolAssembly);
                Debug.Log($"{Consts.Log.Tag} [PlotTimelineTools] Registered {toolCount} Timeline tools.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"{Consts.Log.Tag} [PlotTimelineTools] Failed to register tools: {ex.Message}");
            }
        }
    }
}
