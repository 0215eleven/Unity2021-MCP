#pragma warning disable CS8632
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text;
using com.IvanMurzak.ReflectorNet.Utils;
using com.MiAO.MCP.Common;
using UnityEditor;
using UnityEngine;

namespace com.MiAO.MCP.UIAnim.Tools
{
    [McpPluginToolType]
    public class UIAnimKeyTools
    {
        [McpPluginTool("UIAnim_WriteKeys", Title = "Write keyframes for one element of a UI animation clip")]
        [Description("Write or replace keyframes of one property (scale / alpha / positionY) for one element path in a UI animation clip. Creates the curves if missing. Use it to build stagger animations, for example panel pops in fast and a sub element pops in later.")]
        public string WriteKeys(
            [Description("Asset path of the clip.")]
            string clipPath = null,
            [Description("Element path relative to the clip root, for example 'Center/nodeCommon/nodeDay'. Empty string means the clip root.")]
            string path = null,
            [Description("Property: scale | alpha | positionY.")]
            string property = null,
            [Description("Key times in seconds, comma separated and ascending, for example '0,0.15,0.35'.")]
            string times = null,
            [Description("Key values, comma separated, same count as times. scale: factor (for example '0.85,1'); alpha: '0,1'; positionY: pixel offset.")]
            string values = null)
        {
            return MainThread.Instance.Run(() =>
            {
                if (string.IsNullOrWhiteSpace(clipPath))
                    return "[Error] clipPath is required.";

                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath.Trim());
                if (clip == null)
                    return "[Error] AnimationClip not found at '" + clipPath + "'.";

                var prop = (property ?? "").Trim().ToLowerInvariant();
                if (prop != "scale" && prop != "alpha" && prop != "positiony")
                    return "[Error] property must be scale | alpha | positionY.";

                if (!TryParseNumbers(times, out var timeList))
                    return "[Error] times is empty or invalid.";
                if (!TryParseNumbers(values, out var valueList))
                    return "[Error] values is empty or invalid.";
                if (timeList.Count != valueList.Count)
                    return "[Error] times and values count mismatch: " + timeList.Count + " vs " + valueList.Count + ".";

                var elementPath = path == null ? "" : path.Trim();
                var bindings = BuildBindings(prop, elementPath);
                if (bindings.Count == 0)
                    return "[Error] unsupported property " + prop + ".";

                Undo.RegisterCompleteObjectUndo(clip, "UI anim write keys");
                foreach (var binding in bindings)
                {
                    var curve = new AnimationCurve();
                    for (var i = 0; i < timeList.Count; i++)
                    {
                        var value = binding.ValueMapper != null ? binding.ValueMapper(valueList[i]) : valueList[i];
                        curve.AddKey(new Keyframe(timeList[i], value));
                    }
                    for (var i = 0; i < curve.length; i++)
                    {
                        AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
                        AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
                    }
                    AnimationUtility.SetEditorCurve(clip, binding.Binding, curve);
                }

                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssets();

                return "[UIAnim_WriteKeys] clip=" + clip.name + " path=\"" + elementPath + "\" prop=" + prop
                    + " keys=" + timeList.Count + " curves=" + bindings.Count
                    + " duration=" + clip.length.ToString("F3") + "s";
            });
        }

        [McpPluginTool("UIAnim_RemoveKeys", Title = "Remove keyframe curves of one element")]
        [Description("Remove the keyframe curves of one property (scale / alpha / positionY) for one element path in a UI animation clip, so that property is no longer animated by the clip.")]
        public string RemoveKeys(
            [Description("Asset path of the clip.")]
            string clipPath = null,
            [Description("Element path relative to the clip root.")]
            string path = null,
            [Description("Property: scale | alpha | positionY.")]
            string property = null)
        {
            return MainThread.Instance.Run(() =>
            {
                if (string.IsNullOrWhiteSpace(clipPath))
                    return "[Error] clipPath is required.";
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath.Trim());
                if (clip == null)
                    return "[Error] AnimationClip not found at '" + clipPath + "'.";

                var prop = (property ?? "").Trim().ToLowerInvariant();
                var elementPath = path == null ? "" : path.Trim();
                var bindings = BuildBindings(prop, elementPath);
                if (bindings.Count == 0)
                    return "[Error] property must be scale | alpha | positionY.";

                Undo.RegisterCompleteObjectUndo(clip, "UI anim remove keys");
                var removed = 0;
                foreach (var target in bindings)
                {
                    AnimationUtility.SetEditorCurve(clip, target.Binding, null);
                    removed++;
                }
                EditorUtility.SetDirty(clip);
                AssetDatabase.SaveAssets();

                return "[UIAnim_RemoveKeys] clip=" + clip.name + " path=\"" + elementPath + "\" prop=" + prop + " removed=" + removed;
            });
        }

        private class CurveTarget
        {
            public EditorCurveBinding Binding;
            public Func<float, float> ValueMapper;
        }

        private static List<CurveTarget> BuildBindings(string property, string elementPath)
        {
            var result = new List<CurveTarget>();
            if (property == "scale")
            {
                result.Add(new CurveTarget { Binding = EditorCurveBinding.FloatCurve(elementPath, typeof(Transform), "m_LocalScale.x") });
                result.Add(new CurveTarget { Binding = EditorCurveBinding.FloatCurve(elementPath, typeof(Transform), "m_LocalScale.y") });
            }
            else if (property == "alpha")
            {
                result.Add(new CurveTarget { Binding = EditorCurveBinding.FloatCurve(elementPath, typeof(CanvasGroup), "m_Alpha") });
            }
            else if (property == "positiony")
            {
                result.Add(new CurveTarget { Binding = EditorCurveBinding.FloatCurve(elementPath, typeof(RectTransform), "m_AnchoredPosition.y") });
            }
            return result;
        }

        private static bool TryParseNumbers(string raw, out List<float> list)
        {
            list = new List<float>();
            if (string.IsNullOrWhiteSpace(raw))
                return false;
            var separators = new[] { ',', '\uFF0C', ';', ' ', '\t' };
            foreach (var part in raw.Split(separators, StringSplitOptions.RemoveEmptyEntries))
            {
                if (!float.TryParse(part.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
                    return false;
                list.Add(value);
            }
            return list.Count > 0;
        }
    }
}
