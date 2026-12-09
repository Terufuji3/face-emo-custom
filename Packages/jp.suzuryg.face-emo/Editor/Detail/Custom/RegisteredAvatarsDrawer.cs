using Suzuryg.FaceEmo.Components;
using Suzuryg.FaceEmo.Components.Settings;
using Suzuryg.FaceEmo.Detail.View;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Suzuryg.FaceEmo.Detail.Custom
{
    /// <summary>
    /// [custom] Inspector UI for the registration list.
    /// Replaces upstream's launch button, "Target avatar" field and "sub avatars" list with one list:
    ///   [avatar field] [Open with this avatar] [x]
    /// Every change goes through AvatarRegistry after the current GUI pass (EditorApplication.delayCall),
    /// because the changes may show dialogs and must not fight with the SerializedObject used by InspectorView.
    /// </summary>
    public class RegisteredAvatarsDrawer
    {
        private const double OverlapCacheSeconds = 0.5;

        private readonly AV3Setting _setting;

        private GUIStyle _titleStyle;
        private GUIStyle _warningStyle;
        private GUIStyle _noteStyle;

        private double _overlapCachedAt = double.MinValue;
        private Dictionary<int, string> _overlapByAvatarId = new Dictionary<int, string>();

        public RegisteredAvatarsDrawer(AV3Setting setting)
        {
            _setting = setting;
        }

        /// <param name="showOpenButtons">False inside the editor window's own inspector, where "open" makes no sense.</param>
        /// <param name="onOpen">Called (outside of the GUI pass) when "Open with this avatar" is pressed.</param>
        public void OnGUI(bool showOpenButtons, bool showHints, Action<VRCAvatarDescriptor> onOpen)
        {
            if (_setting == null) { return; }
            InitStyles();
            RefreshOverlapCache();

            GUILayout.Label(CustomLoc.Registered_Title, _titleStyle);
            if (showHints)
            {
                HelpBoxDrawer.InfoLayout(CustomLoc.Registered_Help);
            }

            var setting = _setting;
            var rowCount = AvatarRegistry.RowCount(setting);
            var avatars = new List<VRCAvatarDescriptor>();
            for (int row = 0; row < rowCount; row++) { avatars.Add(AvatarRegistry.GetRow(setting, row)); }

            for (int row = 0; row < rowCount; row++)
            {
                var current = avatars[row];
                var capturedRow = row;

                using (new EditorGUILayout.HorizontalScope())
                {
                    // Avatar field
                    var selected = EditorGUILayout.ObjectField(current, typeof(VRCAvatarDescriptor), allowSceneObjects: true) as VRCAvatarDescriptor;
                    if (!ReferenceEquals(selected, current))
                    {
                        var capturedAvatar = selected;
                        EditorApplication.delayCall += () => AvatarRegistry.SetRowInteractive(setting, capturedRow, capturedAvatar);
                    }

                    // Mark of the preview avatar
                    if (row == 0 && current != null && rowCount > 1)
                    {
                        GUILayout.Label(new GUIContent(CustomLoc.Registered_PreviewMark, CustomLoc.Registered_PreviewTooltip), _noteStyle, GUILayout.ExpandWidth(false));
                    }

                    // Open button
                    if (showOpenButtons)
                    {
                        using (new EditorGUI.DisabledScope(current == null))
                        {
                            if (GUILayout.Button(new GUIContent(CustomLoc.Registered_Open, CustomLoc.Registered_OpenTooltip), GUILayout.ExpandWidth(false)))
                            {
                                var capturedAvatar = current;
                                EditorApplication.delayCall += () => onOpen?.Invoke(capturedAvatar);
                            }
                        }
                    }

                    // Remove button (the last remaining row is only cleared)
                    using (new EditorGUI.DisabledScope(rowCount == 1 && current == null))
                    {
                        if (GUILayout.Button(new GUIContent(CustomLoc.Registered_Remove, CustomLoc.Registered_RemoveTooltip), GUILayout.Width(22)))
                        {
                            EditorApplication.delayCall += () =>
                            {
                                var failed = AvatarRegistry.RemoveRow(setting, capturedRow);
                                AvatarRegistry.NotifyRemapFailure(failed);
                            };
                        }
                    }
                }

                // Notes under the row
                if (current == null)
                {
                    if (rowCount > 1) { GUILayout.Label(CustomLoc.Registered_EmptyRow, _noteStyle); }
                    continue;
                }

                if (_overlapByAvatarId.TryGetValue(current.GetInstanceID(), out var others))
                {
                    GUILayout.Label(new GUIContent("⚠ " + CustomLoc.Registered_Overlap(others)), _warningStyle);
                }

                if (avatars.Where((x, i) => i != row && ReferenceEquals(x, current)).Any())
                {
                    GUILayout.Label(new GUIContent("⚠ " + CustomLoc.Registered_DuplicateRow), _warningStyle);
                }
            }

            if (!avatars.Any(x => x != null))
            {
                GUILayout.Label(CustomLoc.Registered_Unused, _noteStyle);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(CustomLoc.Registered_AddRow, GUILayout.ExpandWidth(false)))
                {
                    EditorApplication.delayCall += () => AvatarRegistry.AddEmptyRow(setting);
                }
            }
        }

        private void RefreshOverlapCache()
        {
            var now = EditorApplication.timeSinceStartup;
            if (now - _overlapCachedAt < OverlapCacheSeconds && now >= _overlapCachedAt) { return; }
            _overlapCachedAt = now;

            _overlapByAvatarId = new Dictionary<int, string>();
            foreach (var overlap in AvatarRegistry.FindOverlaps(_setting))
            {
                _overlapByAvatarId[overlap.avatar.GetInstanceID()] = AvatarRegistry.JoinNames(overlap.others);
            }
        }

        private void InitStyles()
        {
            if (_titleStyle != null) { return; }

            _titleStyle = new GUIStyle(EditorStyles.boldLabel);

            _warningStyle = new GUIStyle(EditorStyles.wordWrappedLabel);
            _warningStyle.normal.textColor = new Color(0.95f, 0.45f, 0.1f);

            _noteStyle = new GUIStyle(EditorStyles.wordWrappedMiniLabel);
        }
    }
}
