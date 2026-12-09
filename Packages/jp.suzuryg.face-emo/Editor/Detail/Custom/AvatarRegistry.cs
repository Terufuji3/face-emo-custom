using Suzuryg.FaceEmo.Components;
using Suzuryg.FaceEmo.Components.Settings;
using Suzuryg.FaceEmo.Detail.AV3;
using Suzuryg.FaceEmo.Domain;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDK3.Avatars.Components;

namespace Suzuryg.FaceEmo.Detail.Custom
{
    /// <summary>
    /// [custom] "Which avatars use which expression set".
    ///
    /// The registration list of one FaceEmo object is AV3Setting.TargetAvatar (row 0) followed by AV3Setting.SubTargetAvatars (row 1..).
    /// No serialized field is added or renamed, so scenes stay compatible with the upstream package in both directions.
    /// Row 0 is the avatar used for previews and for importing expressions; opening the editor from an avatar moves it to row 0.
    /// All rows receive the generated menu on Apply (upstream behaviour).
    /// </summary>
    public static class AvatarRegistry
    {
        // ------------------------------------------------------------------
        // Queries
        // ------------------------------------------------------------------

        /// <summary>Active FaceEmo objects in the loaded scenes, ordered by name. Inactive objects are ignored (same as upstream).</summary>
        public static List<FaceEmoLauncherComponent> GetAllLaunchers()
        {
            return Object.FindObjectsOfType<FaceEmoLauncherComponent>()
                .Where(x => x != null && x.AV3Setting != null)
                .OrderBy(x => x.name)
                .ThenBy(x => x.GetInstanceID())
                .ToList();
        }

        public static FaceEmoLauncherComponent FindLauncher(AV3Setting setting)
        {
            if (setting == null) { return null; }
            return Object.FindObjectsOfType<FaceEmoLauncherComponent>()
                .FirstOrDefault(x => x != null && ReferenceEquals(x.AV3Setting, setting));
        }

        public static int RowCount(AV3Setting setting)
        {
            EnsureLists(setting);
            return 1 + setting.SubTargetAvatars.Count;
        }

        public static VRCAvatarDescriptor GetRow(AV3Setting setting, int row)
        {
            EnsureLists(setting);
            if (row == 0) { return AsAvatar(setting.TargetAvatar); }
            if (row - 1 < setting.SubTargetAvatars.Count) { return AsAvatar(setting.SubTargetAvatars[row - 1]); }
            return null;
        }

        /// <summary>Registered avatars that still exist. Empty rows and duplicated rows are skipped.</summary>
        public static List<VRCAvatarDescriptor> GetRegistered(AV3Setting setting)
        {
            var result = new List<VRCAvatarDescriptor>();
            if (setting == null) { return result; }
            for (int row = 0; row < RowCount(setting); row++)
            {
                var avatar = GetRow(setting, row);
                if (avatar != null && !result.Any(x => ReferenceEquals(x, avatar))) { result.Add(avatar); }
            }
            return result;
        }

        public static bool IsRegistered(AV3Setting setting, VRCAvatarDescriptor avatar)
        {
            if (setting == null || avatar == null) { return false; }
            return GetRegistered(setting).Any(x => ReferenceEquals(x, avatar));
        }

        /// <summary>FaceEmo objects the avatar is registered to.</summary>
        public static List<FaceEmoLauncherComponent> FindLaunchersOf(VRCAvatarDescriptor avatar, AV3Setting except = null)
        {
            if (avatar == null) { return new List<FaceEmoLauncherComponent>(); }
            return GetAllLaunchers()
                .Where(x => !ReferenceEquals(x.AV3Setting, except) && IsRegistered(x.AV3Setting, avatar))
                .ToList();
        }

        /// <summary>Registered avatars of the setting that are also registered to other FaceEmo objects.</summary>
        public static List<(VRCAvatarDescriptor avatar, List<FaceEmoLauncherComponent> others)> FindOverlaps(AV3Setting setting)
        {
            var result = new List<(VRCAvatarDescriptor avatar, List<FaceEmoLauncherComponent> others)>();
            if (setting == null) { return result; }

            var otherLaunchers = GetAllLaunchers().Where(x => !ReferenceEquals(x.AV3Setting, setting)).ToList();
            if (!otherLaunchers.Any()) { return result; }

            foreach (var avatar in GetRegistered(setting))
            {
                var others = otherLaunchers.Where(x => IsRegistered(x.AV3Setting, avatar)).ToList();
                if (others.Any()) { result.Add((avatar, others)); }
            }
            return result;
        }

        /// <summary>
        /// FaceEmo objects whose generated menu prefab is placed inside the avatar.
        /// Used to suggest "this avatar probably belongs to that expression set" for an avatar that is not registered anywhere
        /// (typically a duplicated avatar).
        /// </summary>
        public static List<FaceEmoLauncherComponent> FindOwnersByPrefab(VRCAvatarDescriptor avatar)
        {
            var result = new List<FaceEmoLauncherComponent>();
            if (avatar == null) { return result; }

            var child = avatar.transform.Find(AV3Constants.MARootObjectName);
            if (child == null) { return result; }

            var instancePath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(child.gameObject);
            if (string.IsNullOrEmpty(instancePath)) { return result; }

            foreach (var launcher in GetAllLaunchers())
            {
                var prefab = launcher.AV3Setting.MARootObjectPrefab;
                if (prefab == null) { continue; }
                var prefabPath = AssetDatabase.GetAssetPath(prefab);
                if (!string.IsNullOrEmpty(prefabPath) && prefabPath == instancePath) { result.Add(launcher); }
            }
            return result;
        }

        public static string JoinNames(IEnumerable<FaceEmoLauncherComponent> launchers)
        {
            return string.Join(" / ", launchers.Where(x => x != null).Select(x => x.name));
        }

        // ------------------------------------------------------------------
        // Mutations (all of them can be undone with Ctrl+Z)
        // ------------------------------------------------------------------

        /// <summary>Adds the avatar to the list. Does nothing when it is already there. Overlap with other FaceEmo objects is NOT checked here.</summary>
        public static void Register(AV3Setting setting, VRCAvatarDescriptor avatar)
        {
            if (setting == null || avatar == null || IsRegistered(setting, avatar)) { return; }

            Begin(setting, CustomLoc.Undo_Register);
            if (setting.TargetAvatar == null)
            {
                setting.TargetAvatar = avatar;
            }
            else
            {
                var emptyIndex = setting.SubTargetAvatars.FindIndex(x => x == null);
                if (emptyIndex >= 0) { setting.SubTargetAvatars[emptyIndex] = avatar; }
                else { setting.SubTargetAvatars.Add(avatar); }
            }
            End(setting);
        }

        /// <summary>Removes the avatar (and its rows) from the list. Returns the number of additional-setting objects that could not be remapped.</summary>
        public static int Unregister(AV3Setting setting, VRCAvatarDescriptor avatar)
        {
            if (setting == null || avatar == null || !IsRegistered(setting, avatar)) { return 0; }

            Begin(setting, CustomLoc.Undo_Unregister);
            setting.SubTargetAvatars.RemoveAll(x => ReferenceEquals(x, avatar));
            var failed = 0;
            if (ReferenceEquals(setting.TargetAvatar, avatar)) { failed = RemoveRowZero(setting); }
            ForgetCheckpoint(setting, avatar);
            End(setting);
            return failed;
        }

        /// <summary>Removes one row. Returns the number of additional-setting objects that could not be remapped.</summary>
        public static int RemoveRow(AV3Setting setting, int row)
        {
            if (setting == null || row < 0 || row >= RowCount(setting)) { return 0; }

            Begin(setting, CustomLoc.Undo_EditRows);
            var removed = GetRow(setting, row);
            var failed = 0;
            if (row == 0) { failed = RemoveRowZero(setting); }
            else { setting.SubTargetAvatars.RemoveAt(row - 1); }
            if (removed != null && !IsRegistered(setting, removed)) { ForgetCheckpoint(setting, removed); }
            End(setting);
            return failed;
        }

        public static void AddEmptyRow(AV3Setting setting)
        {
            if (setting == null) { return; }
            Begin(setting, CustomLoc.Undo_EditRows);
            setting.SubTargetAvatars.Add(null);
            End(setting);
        }

        /// <summary>Puts the avatar (or null) into the row. Overlap is NOT checked here. Returns the number of objects that could not be remapped.</summary>
        public static int SetRow(AV3Setting setting, int row, VRCAvatarDescriptor avatar)
        {
            if (setting == null || row < 0 || row >= RowCount(setting)) { return 0; }

            Begin(setting, CustomLoc.Undo_EditRows);
            var old = GetRow(setting, row);
            var failed = 0;
            if (row == 0)
            {
                setting.TargetAvatar = avatar;
                if (old != null && avatar != null) { failed = Remap(setting, old.transform, avatar.transform); }
            }
            else
            {
                setting.SubTargetAvatars[row - 1] = avatar;
            }
            if (old != null && !IsRegistered(setting, old)) { ForgetCheckpoint(setting, old); }
            End(setting);
            return failed;
        }

        /// <summary>
        /// Sets a row from the Inspector, enforcing "an avatar belongs to only one expression set".
        /// Shows dialogs, so it must not be called in the middle of an IMGUI layout (use EditorApplication.delayCall).
        /// </summary>
        public static void SetRowInteractive(AV3Setting setting, int row, VRCAvatarDescriptor avatar)
        {
            if (setting == null || row < 0 || row >= RowCount(setting)) { return; }
            if (ReferenceEquals(GetRow(setting, row), avatar)) { return; }

            var failed = 0;
            if (avatar != null)
            {
                if (IsRegistered(setting, avatar))
                {
                    EditorUtility.DisplayDialog(DomainConstants.SystemName, CustomLoc.Dialog_AlreadyInThisSet(avatar.gameObject.name), "OK");
                    return;
                }

                var others = FindLaunchersOf(avatar, except: setting);
                if (others.Any())
                {
                    var self = FindLauncher(setting);
                    var message = CustomLoc.Dialog_RegisteredElsewhere(avatar.gameObject.name, JoinNames(others), self != null ? self.name : DomainConstants.SystemName);
                    if (!EditorUtility.DisplayDialog(DomainConstants.SystemName, message, CustomLoc.Dialog_Move, CustomLoc.Common_Cancel)) { return; }

                    foreach (var other in others) { failed += Unregister(other.AV3Setting, avatar); }
                }
            }

            failed += SetRow(setting, row, avatar);
            NotifyRemapFailure(failed);
        }

        /// <summary>
        /// Makes the avatar row 0 (the preview avatar). The previous row 0 takes the avatar's old row, so nobody leaves the list.
        /// References of the additional settings that point into the previous row 0 are moved to the same path in the new one.
        /// Returns the number of objects that could not be remapped.
        /// </summary>
        public static int MakeTarget(AV3Setting setting, VRCAvatarDescriptor avatar)
        {
            if (setting == null || avatar == null || ReferenceEquals(setting.TargetAvatar, avatar)) { return 0; }
            if (!IsRegistered(setting, avatar)) { return 0; }

            Begin(setting, CustomLoc.Undo_SwitchPreview);
            var old = AsAvatar(setting.TargetAvatar);
            var index = setting.SubTargetAvatars.FindIndex(x => ReferenceEquals(x, avatar));
            // When row 0 was empty (deleted avatar), the empty row moves down instead of disappearing.
            if (index >= 0) { setting.SubTargetAvatars[index] = old; }
            setting.SubTargetAvatars.RemoveAll(x => ReferenceEquals(x, avatar));
            setting.TargetAvatar = avatar;

            var failed = old != null ? Remap(setting, old.transform, avatar.transform) : 0;
            End(setting);
            return failed;
        }

        /// <summary>
        /// When row 0 is empty (its avatar was deleted) but other avatars remain, one of them becomes row 0,
        /// because the editor window needs an avatar for previews. Prefers the given avatar.
        /// </summary>
        public static void PromoteIfNeeded(AV3Setting setting, VRCAvatarDescriptor preferred)
        {
            if (setting == null || setting.TargetAvatar != null) { return; }

            var registered = GetRegistered(setting);
            if (!registered.Any()) { return; }

            var next = preferred != null && registered.Any(x => ReferenceEquals(x, preferred)) ? preferred : registered.First();
            MakeTarget(setting, next);
        }

        public static void NotifyRemapFailure(int failed)
        {
            if (failed <= 0) { return; }
            EditorUtility.DisplayDialog(DomainConstants.SystemName, CustomLoc.Dialog_RemapFailed(failed), "OK");
        }

        // ------------------------------------------------------------------
        // Internals
        // ------------------------------------------------------------------

        private static VRCAvatarDescriptor AsAvatar(MonoBehaviour behaviour)
        {
            return behaviour != null ? behaviour as VRCAvatarDescriptor : null;
        }

        private static void EnsureLists(AV3Setting setting)
        {
            if (setting.SubTargetAvatars == null) { setting.SubTargetAvatars = new List<MonoBehaviour>(); }
        }

        private static void Begin(AV3Setting setting, string undoName)
        {
            EnsureLists(setting);
            Undo.RecordObject(setting, undoName);
        }

        private static void End(AV3Setting setting)
        {
            EditorUtility.SetDirty(setting);
            var launcher = FindLauncher(setting);
            if (launcher != null)
            {
                EditorUtility.SetDirty(launcher);
                if (launcher.gameObject.scene.IsValid()) { EditorSceneManager.MarkSceneDirty(launcher.gameObject.scene); }
            }
        }

        /// <summary>Row 0 is removed and the next row (if any) moves up.</summary>
        private static int RemoveRowZero(AV3Setting setting)
        {
            var old = AsAvatar(setting.TargetAvatar);
            if (setting.SubTargetAvatars.Count == 0)
            {
                setting.TargetAvatar = null;
                return 0;
            }

            var next = AsAvatar(setting.SubTargetAvatars[0]);
            setting.SubTargetAvatars.RemoveAt(0);
            setting.TargetAvatar = next;
            return old != null && next != null ? Remap(setting, old.transform, next.transform) : 0;
        }

        /// <summary>
        /// Upstream offers "restore from backup" when an avatar has a checkpoint but no FaceEmo object targets it.
        /// When the user removes an avatar from a list on purpose, that offer would be a trap, so the checkpoint forgets the avatar.
        /// </summary>
        private static void ForgetCheckpoint(AV3Setting setting, VRCAvatarDescriptor avatar)
        {
            var launcher = FindLauncher(setting);
            if (launcher == null) { return; }
            var checkpoint = launcher.GetComponent<RestorationCheckpoint>();
            if (checkpoint == null || !ReferenceEquals(checkpoint.TargetAvatar, avatar)) { return; }

            Undo.RecordObject(checkpoint, CustomLoc.Undo_Unregister);
            checkpoint.TargetAvatar = null;
            EditorUtility.SetDirty(checkpoint);
        }

        private static int Remap(AV3Setting setting, Transform oldRoot, Transform newRoot)
        {
            var failed = 0;

            if (setting.AdditionalSkinnedMeshes != null)
            {
                for (int i = 0; i < setting.AdditionalSkinnedMeshes.Count; i++)
                {
                    var source = setting.AdditionalSkinnedMeshes[i];
                    if (source == null || !source.transform.IsChildOf(oldRoot)) { continue; }
                    var mapped = MapTransform(source.transform, oldRoot, newRoot);
                    var component = mapped != null ? mapped.GetComponent<SkinnedMeshRenderer>() : null;
                    if (component != null) { setting.AdditionalSkinnedMeshes[i] = component; }
                    else { failed++; }
                }
            }

            failed += RemapObjects(setting.AdditionalToggleObjects, oldRoot, newRoot);
            failed += RemapObjects(setting.AdditionalTransformObjects, oldRoot, newRoot);

            if (setting.ContactReceivers != null)
            {
                for (int i = 0; i < setting.ContactReceivers.Count; i++)
                {
                    var source = setting.ContactReceivers[i];
                    if (source == null || !source.transform.IsChildOf(oldRoot)) { continue; }
                    var mapped = MapTransform(source.transform, oldRoot, newRoot);
                    var component = mapped != null ? mapped.GetComponent(source.GetType()) as MonoBehaviour : null;
                    if (component != null) { setting.ContactReceivers[i] = component; }
                    else { failed++; }
                }
            }

            return failed;
        }

        private static int RemapObjects(List<GameObject> objects, Transform oldRoot, Transform newRoot)
        {
            if (objects == null) { return 0; }

            var failed = 0;
            for (int i = 0; i < objects.Count; i++)
            {
                var source = objects[i];
                if (source == null || !source.transform.IsChildOf(oldRoot)) { continue; }
                var mapped = MapTransform(source.transform, oldRoot, newRoot);
                if (mapped != null) { objects[i] = mapped.gameObject; }
                else { failed++; }
            }
            return failed;
        }

        private static Transform MapTransform(Transform source, Transform oldRoot, Transform newRoot)
        {
            if (ReferenceEquals(source, oldRoot)) { return newRoot; }
            var relativePath = AnimationUtility.CalculateTransformPath(source, oldRoot);
            return string.IsNullOrEmpty(relativePath) ? newRoot : newRoot.Find(relativePath);
        }
    }
}
