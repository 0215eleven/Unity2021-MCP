#pragma warning disable CS8632
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using com.MiAO.MCP.UIAnim.Tools;
using UnityEditor;
using UnityEngine;

namespace com.MiAO.MCP.UIAnim.Window
{
    public class UIAnimRhythmWindow : EditorWindow
    {
        private const int MaxSearchResults = 40;

        private class ElementInfo
        {
            public string Path;
            public float Start;
            public float End;
            public int Keys;
        }

        private string m_Keywords = "";
        private List<AnimationClip> m_Results = new List<AnimationClip>();
        private Vector2 m_ResultScroll;
        private AnimationClip m_Selected;
        private List<ElementInfo> m_Elements = new List<ElementInfo>();
        private Vector2 m_InfoScroll;
        private GameObject m_PreviewTarget;
        private float m_PreviewTime;
        private bool m_IsPlaying;
        private double m_LastTick;
        private string m_PathFilter = "";
        private float m_ScaleValue = 1.2f;
        private float m_DurationValue = 0.5f;
        private float m_ShiftValue = 0.1f;
        private float m_StaggerValue = 0.05f;
        private string m_LastResult = "";
        private Vector2 m_MainScroll;

        [MenuItem("Window/UI 动画节奏")]
        public static void Open()
        {
            var window = GetWindow<UIAnimRhythmWindow>("UI 动画节奏");
            window.minSize = new Vector2(460f, 620f);
            window.Show();
        }

        private void OnEnable()
        {
            EditorApplication.update += OnEditorUpdate;
            Selection.selectionChanged += OnSelectionChanged;
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnEditorUpdate;
            Selection.selectionChanged -= OnSelectionChanged;
            StopPreview();
        }

        private void OnGUI()
        {
            m_MainScroll = EditorGUILayout.BeginScrollView(m_MainScroll);
            DrawSearch();
            DrawInfo();
            DrawPreview();
            DrawAdjust();
            EditorGUILayout.EndScrollView();
        }

        private void DrawSearch()
        {
            EditorGUILayout.LabelField("1. 搜索界面动画", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                m_Keywords = EditorGUILayout.TextField(m_Keywords);
                if (GUILayout.Button("搜索", GUILayout.Width(56f)))
                    DoSearch();
            }

            if (m_Results.Count == 0)
            {
                EditorGUILayout.HelpBox("输入面板名或动作关键词（如 dialog open）后点搜索；也可以在 Project 里选中 .anim，或在 Animation 窗口里编辑动画，本窗口会自动加载", MessageType.Info);
                return;
            }

            if (m_Results.Count >= MaxSearchResults)
                EditorGUILayout.LabelField("结果较多，只显示前 " + MaxSearchResults + " 个，输入更多关键词可缩小范围", EditorStyles.miniLabel);

            m_ResultScroll = EditorGUILayout.BeginScrollView(m_ResultScroll, GUILayout.Height(130f));
            foreach (var clip in m_Results)
            {
                var label = (clip == m_Selected ? "● " : "○ ") + clip.name + "      " + clip.length.ToString("F3") + " 秒";
                if (GUILayout.Button(label, EditorStyles.miniButton))
                    SelectClip(clip);
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawInfo()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("2. 当前动画", EditorStyles.boldLabel);
            if (m_Selected == null)
            {
                EditorGUILayout.HelpBox("尚未选择动画：点上面列表里的一个，或在 Project / Animation 窗口里选中它", MessageType.None);
                return;
            }

            EditorGUILayout.LabelField("名称", m_Selected.name);
            EditorGUILayout.LabelField("时长", m_Selected.length.ToString("F3") + " 秒");
            EditorGUILayout.LabelField("元素数", m_Elements.Count + " 个（下方每个元素 = 动画里的一层对象）");

            EditorGUILayout.Space();
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                GUILayout.Label("元素（路径）", EditorStyles.miniBoldLabel, GUILayout.Width(190f));
                GUILayout.Label("开始(秒)", EditorStyles.miniBoldLabel, GUILayout.Width(62f));
                GUILayout.Label("结束(秒)", EditorStyles.miniBoldLabel, GUILayout.Width(62f));
                GUILayout.Label("关键帧", EditorStyles.miniBoldLabel, GUILayout.Width(48f));
            }

            m_InfoScroll = EditorGUILayout.BeginScrollView(m_InfoScroll, GUILayout.Height(140f));
            foreach (var element in m_Elements)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(element.Path, GUILayout.Width(190f));
                    GUILayout.Label(element.Start.ToString("F3"), GUILayout.Width(62f));
                    GUILayout.Label(element.End.ToString("F3"), GUILayout.Width(62f));
                    GUILayout.Label(element.Keys.ToString(), GUILayout.Width(48f));
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawPreview()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("3. 预览", EditorStyles.boldLabel);
            if (m_Selected == null)
            {
                EditorGUILayout.HelpBox("先选择动画", MessageType.None);
                return;
            }

            m_PreviewTarget = (GameObject)EditorGUILayout.ObjectField("场景对象", m_PreviewTarget, typeof(GameObject), true);
            if (m_PreviewTarget == null)
            {
                EditorGUILayout.HelpBox("把场景里对应的面板对象拖进来，就能在这里预览动画（编辑模式下效果最准）", MessageType.Info);
                return;
            }

            var length = Mathf.Max(m_Selected.length, 0.0001f);
            var newTime = EditorGUILayout.Slider("时间", m_PreviewTime, 0f, length);
            if (!Mathf.Approximately(newTime, m_PreviewTime))
            {
                m_PreviewTime = newTime;
                m_IsPlaying = false;
                SamplePreview();
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(m_IsPlaying ? "暂停" : "播放"))
                {
                    m_IsPlaying = !m_IsPlaying;
                    m_LastTick = EditorApplication.timeSinceStartup;
                    if (m_IsPlaying)
                        SamplePreview();
                }
                if (GUILayout.Button("停止"))
                    StopPreview();
            }
        }

        private void DrawAdjust()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("4. 调节节奏", EditorStyles.boldLabel);
            if (m_Selected == null)
            {
                EditorGUILayout.HelpBox("先选择动画", MessageType.None);
                return;
            }

            m_PathFilter = EditorGUILayout.TextField(new GUIContent("元素过滤(可选)", "留空 = 调所有元素；填路径关键词（如 Center）= 只调匹配的元素"), m_PathFilter);

            DrawOpRow("整体快慢(倍数)", "1.2 = 放慢 20%；0.8 = 加快 20%", ref m_ScaleValue, "scale");
            DrawOpRow("目标时长(秒)", "把整段动画缩放到指定总时长", ref m_DurationValue, "duration");
            DrawOpRow("延迟(秒,负=提前)", "整体平移关键帧时间", ref m_ShiftValue, "shift");
            DrawOpRow("元素间隔(秒)", "多个元素按先后依次出场，此值为相邻元素的间隔", ref m_StaggerValue, "stagger");

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(new GUIContent("缓动", "线性=无缓动；平滑=自动平滑；阶跃=保持到下一帧"), GUILayout.Width(130f));
                if (GUILayout.Button("线性"))
                    ApplyEase("linear");
                if (GUILayout.Button("平滑"))
                    ApplyEase("smooth");
                if (GUILayout.Button("阶跃"))
                    ApplyEase("constant");
            }

            if (!string.IsNullOrEmpty(m_LastResult))
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("结果", EditorStyles.boldLabel);
                foreach (var line in m_LastResult.Split('\n'))
                    EditorGUILayout.LabelField(line, EditorStyles.miniLabel);
            }
        }

        private void DrawOpRow(string label, string tooltip, ref float value, string operation)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                value = EditorGUILayout.FloatField(new GUIContent(label, tooltip), value);
                if (GUILayout.Button("应用", GUILayout.Width(52f)))
                    ApplyOp(operation, value);
            }
        }

        private void DoSearch()
        {
            var keys = (m_Keywords ?? "").ToLowerInvariant()
                .Split(new[] { ' ', ',', '\uFF0C', ';', '\t' }, StringSplitOptions.RemoveEmptyEntries);

            m_Results = UIAnimTools.ScanClips()
                .Where(candidate => keys.All(key => candidate.NameLower.Contains(key)))
                .Select(candidate => candidate.Clip)
                .OrderBy(clip => clip.name)
                .Take(MaxSearchResults)
                .ToList();
            Repaint();
        }

        private void SelectClip(AnimationClip clip)
        {
            m_Selected = clip;
            m_PreviewTime = 0f;
            m_IsPlaying = false;
            m_LastResult = "";
            RefreshInfo();
            Repaint();
        }

        private void RefreshInfo()
        {
            m_Elements.Clear();
            if (m_Selected == null)
                return;

            foreach (var group in AnimationUtility.GetCurveBindings(m_Selected).GroupBy(b => b.path ?? ""))
            {
                var times = new SortedSet<float>();
                foreach (var binding in group)
                {
                    var curve = AnimationUtility.GetEditorCurve(m_Selected, binding);
                    if (curve == null)
                        continue;
                    foreach (var key in curve.keys)
                        times.Add((float)Math.Round(key.time, 4));
                }
                var list = times.ToList();
                m_Elements.Add(new ElementInfo
                {
                    Path = string.IsNullOrEmpty(group.Key) ? "(根节点)" : group.Key,
                    Start = list.Count > 0 ? list[0] : 0f,
                    End = list.Count > 0 ? list[list.Count - 1] : 0f,
                    Keys = list.Count,
                });
            }
        }

        private void ApplyOp(string operation, float value)
        {
            if (m_Selected == null)
                return;
            var path = AssetDatabase.GetAssetPath(m_Selected);
            var filter = string.IsNullOrWhiteSpace(m_PathFilter) ? null : m_PathFilter;
            m_LastResult = new UIAnimTools().AdjustRhythm(path, null, operation, value, filter);
            RefreshInfo();
            SamplePreview();
            Repaint();
        }

        private void ApplyEase(string mode)
        {
            if (m_Selected == null)
                return;
            var path = AssetDatabase.GetAssetPath(m_Selected);
            var filter = string.IsNullOrWhiteSpace(m_PathFilter) ? null : m_PathFilter;
            m_LastResult = new UIAnimTools().SetEase(path, null, mode, filter);
            RefreshInfo();
            SamplePreview();
            Repaint();
        }

        private void SamplePreview()
        {
            if (m_Selected == null || m_PreviewTarget == null)
                return;
            if (!AnimationMode.InAnimationMode())
                AnimationMode.StartAnimationMode();
            AnimationMode.BeginSampling();
            AnimationMode.SampleAnimationClip(m_PreviewTarget, m_Selected, m_PreviewTime);
            AnimationMode.EndSampling();
            SceneView.RepaintAll();
        }

        private void StopPreview()
        {
            m_IsPlaying = false;
            m_PreviewTime = 0f;
            if (AnimationMode.InAnimationMode())
                AnimationMode.StopAnimationMode();
            SceneView.RepaintAll();
        }

        private void OnEditorUpdate()
        {
            if (!m_IsPlaying || m_Selected == null || m_PreviewTarget == null)
                return;
            var now = EditorApplication.timeSinceStartup;
            m_PreviewTime += (float)(now - m_LastTick);
            m_LastTick = now;
            if (m_PreviewTime > m_Selected.length)
                m_PreviewTime = 0f;
            SamplePreview();
            Repaint();
        }

        private void OnSelectionChanged()
        {
            TryAdoptSelection();
            Repaint();
        }

        private void TryAdoptSelection()
        {
            var clip = Selection.activeObject as AnimationClip;
            if (clip != null && clip != m_Selected)
            {
                SelectClip(clip);
                return;
            }

            clip = GetAnimationWindowClip();
            if (clip != null && clip != m_Selected)
            {
                var target = Selection.activeGameObject;
                if (target != null)
                    m_PreviewTarget = target;
                SelectClip(clip);
            }
        }

        private static AnimationClip GetAnimationWindowClip()
        {
            try
            {
                var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.AnimationWindow");
                if (type == null)
                    return null;
                var prop = type.GetProperty("animationClip", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop == null)
                    return null;
                foreach (var window in Resources.FindObjectsOfTypeAll(type))
                {
                    var clip = prop.GetValue(window) as AnimationClip;
                    if (clip != null)
                        return clip;
                }
            }
            catch (Exception)
            {
            }
            return null;
        }
    }
}
