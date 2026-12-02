#pragma warning disable CS8632
#pragma warning disable 618
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using com.IvanMurzak.ReflectorNet.Utils;
using com.MiAO.MCP.Common;
using UnityEditor;
using UnityEngine;

namespace com.MiAO.MCP.UIAnim.Tools
{
    [McpPluginToolType]
    public class UIAnimTools
    {
        private const int MaxListedTimes = 40;

        // ---------- 查找 ----------

        [McpPluginTool("UIAnim_Find", Title = "Find UI animation clips")]
        [Description("Search animation clips under Assets by keywords, for example a panel name and action ('dialog open'). Case-insensitive; every keyword must appear in the clip name.")]
        public string Find(
            [Description("Keywords separated by space, comma, Chinese comma, semicolon or newline.")]
            string keywords = null,
            [Description("Max number of results. Default 20.")]
            int maxResults = 20)
        {
            return MainThread.Instance.Run(() =>
            {
                var keys = SplitKeywords(keywords);
                if (keys.Count == 0)
                    return "[Error] keywords is empty.";

                var matched = ScanClips()
                    .Where(p => keys.All(k => p.NameLower.Contains(k)))
                    .OrderBy(p => p.NameLower)
                    .ToList();
                if (matched.Count == 0)
                    return "[UIAnim_Find] no clip matched: " + string.Join(" ", keys);

                var limit = Math.Max(1, maxResults);
                var sb = new StringBuilder();
                sb.AppendLine("[UIAnim_Find] matched " + matched.Count + " clip(s)");
                foreach (var p in matched.Take(limit))
                    sb.AppendLine(p.Clip.name + " | " + p.Clip.length.ToString("F3") + "s | " + p.Path);
                if (matched.Count > limit)
                    sb.AppendLine("... " + (matched.Count - limit) + " more, refine keywords or raise maxResults.");
                return sb.ToString();
            });
        }

        // ---------- 查看 ----------

        [McpPluginTool("UIAnim_Inspect", Title = "Inspect UI animation rhythm")]
        [Description("Inspect a UI animation clip: duration, frame rate, curve paths (elements) and key frame times. Use this before adjusting rhythm.")]
        public string Inspect(
            [Description("Asset path of the clip, for example Assets/Animations/Dialog_Open.anim")]
            string clipPath = null,
            [Description("Clip name, for example Dialog_Open. Used when clipPath is empty.")]
            string clipName = null,
            [Description("Whether to list key frame times of each path. Default true.")]
            bool includeKeyTimes = true)
        {
            return MainThread.Instance.Run(() =>
            {
                var clip = ResolveClip(clipPath, clipName, out var error);
                if (error != null)
                    return error;

                var groups = GroupByPath(clip);
                var sb = new StringBuilder();
                sb.AppendLine("[UIAnim_Inspect] " + AssetDatabase.GetAssetPath(clip));
                sb.AppendLine("name=" + clip.name + " duration=" + clip.length.ToString("F3") + "s fps=" + clip.frameRate.ToString("F1") + " legacy=" + clip.legacy + " paths=" + groups.Count);

                foreach (var g in groups.OrderBy(g => g.Key, StringComparer.Ordinal))
                {
                    var times = CollectTimes(clip, g.Value);
                    var start = times.Count > 0 ? times[0] : 0f;
                    var end = times.Count > 0 ? times[times.Count - 1] : 0f;
                    sb.AppendLine("path " + DisplayPath(g.Key) + " curves=" + g.Value.Count + " keys=" + times.Count + " start=" + start.ToString("F3") + " end=" + end.ToString("F3"));
                    if (includeKeyTimes && times.Count > 0)
                    {
                        var listed = times.Take(MaxListedTimes).Select(t => t.ToString("F3"));
                        sb.AppendLine("  times: " + string.Join(", ", listed) + (times.Count > MaxListedTimes ? " ..." : ""));
                    }
                }
                return sb.ToString();
            });
        }

        // ---------- 调节奏 ----------

        [McpPluginTool("UIAnim_AdjustRhythm", Title = "Adjust UI animation rhythm")]
        [Description("Adjust the rhythm of a UI animation clip. operation=scale: multiply every key time by value (>1 slower, <1 faster). operation=duration: rescale keys so total length equals value seconds. operation=shift: move keys by +value seconds (negative moves earlier). operation=stagger: space path groups (elements) so each group starts value seconds after the previous one.")]
        public string AdjustRhythm(
            [Description("Asset path of the clip.")]
            string clipPath = null,
            [Description("Clip name, for example Dialog_Open. Used when clipPath is empty.")]
            string clipName = null,
            [Description("Operation: scale | duration | shift | stagger.")]
            string operation = null,
            [Description("scale: factor (>0). duration: target seconds (>0). shift: seconds. stagger: interval seconds (>=0).")]
            double value = 0,
            [Description("Optional path filter: keywords separated by comma, matched against curve path (case-insensitive). 'root' matches the clip root path. Empty means all paths.")]
            string pathFilter = null)
        {
            return MainThread.Instance.Run(() =>
            {
                var clip = ResolveClip(clipPath, clipName, out var error);
                if (error != null)
                    return error;

                var op = (operation ?? "").Trim().ToLowerInvariant();
                var filters = SplitKeywords(pathFilter);
                var bindings = AnimationUtility.GetCurveBindings(clip)
                    .Where(b => PathMatches(b.path, filters))
                    .ToList();
                if (bindings.Count == 0)
                    return "[Error] no curve matched the path filter.";

                var before = Summarize(clip, bindings);
                var lengthBefore = clip.length;

                switch (op)
                {
                    case "scale":
                        if (value <= 0)
                            return "[Error] scale value must be > 0.";
                        TransformTimes(clip, bindings, t => t * value, value);
                        break;
                    case "duration":
                        if (value <= 0)
                            return "[Error] duration value must be > 0.";
                        if (lengthBefore <= 0)
                            return "[Error] clip has no key frames.";
                        TransformTimes(clip, bindings, t => t * (value / lengthBefore), value / lengthBefore);
                        break;
                    case "shift":
                        var shiftError = CheckShift(clip, bindings, value);
                        if (shiftError != null)
                            return shiftError;
                        TransformTimes(clip, bindings, t => t + value, 1);
                        break;
                    case "stagger":
                        if (value < 0)
                            return "[Error] stagger value must be >= 0.";
                        var staggerError = ApplyStagger(clip, bindings, value);
                        if (staggerError != null)
                            return staggerError;
                        break;
                    default:
                        return "[Error] operation must be scale | duration | shift | stagger.";
                }

                Undo.RegisterCompleteObjectUndo(clip, "UI anim rhythm");
                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssets();

                var after = Summarize(clip, bindings);
                var sb = new StringBuilder();
                sb.AppendLine("[UIAnim_AdjustRhythm] operation=" + op + " value=" + value.ToString("F3") + " clip=" + clip.name);
                sb.AppendLine("duration: " + lengthBefore.ToString("F3") + " -> " + clip.length.ToString("F3") + "s");
                for (var i = 0; i < before.Count; i++)
                {
                    var b = before[i];
                    var a = i < after.Count && after[i].Path == b.Path ? after[i] : b;
                    sb.AppendLine("path " + DisplayPath(b.Path) + " start " + b.Start.ToString("F3") + " -> " + a.Start.ToString("F3") + " end " + b.End.ToString("F3") + " -> " + a.End.ToString("F3"));
                }
                return sb.ToString();
            });
        }

        // ---------- 缓动 ----------

        [McpPluginTool("UIAnim_SetEase", Title = "Set UI animation easing")]
        [Description("Set key frame interpolation mode of a UI animation clip. mode=linear (no easing), smooth (auto smoothing), constant (step/hold).")]
        public string SetEase(
            [Description("Asset path of the clip.")]
            string clipPath = null,
            [Description("Clip name, for example Dialog_Open. Used when clipPath is empty.")]
            string clipName = null,
            [Description("linear | smooth | constant.")]
            string mode = null,
            [Description("Optional path filter, same as UIAnim_AdjustRhythm.")]
            string pathFilter = null)
        {
            return MainThread.Instance.Run(() =>
            {
                var clip = ResolveClip(clipPath, clipName, out var error);
                if (error != null)
                    return error;

                AnimationUtility.TangentMode tangentMode;
                switch ((mode ?? "").Trim().ToLowerInvariant())
                {
                    case "linear":
                        tangentMode = AnimationUtility.TangentMode.Linear;
                        break;
                    case "smooth":
                        tangentMode = AnimationUtility.TangentMode.Auto;
                        break;
                    case "constant":
                        tangentMode = AnimationUtility.TangentMode.Constant;
                        break;
                    default:
                        return "[Error] mode must be linear | smooth | constant.";
                }

                var filters = SplitKeywords(pathFilter);
                var bindings = AnimationUtility.GetCurveBindings(clip)
                    .Where(b => PathMatches(b.path, filters))
                    .ToList();
                if (bindings.Count == 0)
                    return "[Error] no curve matched the path filter.";

                var curveCount = 0;
                var keyCount = 0;
                foreach (var b in bindings)
                {
                    var curve = AnimationUtility.GetEditorCurve(clip, b);
                    if (curve == null || curve.length == 0)
                        continue;
                    for (var i = 0; i < curve.length; i++)
                    {
                        AnimationUtility.SetKeyLeftTangentMode(curve, i, tangentMode);
                        AnimationUtility.SetKeyRightTangentMode(curve, i, tangentMode);
                    }
                    AnimationUtility.SetEditorCurve(clip, b, curve);
                    curveCount++;
                    keyCount += curve.length;
                }

                Undo.RegisterCompleteObjectUndo(clip, "UI anim rhythm");
                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssets();

                return "[UIAnim_SetEase] clip=" + clip.name + " mode=" + mode + " curves=" + curveCount + " keys=" + keyCount;
            });
        }

        // ---------- 辅助 ----------

        private static AnimationClip ResolveClip(string clipPath, string clipName, out string error)
        {
            error = null;
            if (!string.IsNullOrWhiteSpace(clipPath))
            {
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath.Trim());
                if (clip == null)
                {
                    error = "[Error] AnimationClip not found at '" + clipPath + "'.";
                    return null;
                }
                return clip;
            }

            if (!string.IsNullOrWhiteSpace(clipName))
            {
                var all = ScanClips();
                var key = clipName.Trim().ToLowerInvariant();
                var matched = all.Where(p => p.NameLower == key).ToList();
                if (matched.Count == 0)
                    matched = all.Where(p => p.NameLower.Contains(key)).ToList();
                if (matched.Count == 0)
                {
                    error = "[Error] no clip matched '" + clipName + "'. Use UIAnim_Find first.";
                    return null;
                }
                if (matched.Count > 1)
                {
                    error = "[Error] clipName '" + clipName + "' is ambiguous: " + string.Join(", ", matched.Select(p => p.Clip.name)) + ". Pass clipPath.";
                    return null;
                }
                return matched[0].Clip;
            }

            error = "[Error] clipPath or clipName is required.";
            return null;
        }

        private static List<string> SplitKeywords(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
                return new List<string>();
            var separators = new[] { ' ', ',', '\uFF0C', ';', '\uFF1B', '\t', '\r', '\n' };
            return raw.Split(separators, StringSplitOptions.RemoveEmptyEntries)
                .Select(s => s.Trim().ToLowerInvariant())
                .Where(s => s.Length > 0)
                .Distinct()
                .ToList();
        }

        private static bool PathMatches(string path, List<string> filters)
        {
            if (filters == null || filters.Count == 0)
                return true;
            var p = (path ?? "").ToLowerInvariant();
            for (var i = 0; i < filters.Count; i++)
            {
                var f = filters[i];
                if (f == "root")
                {
                    if (p.Length == 0)
                        return true;
                    continue;
                }
                if (p.Contains(f))
                    return true;
            }
            return false;
        }

        internal static List<(AnimationClip Clip, string Path, string NameLower)> ScanClips()
        {
            var result = new List<(AnimationClip Clip, string Path, string NameLower)>();
            var guids = AssetDatabase.FindAssets("t:AnimationClip", new[] { "Assets" });
            foreach (var guid in guids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
                    continue;
                var name = System.IO.Path.GetFileNameWithoutExtension(path);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip != null)
                    result.Add((clip, path, name.ToLowerInvariant()));
            }
            return result;
        }

        private static Dictionary<string, List<EditorCurveBinding>> GroupByPath(AnimationClip clip)
        {
            var map = new Dictionary<string, List<EditorCurveBinding>>(StringComparer.Ordinal);
            foreach (var binding in AnimationUtility.GetCurveBindings(clip))
            {
                var key = binding.path ?? "";
                if (!map.TryGetValue(key, out var list))
                {
                    list = new List<EditorCurveBinding>();
                    map[key] = list;
                }
                list.Add(binding);
            }
            return map;
        }

        private static List<float> CollectTimes(AnimationClip clip, List<EditorCurveBinding> bindings)
        {
            var times = new SortedSet<float>();
            foreach (var binding in bindings)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                if (curve == null)
                    continue;
                foreach (var key in curve.keys)
                    times.Add((float)Math.Round(key.time, 5));
            }
            return times.ToList();
        }

        private static string DisplayPath(string path)
        {
            return string.IsNullOrEmpty(path) ? "(root)" : "\"" + path + "\"";
        }

        private static void TransformTimes(AnimationClip clip, List<EditorCurveBinding> bindings, Func<double, double> map, double tangentScale)
        {
            foreach (var binding in bindings)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                if (curve == null || curve.length == 0)
                    continue;
                var keys = curve.keys;
                for (var i = 0; i < keys.Length; i++)
                {
                    keys[i].time = (float)Math.Max(0d, map(keys[i].time));
                    if (Math.Abs(tangentScale - 1d) > 1e-9)
                    {
                        keys[i].inTangent = (float)(keys[i].inTangent / tangentScale);
                        keys[i].outTangent = (float)(keys[i].outTangent / tangentScale);
                    }
                }
                curve.keys = keys;
                AnimationUtility.SetEditorCurve(clip, binding, curve);
            }
        }

        private static string CheckShift(AnimationClip clip, List<EditorCurveBinding> bindings, double delta)
        {
            foreach (var binding in bindings)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, binding);
                if (curve == null || curve.length == 0)
                    continue;
                var min = curve.keys.Min(k => k.time);
                if (min + delta < -1e-6)
                    return "[Error] shift would move key frames before 0s (first key at " + min.ToString("F3") + "s, shift " + delta.ToString("F3") + "s).";
            }
            return null;
        }

        private static string ApplyStagger(AnimationClip clip, List<EditorCurveBinding> bindings, double interval)
        {
            var groups = bindings
                .GroupBy(b => b.path ?? "")
                .Select(g =>
                {
                    var list = g.ToList();
                    var times = CollectTimes(clip, list);
                    return new { Bindings = list, Start = times.Count > 0 ? times[0] : 0f };
                })
                .OrderBy(g => g.Start)
                .ToList();

            var baseStart = groups[0].Start;
            for (var i = 1; i < groups.Count; i++)
            {
                var target = baseStart + interval * i;
                var delta = target - groups[i].Start;
                if (Math.Abs(delta) > 1e-9)
                    TransformTimes(clip, groups[i].Bindings, t => t + delta, 1);
            }
            return null;
        }

        private static List<PathSummary> Summarize(AnimationClip clip, List<EditorCurveBinding> bindings)
        {
            return bindings
                .GroupBy(b => b.path ?? "")
                .Select(g =>
                {
                    var times = CollectTimes(clip, g.ToList());
                    return new PathSummary
                    {
                        Path = g.Key,
                        KeyCount = times.Count,
                        Start = times.Count > 0 ? times[0] : 0f,
                        End = times.Count > 0 ? times[times.Count - 1] : 0f,
                    };
                })
                .OrderBy(s => s.Path, StringComparer.Ordinal)
                .ToList();
        }

        private class PathSummary
        {
            public string Path;
            public int KeyCount;
            public float Start;
            public float End;
        }
    }
}
