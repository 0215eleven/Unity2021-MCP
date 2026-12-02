using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using com.MiAO.MCP;
using com.MiAO.MCP.Common;

namespace com.MiAO.MCP.UIAnim.Bootstrap
{
    [InitializeOnLoad]
    public static class UIAnimToolsBootstrap
    {
        static UIAnimToolsBootstrap()
        {
            EditorApplication.delayCall += Initialize;
        }

        private static void Initialize()
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                var toolPackageId = assembly.GetName().Name;
                McpPluginUnity.ToolInjector.UnregisterToolPackage(toolPackageId);
                var toolCount = McpPluginUnity.ToolInjector.RegisterToolPackage(toolPackageId, assembly);
                Debug.Log(Consts.Log.Tag + " [UIAnimTools] Registered " + toolCount + " ui anim tools.");
            }
            catch (Exception ex)
            {
                Debug.LogError(Consts.Log.Tag + " [UIAnimTools] Failed to register tools: " + ex.Message);
            }
        }
    }
}