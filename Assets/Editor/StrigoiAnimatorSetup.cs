#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HommClone.EditorTools
{
    /// <summary>
    /// Auto-configures the rigged Strigoi base FBX and Mixamo animation FBX clips as Humanoid,
    /// builds Assets/Models/Animations/Strigoi/StrigoiAnimator.controller via UnityEditor.Animations,
    /// and wires the controller onto the Strigoi prefab without modifying its child Y-offset or LODGroup.
    /// </summary>
    public static class StrigoiAnimatorSetup
    {
        private const string BaseModelPreferredPath = "Assets/Models/Strigoi.fbx";
        private const string AnimationsStrigoiFolder = "Assets/Models/Animations/Strigoi";
        private const string AnimationsFallbackFolder = "Assets/Models/Animations";
        private const string ControllerOutputPath = "Assets/Models/Animations/Strigoi/StrigoiAnimator.controller";
        private const string PrefabSearchFolder = "Assets/Prefabs/CreaturePrefabs/ChallangesTroops";

        private enum ClipSlot
        {
            Idle,
            Move,
            Attack,
            Cast,
            Hit,
            Die
        }

        [MenuItem("Tools/HoMM/Setup Strigoi Animator")]
        public static void SetupStrigoiAnimator()
        {
            var report = new StringBuilder();
            report.AppendLine("[StrigoiAnimatorSetup] Starting Strigoi Humanoid & Animator setup...");

            // 1. Locate and configure base rigged Strigoi FBX (With Skin)
            string baseFbxPath = FindBaseStrigoiFbx();
            if (string.IsNullOrEmpty(baseFbxPath))
            {
                Debug.LogError("[StrigoiAnimatorSetup] Could not locate base Strigoi FBX under Assets/Models/.");
                return;
            }

            Avatar strigoiAvatar = ConfigureBaseStrigoiAvatar(baseFbxPath);
            if (strigoiAvatar == null)
            {
                Debug.LogError($"[StrigoiAnimatorSetup] Failed to generate Humanoid Avatar from '{baseFbxPath}'.");
                return;
            }
            report.AppendLine($"  Base FBX configured (Human / CreateFromThisModel): {baseFbxPath} -> Avatar '{strigoiAvatar.name}'");

            // 2. Locate and configure the 6 Mixamo animation FBX files
            string animSearchFolder = ResolveAnimationSearchFolder();
            Dictionary<ClipSlot, string> matchedFbxPaths = DiscoverAnimationFbxPaths(animSearchFolder);
            if (matchedFbxPaths.Count == 0)
            {
                Debug.LogError($"[StrigoiAnimatorSetup] No Mixamo animation FBX files found in '{AnimationsStrigoiFolder}' or '{AnimationsFallbackFolder}'.");
                return;
            }

            var extractedClips = new Dictionary<ClipSlot, AnimationClip>();
            foreach (ClipSlot slot in Enum.GetValues(typeof(ClipSlot)))
            {
                if (!matchedFbxPaths.TryGetValue(slot, out string clipFbxPath))
                {
                    Debug.LogWarning($"[StrigoiAnimatorSetup] No FBX matched slot '{slot}' in '{animSearchFolder}'. State will be created without a clip.");
                    continue;
                }

                bool shouldLoop = (slot == ClipSlot.Idle || slot == ClipSlot.Move);
                AnimationClip clip = ConfigureAnimationFbx(clipFbxPath, strigoiAvatar, shouldLoop);
                if (clip != null)
                {
                    extractedClips[slot] = clip;
                    report.AppendLine($"  [{slot}] {Path.GetFileName(clipFbxPath)} -> Clip '{clip.name}' (loopTime={shouldLoop})");
                }
                else
                {
                    Debug.LogWarning($"[StrigoiAnimatorSetup] Reimported '{clipFbxPath}' for slot '{slot}', but no AnimationClip was extracted.");
                }
            }

            // 3. Generate Assets/Models/Animations/Strigoi/StrigoiAnimator.controller
            EnsureAssetFolderExists(AnimationsStrigoiFolder);
            AnimatorController controller = BuildStrigoiController(ControllerOutputPath, extractedClips);
            if (controller == null)
            {
                Debug.LogError($"[StrigoiAnimatorSetup] Failed to create AnimatorController at '{ControllerOutputPath}'.");
                return;
            }
            report.AppendLine($"  Built AnimatorController: {ControllerOutputPath}");

            // 4. Assign controller onto the Strigoi prefab without altering child Y-offset (-0.3) or LODGroup
            string prefabPath = FindStrigoiPrefab();
            if (string.IsNullOrEmpty(prefabPath))
            {
                Debug.LogWarning($"[StrigoiAnimatorSetup] Controller built, but no Strigoi prefab was found under '{PrefabSearchFolder}'.");
            }
            else
            {
                bool wired = AssignControllerToPrefab(prefabPath, controller, strigoiAvatar);
                if (wired)
                {
                    report.AppendLine($"  Wired controller onto prefab: {prefabPath} (child Y-offset and LODGroup preserved)");
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log(report.ToString().TrimEnd());
        }

        private static string FindBaseStrigoiFbx()
        {
            if (AssetImporter.GetAtPath(BaseModelPreferredPath) is ModelImporter)
            {
                return BaseModelPreferredPath;
            }

            string[] guids = AssetDatabase.FindAssets("Strigoi t:Model", new[] { "Assets/Models" });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path)) continue;
                if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                if (path.IndexOf("/Animations/", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                return path;
            }
            return null;
        }

        private static Avatar ConfigureBaseStrigoiAvatar(string baseFbxPath)
        {
            ModelImporter importer = AssetImporter.GetAtPath(baseFbxPath) as ModelImporter;
            if (importer == null) return null;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.SaveAndReimport();

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(baseFbxPath);
            Avatar fallbackAvatar = null;
            for (int i = 0; i < subAssets.Length; i++)
            {
                Avatar av = subAssets[i] as Avatar;
                if (av == null) continue;
                if (av.isValid && av.isHuman) return av;
                if (fallbackAvatar == null) fallbackAvatar = av;
            }
            return fallbackAvatar;
        }

        private static string ResolveAnimationSearchFolder()
        {
            if (AssetDatabase.IsValidFolder(AnimationsStrigoiFolder))
            {
                string[] strigoiFbx = FindFbxAssetsInFolder(AnimationsStrigoiFolder);
                if (strigoiFbx.Length > 0)
                {
                    return AnimationsStrigoiFolder;
                }
            }

            if (AssetDatabase.IsValidFolder(AnimationsFallbackFolder))
            {
                return AnimationsFallbackFolder;
            }

            return "Assets/Models";
        }

        private static string[] FindFbxAssetsInFolder(string folderPath)
        {
            var results = new List<string>();
            string[] guids = AssetDatabase.FindAssets("t:Model", new[] { folderPath });
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path)) continue;
                if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                if (string.Equals(path, BaseModelPreferredPath, StringComparison.OrdinalIgnoreCase)) continue;
                results.Add(path);
            }
            results.Sort(StringComparer.OrdinalIgnoreCase);
            return results.ToArray();
        }

        private static Dictionary<ClipSlot, string> DiscoverAnimationFbxPaths(string folderPath)
        {
            var map = new Dictionary<ClipSlot, string>();
            string[] fbxPaths = FindFbxAssetsInFolder(folderPath);

            for (int i = 0; i < fbxPaths.Length; i++)
            {
                string path = fbxPaths[i];
                string lowerName = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();

                // Match Cast ("cast", "magic", "spell") BEFORE Attack so "Magic Area Attack" maps to Cast
                if (!map.ContainsKey(ClipSlot.Cast) &&
                    (lowerName.Contains("cast") || lowerName.Contains("magic") || lowerName.Contains("spell")))
                {
                    map[ClipSlot.Cast] = path;
                    continue;
                }

                if (!map.ContainsKey(ClipSlot.Die) &&
                    (lowerName.Contains("death") || lowerName.Contains("die")))
                {
                    map[ClipSlot.Die] = path;
                    continue;
                }

                if (!map.ContainsKey(ClipSlot.Hit) &&
                    (lowerName.Contains("damage") || lowerName.Contains("hit") || lowerName.Contains("impact")))
                {
                    map[ClipSlot.Hit] = path;
                    continue;
                }

                if (!map.ContainsKey(ClipSlot.Attack) &&
                    (lowerName.Contains("attack") || lowerName.Contains("slash") || lowerName.Contains("strike")))
                {
                    map[ClipSlot.Attack] = path;
                    continue;
                }

                if (!map.ContainsKey(ClipSlot.Move) &&
                    (lowerName.Contains("move") || lowerName.Contains("walk") || lowerName.Contains("run")))
                {
                    map[ClipSlot.Move] = path;
                    continue;
                }

                if (!map.ContainsKey(ClipSlot.Idle) && lowerName.Contains("idle"))
                {
                    map[ClipSlot.Idle] = path;
                }
            }

            return map;
        }

        private static AnimationClip ConfigureAnimationFbx(string fbxPath, Avatar sourceAvatar, bool shouldLoop)
        {
            ModelImporter importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return null;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = sourceAvatar;
            importer.importAnimation = true;

            // Save first if defaultClipAnimations needs a fresh Humanoid pass
            ModelImporterClipAnimation[] clips = importer.clipAnimations;
            if (clips == null || clips.Length == 0)
            {
                clips = importer.defaultClipAnimations;
            }
            if (clips == null || clips.Length == 0)
            {
                importer.SaveAndReimport();
                clips = importer.defaultClipAnimations;
            }

            if (clips != null && clips.Length > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    clips[i].loopTime = shouldLoop;
                    clips[i].loopPose = shouldLoop;
                    // Bake root transforms into pose so grid-based units stay anchored on their hex
                    clips[i].lockRootRotation = true;
                    clips[i].lockRootHeightY = true;
                    clips[i].lockRootPositionXZ = true;
                    clips[i].keepOriginalOrientation = true;
                    clips[i].keepOriginalPositionY = true;
                    clips[i].keepOriginalPositionXZ = true;
                }
                importer.clipAnimations = clips;
            }

            importer.SaveAndReimport();

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                AnimationClip clip = subAssets[i] as AnimationClip;
                if (clip == null) continue;
                if (clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
                return clip;
            }
            return null;
        }

        private static AnimatorController BuildStrigoiController(string controllerPath, Dictionary<ClipSlot, AnimationClip> clips)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) != null)
            {
                AssetDatabase.DeleteAsset(controllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            if (controller == null) return null;

            // Parameters
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Cast", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // States
            AnimatorState idleState = sm.AddState("Idle", new Vector3(260f, 110f, 0f));
            AnimatorState moveState = sm.AddState("Move", new Vector3(540f, 110f, 0f));
            AnimatorState attackState = sm.AddState("Attack", new Vector3(260f, -60f, 0f));
            AnimatorState castState = sm.AddState("Cast", new Vector3(520f, -60f, 0f));
            AnimatorState hitState = sm.AddState("Hit", new Vector3(260f, 260f, 0f));
            AnimatorState dieState = sm.AddState("Die", new Vector3(520f, 260f, 0f));

            sm.defaultState = idleState;

            if (clips.TryGetValue(ClipSlot.Idle, out AnimationClip idleClip)) idleState.motion = idleClip;
            if (clips.TryGetValue(ClipSlot.Move, out AnimationClip moveClip)) moveState.motion = moveClip;
            if (clips.TryGetValue(ClipSlot.Attack, out AnimationClip attackClip)) attackState.motion = attackClip;
            if (clips.TryGetValue(ClipSlot.Cast, out AnimationClip castClip)) castState.motion = castClip;
            if (clips.TryGetValue(ClipSlot.Hit, out AnimationClip hitClip)) hitState.motion = hitClip;
            if (clips.TryGetValue(ClipSlot.Die, out AnimationClip dieClip)) dieState.motion = dieClip;

            // Transitions: Idle <-> Move on IsMoving
            AnimatorStateTransition idleToMove = idleState.AddTransition(moveState);
            idleToMove.hasExitTime = false;
            idleToMove.duration = 0.12f;
            idleToMove.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");

            AnimatorStateTransition moveToIdle = moveState.AddTransition(idleState);
            moveToIdle.hasExitTime = false;
            moveToIdle.duration = 0.12f;
            moveToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

            // Any State -> Attack / Cast / Hit -> Idle (on exit time)
            AddAnyStateOneShot(sm, attackState, idleState, "Attack", enterDuration: 0.08f, exitTime: 0.90f, exitDuration: 0.12f);
            AddAnyStateOneShot(sm, castState, idleState, "Cast", enterDuration: 0.08f, exitTime: 0.90f, exitDuration: 0.12f);
            AddAnyStateOneShot(sm, hitState, idleState, "Hit", enterDuration: 0.06f, exitTime: 0.88f, exitDuration: 0.12f);

            // Any State -> Die (no exit transition)
            AnimatorStateTransition anyToDie = sm.AddAnyStateTransition(dieState);
            anyToDie.hasExitTime = false;
            anyToDie.duration = 0.08f;
            anyToDie.canTransitionToSelf = false;
            anyToDie.AddCondition(AnimatorConditionMode.If, 0f, "Die");

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void AddAnyStateOneShot(
            AnimatorStateMachine sm,
            AnimatorState actionState,
            AnimatorState returnState,
            string triggerName,
            float enterDuration,
            float exitTime,
            float exitDuration)
        {
            AnimatorStateTransition enter = sm.AddAnyStateTransition(actionState);
            enter.hasExitTime = false;
            enter.duration = enterDuration;
            enter.canTransitionToSelf = true;
            enter.AddCondition(AnimatorConditionMode.If, 0f, triggerName);

            AnimatorStateTransition exit = actionState.AddTransition(returnState);
            exit.hasExitTime = true;
            exit.exitTime = exitTime;
            exit.duration = exitDuration;
        }

        private static string FindStrigoiPrefab()
        {
            if (AssetDatabase.IsValidFolder(PrefabSearchFolder))
            {
                string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { PrefabSearchFolder });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    if (!string.IsNullOrEmpty(path) && path.IndexOf("Strigoi", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return path;
                    }
                }
            }

            string[] fallbackGuids = AssetDatabase.FindAssets("Strigoi t:Prefab", new[] { "Assets/Prefabs" });
            if (fallbackGuids.Length > 0)
            {
                return AssetDatabase.GUIDToAssetPath(fallbackGuids[0]);
            }
            return null;
        }

        private static bool AssignControllerToPrefab(string prefabPath, AnimatorController controller, Avatar strigoiAvatar)
        {
            GameObject prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
            if (prefabRoot == null)
            {
                Debug.LogError($"[StrigoiAnimatorSetup] Could not load prefab contents at '{prefabPath}'.");
                return false;
            }

            try
            {
                Animator animator = prefabRoot.GetComponentInChildren<Animator>(true);
                if (animator == null)
                {
                    // Prefer the nested model child so root scale and child Y-offset (-0.3) / LODGroup stay untouched
                    Transform targetTransform = prefabRoot.transform.childCount > 0
                        ? prefabRoot.transform.GetChild(0)
                        : prefabRoot.transform;
                    animator = targetTransform.gameObject.AddComponent<Animator>();
                }

                animator.runtimeAnimatorController = controller;
                if (animator.avatar == null && strigoiAvatar != null)
                {
                    animator.avatar = strigoiAvatar;
                }
                animator.applyRootMotion = false;

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
                return true;
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(prefabRoot);
            }
        }

        private static void EnsureAssetFolderExists(string targetFolder)
        {
            if (AssetDatabase.IsValidFolder(targetFolder)) return;

            string[] parts = targetFolder.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
#endif
