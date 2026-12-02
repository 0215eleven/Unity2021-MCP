#pragma warning disable CS8632
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using com.MiAO.MCP.UIAnim.Tools;
using UnityEditor;
using UnityEngine;

namespace com.MiAO.MCP.UIAnim.Inspector
{
    [CustomEditor(typeof(Animator))]
    public class UIAnimAIInspector : UnityEditor.Editor
    {
        private string m_Request = "";
        private string m_SubmitMessage = "";
        private string m_CachedForName = "";
        private RuntimeAnimatorController m_CachedController;
        private List<AnimationClip> m_Candidates = new List<AnimationClip>();

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var animator = (Animator)target;
            var go = animator.gameObject;
            if (go.GetComponent<RectTransform>() == null)
                return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("AI 优化动画", EditorStyles.boldLabel);

            if (m_CachedForName != go.name || m_CachedController != animator.runtimeAnimatorController)
            {
                m_CachedForName = go.name;
                m_CachedController = animator.runtimeAnimatorController;
                m_Candidates = FindCandidates(go.name, m_CachedController);
                m_SubmitMessage = "";
            }

            if (m_Candidates.Count == 0)
            {
                EditorGUILayout.HelpBox("未找到与「" + go.name + "」匹配的动画。可以在 Animator Controller 中分配动画，或使用含对象名的 .anim 文件。", MessageType.Warning);
                return;
            }

            EditorGUILayout.LabelField("目标动画", string.Join("、", m_Candidates.Select(c => c.name)));
            EditorGUILayout.LabelField("用白话描述想要的节奏（如：入场快一点，元素依次弹出）", EditorStyles.miniLabel);
            m_Request = EditorGUILayout.TextArea(m_Request, GUILayout.Height(54f));

            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(m_Request)))
            {
                if (GUILayout.Button("提交给 AI"))
                    Submit(go);
            }

            if (!string.IsNullOrEmpty(m_SubmitMessage))
                EditorGUILayout.HelpBox(m_SubmitMessage, MessageType.Info);
        }

        private static List<AnimationClip> FindCandidates(string objectName, RuntimeAnimatorController controller)
        {
            var attached = controller == null
                ? Array.Empty<AnimationClip>()
                : controller.animationClips;

            return attached
                .Where(clip => clip != null && AssetDatabase.GetAssetPath(clip).EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
                .Concat(UIAnimTools.ScanClips()
                    .Where(candidate => candidate.Clip.name.IndexOf(objectName, StringComparison.OrdinalIgnoreCase) >= 0)
                    .Select(candidate => candidate.Clip))
                .Distinct()
                .OrderBy(clip => clip.name)
                .ToList();
        }

        private void Submit(GameObject go)
        {
            var requestPath = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/ui_anim_ai_request.json"));
            var sb = new StringBuilder();
            sb.AppendLine("{");
            sb.AppendLine("  \"objectName\": \"" + Escape(go.name) + "\",");
            sb.AppendLine("  \"objectPath\": \"" + Escape(GetHierarchyPath(go)) + "\",");
            sb.AppendLine("  \"clips\": [" + string.Join(", ", m_Candidates.Select(c => "\"" + Escape(c.name) + "\"")) + "],");
            sb.AppendLine("  \"text\": \"" + Escape(m_Request) + "\",");
            sb.AppendLine("  \"submittedAt\": \"" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\"");
            sb.AppendLine("}");
            File.WriteAllText(requestPath, sb.ToString(), new UTF8Encoding(false));

            m_SubmitMessage = "已保存动画请求。请让 AI 助手读取 Temp/ui_anim_ai_request.json。";
            Debug.Log("[UIAnimAI] 已提交动画优化请求：" + go.name + " -> " + requestPath);
        }

        private static string Escape(string value)
        {
            return (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "");
        }

        private static string GetHierarchyPath(GameObject go)
        {
            var path = go.name;
            var parent = go.transform.parent;
            while (parent != null)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
            }
            return path;
        }
    }
}
