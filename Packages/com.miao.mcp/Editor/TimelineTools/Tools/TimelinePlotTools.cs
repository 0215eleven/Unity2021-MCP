#pragma warning disable CS8632
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Text;
using com.IvanMurzak.ReflectorNet.Utils;
using com.MiAO.MCP.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace com.MiAO.MCP.PlotTimeline.Tools
{
    [McpPluginToolType]
    public class TimelinePlotTools
    {
        private const string DefaultGroupName = "Group";

        [McpPluginTool("TimelinePlot_ResolveTarget", Title = "Resolve Timeline target")]
        [Description("Resolve prefab/playable target. Prefab path takes priority and resolves PlayableDirector.playableAsset.")]
        public string ResolveTarget(
            [Description("Prefab asset path, for example Assets/Prefabs/Cutscene.prefab")]
            string prefabAssetPath = null,
            [Description("Timeline asset path, for example Assets/Timelines/Cutscene.playable")]
            string timelineAssetPath = null)
        {
            return MainThread.Instance.Run(() =>
            {
                var resolved = Resolve(prefabAssetPath, timelineAssetPath, out var error);
                if (error != null)
                    return error;

                var sb = new StringBuilder();
                sb.AppendLine("[TimelinePlot Target]");
                sb.AppendLine($"prefabPath: {resolved.PrefabPath ?? "(none)"}");
                sb.AppendLine($"prefabName: {resolved.PrefabName ?? "(none)"}");
                sb.AppendLine($"directorPath: {resolved.DirectorPath ?? "(none)"}");
                sb.AppendLine($"timelinePath: {resolved.TimelinePath}");
                sb.AppendLine($"timelineName: {resolved.Timeline.name}");
                sb.AppendLine($"duration: {resolved.Timeline.duration:F3}");
                sb.AppendLine($"fixedDuration: {resolved.Timeline.fixedDuration:F3}");
                return sb.ToString();
            });
        }

        [McpPluginTool("TimelinePlot_InspectFull", Title = "Inspect full Timeline tree")]
        [Description("Inspect full Timeline tree including group children, clips, local file IDs, and selected custom playable fields.")]
        public string InspectFull(
            [Description("Prefab asset path. If provided, resolves its PlayableDirector Timeline.")]
            string prefabAssetPath = null,
            [Description("Timeline asset path. Used when prefab path is empty.")]
            string timelineAssetPath = null,
            [Description("Whether to include selected playable asset fields.")]
            bool includeClipAssets = true)
        {
            return MainThread.Instance.Run(() =>
            {
                var resolved = Resolve(prefabAssetPath, timelineAssetPath, out var error);
                if (error != null)
                    return error;

                var timeline = resolved.Timeline;
                var sb = new StringBuilder();
                sb.AppendLine($"[TimelinePlot Inspect] {resolved.TimelinePath}");
                sb.AppendLine($"duration={timeline.duration:F3}, fixedDuration={timeline.fixedDuration:F3}, fps={timeline.editorSettings.frameRate:F3}");

                foreach (var track in timeline.GetRootTracks())
                    AppendTrack(sb, track, 0, includeClipAssets);

                return sb.ToString();
            });
        }

        [McpPluginTool("TimelinePlot_MoveTracksToGroup", Title = "Move Timeline tracks to group")]
        [Description("Move existing Timeline tracks into a named group, creating the group when needed.")]
        public string MoveTracksToGroup(
            [Description("Prefab asset path. If provided, resolves its PlayableDirector Timeline.")]
            string prefabAssetPath = null,
            [Description("Timeline asset path. Used when prefab path is empty.")]
            string timelineAssetPath = null,
            [Description("Target GroupTrack name.")]
            string groupName = DefaultGroupName,
            [Description("Track names separated by comma, Chinese comma, semicolon, newline, or whitespace.")]
            string trackNames = null)
        {
            return MainThread.Instance.Run(() =>
            {
                var resolved = Resolve(prefabAssetPath, timelineAssetPath, out var error);
                if (error != null)
                    return error;

                var names = ParseNames(trackNames);
                if (names.Count == 0)
                    return "[Error] trackNames is empty.";
                if (string.IsNullOrWhiteSpace(groupName))
                    return "[Error] groupName is empty.";

                var timeline = resolved.Timeline;
                var existingGroup = FindTrack(timeline, groupName);
                if (existingGroup != null && !(existingGroup is GroupTrack))
                    return $"[Error] track named '{groupName}' exists but is not a GroupTrack.";
                Undo.RegisterCompleteObjectUndo(timeline, "Move Timeline tracks");
                var group = existingGroup as GroupTrack;
                if (group == null)
                    group = timeline.CreateTrack<GroupTrack>(null, groupName);

                var moved = new List<string>();
                var missing = new List<string>();
                var failed = new List<string>();
                foreach (var name in names)
                {
                    var track = GetAllTracks(timeline).FirstOrDefault(t => t.name == name);
                    if (track == null)
                    {
                        missing.Add(name);
                        continue;
                    }

                    if (track == group)
                    {
                        failed.Add(name + ": cannot move a group into itself");
                        continue;
                    }
                    if (track is GroupTrack movingGroup && GetAllTracks(movingGroup).Contains(group))
                    {
                        failed.Add(name + ": cannot move a group into its descendant");
                        continue;
                    }

                    track.SetGroup(group);
                    moved.Add(name);
                }

                EditorUtility.SetDirty(timeline);
                EditorUtility.SetDirty(group);
                AssetDatabase.SaveAssets();

                return $"[TimelinePlot_MoveTracksToGroup]\ngroup: {groupName}\nmoved: {string.Join(", ", moved)}\nmissing: {string.Join(", ", missing)}\nfailed: {string.Join(", ", failed)}";
            });
        }

        [McpPluginTool("TimelinePlot_Validate", Title = "Validate Timeline")]
        [Description("Validate Timeline track hierarchy, clip timing and asset references, and the prefab director binding.")]
        public string Validate(
            [Description("Prefab asset path. If provided, resolves its PlayableDirector Timeline and validates prefab binding.")]
            string prefabAssetPath = null,
            [Description("Timeline asset path. Used when prefab path is empty.")]
            string timelineAssetPath = null)
        {
            return MainThread.Instance.Run(() =>
            {
                var resolved = Resolve(prefabAssetPath, timelineAssetPath, out var error);
                if (error != null)
                    return error;

                var timeline = resolved.Timeline;
                var issues = new List<string>();
                if (!string.IsNullOrEmpty(prefabAssetPath) && resolved.Director == null)
                    issues.Add("Prefab has no PlayableDirector.");

                var rootRefs = GetObjectArray(timeline, "m_Tracks");
                var allTracks = GetAllTracks(timeline);
                var reachableTracks = new HashSet<TrackAsset>(allTracks);
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(resolved.TimelinePath))
                {
                    var subTrack = asset as TrackAsset;
                    if (subTrack != null && !reachableTracks.Contains(subTrack))
                        issues.Add($"Orphan track '{subTrack.name}' is not reachable from Timeline root/group tracks.");
                }

                foreach (var track in allTracks)
                {
                    var parent = GetObjectRef(track, "m_Parent");
                    var inRoot = rootRefs.Contains(track);
                    var parentTrack = parent as TrackAsset;

                    if (track == timeline.markerTrack)
                        continue;

                    if (parentTrack == null && !inRoot)
                        issues.Add($"Track '{track.name}' is not in root m_Tracks and has no TrackAsset parent.");

                    if (parentTrack != null)
                    {
                        var siblings = GetObjectArray(parentTrack, "m_Children");
                        if (!siblings.Contains(track))
                            issues.Add($"Track '{track.name}' parent is '{parentTrack.name}' but parent m_Children does not contain it.");
                        if (inRoot)
                            issues.Add($"Track '{track.name}' is both root and child of '{parentTrack.name}'.");
                    }

                    foreach (var clip in track.GetClips())
                    {
                        if (double.IsNaN(clip.start) || double.IsInfinity(clip.start) || clip.start < 0)
                            issues.Add($"Track '{track.name}' clip '{clip.displayName}' has invalid start time {clip.start}.");
                        if (double.IsNaN(clip.duration) || double.IsInfinity(clip.duration) || clip.duration <= 0)
                            issues.Add($"Track '{track.name}' clip '{clip.displayName}' has invalid duration {clip.duration}.");
                        else if (timeline.duration > 0 && clip.start + clip.duration > timeline.duration + 0.0001d)
                            issues.Add($"Track '{track.name}' clip '{clip.displayName}' ends at {clip.start + clip.duration:F3}s beyond Timeline duration {timeline.duration:F3}s.");

                        if (clip.asset == null)
                            issues.Add($"Track '{track.name}' clip '{clip.displayName}' has null asset.");
                    }
                }

                if (issues.Count == 0)
                    return $"[TimelinePlot_Validate] OK\ntracks: {allTracks.Count}\ntimeline: {resolved.TimelinePath}";

                return $"[TimelinePlot_Validate] Issues: {issues.Count}\n" + string.Join("\n", issues);
            });
        }

        private static ResolvedTimeline Resolve(string prefabAssetPath, string timelineAssetPath, out string error)
        {
            error = null;
            var resolved = new ResolvedTimeline();

            if (!string.IsNullOrEmpty(prefabAssetPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabAssetPath);
                if (prefab == null)
                {
                    error = "[Error] Prefab not found: " + prefabAssetPath;
                    return null;
                }

                var director = prefab.GetComponentInChildren<PlayableDirector>(true);
                if (director == null)
                {
                    error = "[Error] PlayableDirector not found in prefab: " + prefabAssetPath;
                    return null;
                }

                var timeline = director.playableAsset as TimelineAsset;
                if (timeline == null)
                {
                    error = "[Error] Prefab PlayableDirector has no TimelineAsset: " + prefabAssetPath;
                    return null;
                }

                resolved.PrefabPath = prefabAssetPath;
                resolved.PrefabName = prefab.name;
                resolved.Director = director;
                resolved.DirectorPath = GetTransformPath(director.transform);
                resolved.Timeline = timeline;
                resolved.TimelinePath = AssetDatabase.GetAssetPath(timeline);
                return resolved;
            }

            if (string.IsNullOrEmpty(timelineAssetPath))
            {
                error = "[Error] Provide prefabAssetPath or timelineAssetPath.";
                return null;
            }

            var timelineOnly = AssetDatabase.LoadAssetAtPath<TimelineAsset>(timelineAssetPath);
            if (timelineOnly == null)
            {
                error = "[Error] Timeline not found: " + timelineAssetPath;
                return null;
            }

            resolved.Timeline = timelineOnly;
            resolved.TimelinePath = timelineAssetPath;
            return resolved;
        }

        private static void AppendTrack(StringBuilder sb, TrackAsset track, int depth, bool includeClipAssets)
        {
            var indent = new string(' ', depth * 2);
            sb.AppendLine($"{indent}- track id={LocalId(track)} name='{track.name}' type={track.GetType().FullName} muted={track.muted} locked={track.locked}");

            foreach (var clip in track.GetClips().OrderBy(c => c.start))
            {
                sb.AppendLine($"{indent}  clip '{clip.displayName}' [{clip.start:F3}-{clip.start + clip.duration:F3}] asset={clip.asset?.GetType().FullName ?? "null"} assetId={LocalId(clip.asset as UnityEngine.Object)}");
                if (includeClipAssets && clip.asset != null)
                    AppendPlayableFields(sb, clip.asset, indent + "    ");
            }

            foreach (var child in track.GetChildTracks())
                AppendTrack(sb, child, depth + 1, includeClipAssets);
        }

        private static void AppendPlayableFields(StringBuilder sb, UnityEngine.Object asset, string indent)
        {
            var fields = asset.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public);
            foreach (var field in fields)
            {
                var value = field.GetValue(asset);
                if (IsSimpleValue(value))
                    sb.AppendLine($"{indent}{field.Name}: {FormatValue(value)}");
            }
        }

        private static bool IsSimpleValue(object value)
        {
            if (value == null)
                return true;
            var type = value.GetType();
            if (type.IsPrimitive || value is string || value is decimal)
                return true;
            if (value is IEnumerable && !(value is UnityEngine.Object))
                return true;
            return false;
        }

        private static string FormatValue(object value)
        {
            if (value == null)
                return "null";
            if (value is string)
                return (string)value;
            var enumerable = value as IEnumerable;
            if (enumerable != null && !(value is UnityEngine.Object))
            {
                var items = new List<string>();
                foreach (var item in enumerable)
                    items.Add(item != null ? item.ToString() : "null");
                return "[" + string.Join(", ", items) + "]";
            }
            return value.ToString();
        }

        private static TrackAsset FindTrack(TimelineAsset timeline, string name)
        {
            return GetAllTracks(timeline).FirstOrDefault(t => t.name == name);
        }

        private static List<TrackAsset> GetAllTracks(TimelineAsset timeline)
        {
            var result = new List<TrackAsset>();
            foreach (var root in timeline.GetRootTracks())
                AddTrackRecursive(root, result);
            return result;
        }

        private static List<TrackAsset> GetAllTracks(TrackAsset root)
        {
            var result = new List<TrackAsset>();
            if (root != null)
                AddTrackRecursive(root, result);
            return result;
        }

        private static void AddTrackRecursive(TrackAsset track, List<TrackAsset> result)
        {
            result.Add(track);
            foreach (var child in track.GetChildTracks())
                AddTrackRecursive(child, result);
        }

        private static UnityEngine.Object GetObjectRef(UnityEngine.Object target, string propertyName)
        {
            var so = new SerializedObject(target);
            return so.FindProperty(propertyName)?.objectReferenceValue;
        }

        private static List<UnityEngine.Object> GetObjectArray(UnityEngine.Object target, string propertyName)
        {
            var result = new List<UnityEngine.Object>();
            var so = new SerializedObject(target);
            var prop = so.FindProperty(propertyName);
            if (prop == null || !prop.isArray)
                return result;
            for (var i = 0; i < prop.arraySize; i++)
                result.Add(prop.GetArrayElementAtIndex(i).objectReferenceValue);
            return result;
        }

        private static List<string> ParseNames(string names)
        {
            if (string.IsNullOrWhiteSpace(names))
                return new List<string>();
            return names.Split(new[] { "\r\n", "\n", "\t", " ", ",", "，", ";", "；" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(x => x.Trim())
                .Where(x => !string.IsNullOrEmpty(x))
                .Distinct()
                .ToList();
        }

        private static long LocalId(UnityEngine.Object obj)
        {
            if (obj == null)
                return 0;
#pragma warning disable 0618
            return Unsupported.GetLocalIdentifierInFile(obj.GetInstanceID());
#pragma warning restore 0618
        }

        private static string GetTransformPath(Transform transform)
        {
            var names = new List<string>();
            while (transform != null)
            {
                names.Add(transform.name);
                transform = transform.parent;
            }
            names.Reverse();
            return string.Join("/", names);
        }

        private class ResolvedTimeline
        {
            public string PrefabPath;
            public string PrefabName;
            public string DirectorPath;
            public PlayableDirector Director;
            public string TimelinePath;
            public TimelineAsset Timeline;
        }
    }
}
