#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace SaveWaterEG.EditorTools
{
    /// <summary>
    /// Configures imported character FBX files (textures, materials, Avatar, looping Idle/Walk/Run clips),
    /// builds AnimatorControllers with a "Speed" float parameter, and saves ready-to-play
    /// prefabs into Assets/Resources/Characters/ and Assets/Resources/Characters/NPCs/.
    /// </summary>
    [InitializeOnLoad]
    public static class CharacterSetupImporter
    {
        const string SetupVersion = "v4";
        const string VersionFile = "Assets/Models/Characters/setup_version.txt";

        const string PlayableModelsDir = "Assets/Models/Characters/Playable";
        const string NpcModelsDir = "Assets/Models/Characters/NPCs";
        const string TexturesRoot = "Assets/Models/Characters/Textures";
        const string MaterialsRoot = "Assets/Models/Characters/Materials";
        const string AnimatorsDir = "Assets/Models/Characters/Animators";
        const string ResourcesCharsDir = "Assets/Resources/Characters";
        const string ResourcesNpcsDir = "Assets/Resources/Characters/NPCs";

        struct CharEntry
        {
            public string fbxPath;
            public string prefabPath;
            public string charKey;
            public bool withAnimator;
        }

        static CharacterSetupImporter()
        {
            EditorApplication.delayCall += () => SetupAll(false);
        }

        [MenuItem("SaveWaterEG/Setup Character Prefabs & Animations")]
        public static void ForceSetup()
        {
            SetupAll(true);
        }

        public static void SetupBatch()
        {
            SetupAll(true);
        }

        static void SetupAll(bool force)
        {
            if (!AssetDatabase.IsValidFolder(PlayableModelsDir) && !AssetDatabase.IsValidFolder(NpcModelsDir))
                return;

            if (!force && IsUpToDate())
                return;

            EnsureFolder("Assets/Models/Characters", "Textures");
            EnsureFolder("Assets/Models/Characters", "Materials");
            EnsureFolder("Assets/Models/Characters", "Animators");
            EnsureFolder("Assets", "Resources");
            EnsureFolder("Assets/Resources", "Characters");
            EnsureFolder("Assets/Resources/Characters", "NPCs");

            var entries = CollectEntries();
            if (entries.Count == 0)
                return;

            // Pass 1: Extract all embedded textures first so they exist in AssetDatabase before FBX material binding
            bool extractedAnyTex = false;
            foreach (var e in entries)
            {
                if (!e.withAnimator) continue;
                var importer = AssetImporter.GetAtPath(e.fbxPath) as ModelImporter;
                if (importer == null) continue;

                string texDir = $"{TexturesRoot}/{e.charKey}";
                if (force || !AssetDatabase.IsValidFolder(texDir) || Directory.GetFiles(texDir).Length == 0)
                {
                    EnsureFolder(TexturesRoot, e.charKey);
                    if (importer.ExtractTextures(texDir))
                        extractedAnyTex = true;
                }
            }

            if (extractedAnyTex)
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            // Pass 2: Configure importers (materials, avatar, clip loops), extract materials, build Animators & Prefabs
            int builtPlayable = 0;
            int builtNpcs = 0;
            string firstNpcPrefabPath = null;

            foreach (var e in entries)
            {
                ConfigureModelImporter(e, force);

                if (BuildCharacterPrefab(e))
                {
                    if (e.prefabPath.StartsWith(ResourcesNpcsDir + "/"))
                    {
                        builtNpcs++;
                        if (firstNpcPrefabPath == null) firstNpcPrefabPath = e.prefabPath;
                    }
                    else
                    {
                        builtPlayable++;
                    }
                }
            }

            if (firstNpcPrefabPath != null)
            {
                string legacyNpc = $"{ResourcesCharsDir}/npc.prefab";
                if (File.Exists(legacyNpc)) AssetDatabase.DeleteAsset(legacyNpc);
                AssetDatabase.CopyAsset(firstNpcPrefabPath, legacyNpc);
            }

            File.WriteAllText(VersionFile, SetupVersion);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SaveWaterEG] CharacterSetupImporter ({SetupVersion}) complete: {builtPlayable} playable/droppy prefabs, {builtNpcs} NPC prefabs.");
        }

        static List<CharEntry> CollectEntries()
        {
            var list = new List<CharEntry>();

            string[] playableNames = { "technician", "chemist", "collector", "engineer", "droppy" };
            foreach (var roleName in playableNames)
            {
                string fbxPath = $"{PlayableModelsDir}/{roleName}.fbx";
                if (!File.Exists(fbxPath)) continue;

                list.Add(new CharEntry
                {
                    fbxPath = fbxPath,
                    prefabPath = $"{ResourcesCharsDir}/{roleName}.prefab",
                    charKey = roleName,
                    withAnimator = roleName != "droppy"
                });
            }

            if (AssetDatabase.IsValidFolder(NpcModelsDir))
            {
                var fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { NpcModelsDir });
                foreach (var guid in fbxGuids)
                {
                    string fbxPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (!fbxPath.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) continue;

                    string cleanName = Sanitize(Path.GetFileNameWithoutExtension(fbxPath));
                    list.Add(new CharEntry
                    {
                        fbxPath = fbxPath,
                        prefabPath = $"{ResourcesNpcsDir}/{cleanName}.prefab",
                        charKey = cleanName,
                        withAnimator = true
                    });
                }
            }

            return list;
        }

        static bool IsUpToDate()
        {
            if (!File.Exists(VersionFile)) return false;
            if (File.ReadAllText(VersionFile).Trim() != SetupVersion) return false;

            string[] required = { "technician", "chemist", "collector", "engineer", "droppy", "npc" };
            foreach (var r in required)
            {
                if (!File.Exists($"{ResourcesCharsDir}/{r}.prefab")) return false;
            }
            return AssetDatabase.FindAssets("t:Prefab", new[] { ResourcesNpcsDir }).Length > 0;
        }

        static void ConfigureModelImporter(CharEntry e, bool force)
        {
            var importer = AssetImporter.GetAtPath(e.fbxPath) as ModelImporter;
            if (importer == null) return;

            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.materialName = ModelImporterMaterialName.BasedOnMaterialName;
            importer.materialSearch = ModelImporterMaterialSearch.RecursiveUp;
            importer.searchTexturesGlobally = true;

            if (e.withAnimator)
            {
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                importer.importAnimation = true;
                importer.SaveAndReimport();

                // Now defaultClipAnimations is populated: enable Loop Time on Idle/Walk/Run
                var defaults = importer.defaultClipAnimations;
                if (defaults != null && defaults.Length > 0)
                {
                    var updated = new ModelImporterClipAnimation[defaults.Length];
                    for (int i = 0; i < defaults.Length; i++)
                    {
                        updated[i] = defaults[i];
                        string lower = updated[i].name.ToLowerInvariant();
                        if (lower.Contains("idle") || lower.Contains("walk") || lower.Contains("run"))
                            updated[i].loopTime = true;
                    }
                    importer.clipAnimations = updated;
                    importer.SaveAndReimport();
                }

                // Extract per-character materials so each character keeps its own resolved textures and Standard shader
                string matDir = $"{MaterialsRoot}/{e.charKey}";
                bool needExtractMats = force || !AssetDatabase.IsValidFolder(matDir) || Directory.GetFiles(matDir, "*.mat").Length == 0;
                if (needExtractMats)
                {
                    if (AssetDatabase.IsValidFolder(matDir))
                        AssetDatabase.DeleteAsset(matDir);

                    // Clear any stale externalObjects remaps so ExtractMaterials never skips missing material slots
                    var extMap = importer.GetExternalObjectMap();
                    if (extMap != null && extMap.Count > 0)
                    {
                        foreach (var key in extMap.Keys.ToList())
                            importer.RemoveRemap(key);
                        importer.SaveAndReimport();
                    }

                    EnsureFolder(MaterialsRoot, e.charKey);
                    ExtractMaterialsFromModel(e.fbxPath, matDir);
                }

                FixExtractedMaterials(matDir, $"{TexturesRoot}/{e.charKey}");
            }
            else
            {
                // Droppy uses solid embedded material colors and no animation clips
                importer.materialLocation = ModelImporterMaterialLocation.InPrefab;
                importer.importAnimation = false;
                importer.SaveAndReimport();
            }
        }

        /// <summary>
        /// ModelImporter has no ExtractMaterials method, so each embedded material is
        /// extracted manually with AssetDatabase.ExtractAsset.
        /// </summary>
        static void ExtractMaterialsFromModel(string fbxPath, string destDir)
        {
            var materials = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<Material>()
                .ToList();

            foreach (var mat in materials)
            {
                string safeName = Sanitize(mat.name);
                string newPath = AssetDatabase.GenerateUniqueAssetPath($"{destDir}/{safeName}.mat");

                string error = AssetDatabase.ExtractAsset(mat, newPath);
                if (string.IsNullOrEmpty(error))
                    AssetDatabase.WriteImportSettingsIfDirty(fbxPath);
                else
                    Debug.LogWarning($"[SaveWaterEG] Could not extract material {mat.name}: {error}");
            }

            AssetDatabase.ImportAsset(fbxPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        }

        static void FixExtractedMaterials(string matDir, string texDir)
        {
            if (!AssetDatabase.IsValidFolder(matDir)) return;
            var stdShader = Shader.Find("Standard");
            var matGuids = AssetDatabase.FindAssets("t:Material", new[] { matDir });
            foreach (var guid in matGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                bool changed = false;
                if (stdShader != null && mat.shader != stdShader)
                {
                    mat.shader = stdShader;
                    changed = true;
                }
                if (changed) EditorUtility.SetDirty(mat);
            }
            AssetDatabase.SaveAssets();
        }

        static bool BuildCharacterPrefab(CharEntry e)
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(e.fbxPath);
            if (modelAsset == null)
            {
                Debug.LogWarning("[SaveWaterEG] Could not load model at: " + e.fbxPath);
                return false;
            }

            AnimatorController controller = null;
            if (e.withAnimator)
                controller = BuildAnimatorController(e.fbxPath, e.charKey);

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
            if (instance == null) return false;

            try
            {
                instance.name = e.charKey;
                instance.transform.position = Vector3.zero;
                instance.transform.rotation = Quaternion.identity;

                if (e.withAnimator && controller != null)
                {
                    var anim = instance.GetComponentInChildren<Animator>();
                    if (anim == null) anim = instance.AddComponent<Animator>();
                    anim.runtimeAnimatorController = controller;
                    anim.applyRootMotion = false;
                }

                PrefabUtility.SaveAsPrefabAsset(instance, e.prefabPath);
                return true;
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        static AnimatorController BuildAnimatorController(string fbxPath, string charKey)
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath)
                .OfType<AnimationClip>()
                .Where(c => c != null && !c.name.StartsWith("__preview__"))
                .ToList();

            if (clips.Count == 0)
            {
                Debug.LogWarning($"[SaveWaterEG] No AnimationClips found in {fbxPath}");
                return null;
            }

            AnimationClip idleClip = PickClip(clips, "idle");
            AnimationClip walkClip = PickClip(clips, "walk");
            AnimationClip runClip = PickClip(clips, "run");

            if (walkClip == null && idleClip == null && runClip == null)
            {
                Debug.LogWarning($"[SaveWaterEG] No Idle/Walk/Run clips matched in {fbxPath} (found: {string.Join(", ", clips.Select(c => c.name))})");
                return null;
            }

            if (idleClip == null) idleClip = walkClip ?? runClip;
            if (walkClip == null) walkClip = idleClip;
            if (runClip == null) runClip = walkClip;

            string ctrlPath = $"{AnimatorsDir}/{charKey}_Controller.controller";
            if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);

            var rootSm = controller.layers[0].stateMachine;

            var idleState = rootSm.AddState("Idle");
            idleState.motion = idleClip;
            rootSm.defaultState = idleState;

            var walkState = rootSm.AddState("Walk");
            walkState.motion = walkClip;

            var runState = rootSm.AddState("Run");
            runState.motion = runClip;

            // Idle <-> Walk
            var toWalk = idleState.AddTransition(walkState);
            toWalk.hasExitTime = false;
            toWalk.duration = 0.15f;
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            var toIdleFromWalk = walkState.AddTransition(idleState);
            toIdleFromWalk.hasExitTime = false;
            toIdleFromWalk.duration = 0.15f;
            toIdleFromWalk.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            // Walk <-> Run (Spacebar sprint pushes Speed above 7.0)
            var toRun = walkState.AddTransition(runState);
            toRun.hasExitTime = false;
            toRun.duration = 0.15f;
            toRun.AddCondition(AnimatorConditionMode.Greater, 7.0f, "Speed");

            var toWalkFromRun = runState.AddTransition(walkState);
            toWalkFromRun.hasExitTime = false;
            toWalkFromRun.duration = 0.15f;
            toWalkFromRun.AddCondition(AnimatorConditionMode.Less, 7.0f, "Speed");

            // Run -> Idle
            var toIdleFromRun = runState.AddTransition(idleState);
            toIdleFromRun.hasExitTime = false;
            toIdleFromRun.duration = 0.15f;
            toIdleFromRun.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            EditorUtility.SetDirty(controller);
            return controller;
        }

        static AnimationClip PickClip(List<AnimationClip> clips, string keyword)
        {
            var matches = clips
                .Where(c => c.name.ToLowerInvariant().Contains(keyword))
                .ToList();
            if (matches.Count == 0) return null;

            var armatureMatch = matches.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("armature"));
            return armatureMatch != null ? armatureMatch : matches[0];
        }

        static void EnsureFolder(string parent, string child)
        {
            string full = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(full))
                AssetDatabase.CreateFolder(parent, child);
        }

        static string Sanitize(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Replace(' ', '_');
        }
    }
}
#endif