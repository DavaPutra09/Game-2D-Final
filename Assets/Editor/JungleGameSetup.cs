using System.Collections.Generic;
using System.IO;
using JungleMathGame.Core;
using JungleMathGame.Enemy;
using JungleMathGame.Interactables;
using JungleMathGame.Level;
using JungleMathGame.Player;
using JungleMathGame.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace JungleMathGame.Editor
{
    /// <summary>
    /// Automates sprite import normalization (consistent scale and bottom-center pivots),
    /// animation clips/controllers (including Flamethrower & Flame VFX), FlameProjectile prefab,
    /// HUD ammo UI, and full playable Jungle Math scene construction.
    /// </summary>
    [InitializeOnLoad]
    public static class JungleGameSetup
    {
        private const int GroundLayer = 6;
        private const int PlayerLayer = 7;
        private const int EnemyLayer = 8;

        private const string ScenePath = "Assets/Scenes/JungleMathGame.unity";
        private const string Stage2ScenePath = "Assets/Scenes/JungleStage2.unity";
        private const string AnimRoot = "Assets/Animations";
        private const string UISpriteRoot = "Assets/Sprites/UI";
        private const string DesertRoot = "Assets/Desert_Environment_Unity2D_Pack/Sliced_Frames_512x512";
        private const string FlamePrefabPath = "Assets/Prefabs/FlameProjectile.prefab";
        private const string FlameResourcesPrefabPath = "Assets/Resources/FlameProjectile.prefab";
        private const string PlantPrefabPath = "Assets/Prefabs/CarnivorousPlant.prefab";
        private const string PlantResourcesPrefabPath = "Assets/Resources/CarnivorousPlant.prefab";
        private const string MummyPrefabPath = "Assets/Prefabs/Mummy.prefab";
        private const string MummyResourcesPrefabPath = "Assets/Resources/Mummy.prefab";
        private const string SetupVersion = "v19";
        private const string VersionMarkerPath = "Assets/Editor/SetupVersion.txt";

        static JungleGameSetup()
        {
            EditorApplication.delayCall += AutoBuildIfNeeded;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.delayCall += AutoBuildIfNeeded;
            }
        }

        private static void AutoBuildIfNeeded()
        {
            if (Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {
                return;
            }

            string currentVersion = File.Exists(VersionMarkerPath) ? File.ReadAllText(VersionMarkerPath).Trim() : string.Empty;
            if (currentVersion == SetupVersion && File.Exists(ScenePath) && File.Exists(Stage2ScenePath) && File.Exists(FlamePrefabPath) && File.Exists(PlantPrefabPath) && File.Exists(MummyPrefabPath))
            {
                return;
            }

            BuildAll();
            File.WriteAllText(VersionMarkerPath, SetupVersion);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[JungleGameSetup] Scene, animasi, skala T-Rex & HUD Peluru (" + SetupVersion + ") berhasil diperbarui di " + ScenePath);
        }

        [MenuItem("Jungle Game/Build Complete Game Scene")]
        public static void BuildFromMenu()
        {
            BuildAll();
            File.WriteAllText(VersionMarkerPath, SetupVersion);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[JungleGameSetup] Complete Jungle Math scene rebuilt (" + SetupVersion + ") at " + ScenePath);
        }

        public static void BuildFromBatchmode()
        {
            BuildAll();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[JungleGameSetup] Batchmode build complete.");
        }

        private static void BuildAll()
        {
            EnsureDirectories();
            ConfigureTagsAndLayers();
            ConfigureAllSprites();
            GenerateUISprites();

            AnimatorController trexController = BuildTRexAnimations();
            AnimatorController flameController = BuildFlameVFXAnimations();
            AnimatorController plantController = BuildPlantAnimations();
            AnimatorController mummyController = BuildMummyAnimations();

            FlameProjectile flamePrefab = CreateFlameProjectilePrefab(flameController);
            GameObject plantPrefab = CreatePlantPrefab(plantController);
            GameObject mummyPrefab = CreateMummyPrefab(mummyController);

            BuildStage1Scene(trexController, plantPrefab, flamePrefab);
            BuildStage2Scene(trexController, mummyPrefab, flamePrefab);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(Stage2ScenePath, true)
            };
        }

        private static void EnsureDirectories()
        {
            string[] folders =
            {
                "Assets/Animations",
                "Assets/Animations/TRex",
                "Assets/Animations/CarnivorousPlant",
                "Assets/Animations/Mummy",
                "Assets/Prefabs",
                "Assets/Resources",
                "Assets/Sprites",
                "Assets/Sprites/UI",
                "Assets/Scenes"
            };

            foreach (string folder in folders)
            {
                if (!AssetDatabase.IsValidFolder(folder))
                {
                    string parent = Path.GetDirectoryName(folder).Replace("\\", "/");
                    string name = Path.GetFileName(folder);
                    AssetDatabase.CreateFolder(parent, name);
                }
            }
        }

        private static void ConfigureTagsAndLayers()
        {
            Object[] tagAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (tagAssets == null || tagAssets.Length == 0)
            {
                return;
            }

            SerializedObject tagManager = new SerializedObject(tagAssets[0]);
            SerializedProperty layersProp = tagManager.FindProperty("layers");
            SetLayerName(layersProp, GroundLayer, "Ground");
            SetLayerName(layersProp, PlayerLayer, "Player");
            SetLayerName(layersProp, EnemyLayer, "Enemy");
            tagManager.ApplyModifiedProperties();
        }

        private static void SetLayerName(SerializedProperty layersProp, int index, string layerName)
        {
            if (layersProp == null || index >= layersProp.arraySize)
            {
                return;
            }
            SerializedProperty sp = layersProp.GetArrayElementAtIndex(index);
            if (sp != null)
            {
                sp.stringValue = layerName;
            }
        }

        private static void ConfigureAllSprites()
        {
            // Non-TRex/Non-Plant/Non-Mummy folders use standard centered pivot & PPU 100
            string[] centeredFolders =
            {
                "Assets/Background/Jungle/08_Root_Stone_Platforms",
                "Assets/Background/Jungle/14_Collectibles",
                "Assets/Background/Jungle/15_Checkpoints_Finish",
                "Assets/TRex/08_Flame_VFX_6Frames",
                $"{DesertRoot}/Collectibles",
                $"{DesertRoot}/Checkpoints_Finish",
                $"{DesertRoot}/Decorations",
                $"{DesertRoot}/Environment"
            };

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", centeredFolders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ApplySpriteImport(path, 100f, new Vector2(0.5f, 0.5f), SpriteAlignment.Center);
            }

            // Desert non-tiling platforms (skip Sand_Ground_Main_01 so it keeps its trimmed horizontal tile rect)
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { $"{DesertRoot}/Platforms" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("Sand_Ground_Main") || path.Contains("Sand_Tile_"))
                {
                    continue;
                }
                ApplySpriteImport(path, 100f, new Vector2(0.5f, 0.5f), SpriteAlignment.Center);
            }

            // Bottom-center anchor for Carnivorous Plant & Mummy so spawn & ground placement stay flush
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/CarnivorousPlant" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ApplySpriteImport(path, 100f, new Vector2(0.5f, 0.0527f), SpriteAlignment.Custom);
            }

            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/mummy" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                ApplySpriteImport(path, 100f, new Vector2(0.5f, 0.0391f), SpriteAlignment.Custom);
            }

            // Normalize every T-Rex animation folder to consistent anatomical head/body size & bottom-center foot pivot
            ConfigureTRexFolder("Assets/TRex/01_TRex_Walk_6Frames", 100f, useFootCenterX: false, defaultPivotX: 0.56f);
            ConfigureTRexFolder("Assets/TRex/02_TRex_Run_8Frames", 91f, useFootCenterX: false, defaultPivotX: 0.52f);
            ConfigureTRexFolder("Assets/TRex/03_TRex_Jump_6Frames", 75f, useFootCenterX: false, defaultPivotX: 0.55f);
            ConfigureTRexFolder("Assets/TRex/04_TRex_Duck_4Frames", 78f, useFootCenterX: false, defaultPivotX: 0.55f);
            ConfigureTRexFolder("Assets/TRex/05_TRex_Victorious_6Frames", 85f, useFootCenterX: false, defaultPivotX: 0.55f);
            ConfigureTRexFolder("Assets/TRex/06_TRex_GetHit_4Frames", 100f, useFootCenterX: false, defaultPivotX: 0.50f);
            ConfigureTRexFolder("Assets/TRex/07_TRex_Flamethrower_8Frames", 70f, useFootCenterX: true, defaultPivotX: 0.50f);
        }

        private static void ConfigureTRexFolder(string folderPath, float ppu, bool useFootCenterX, float defaultPivotX)
        {
            if (!Directory.Exists(folderPath))
            {
                return;
            }

            string[] files = Directory.GetFiles(folderPath, "*.png");
            foreach (string file in files)
            {
                string assetPath = file.Replace("\\", "/");
                Vector2 pivot = ComputeTRexFootPivot(assetPath, useFootCenterX, defaultPivotX);
                ApplySpriteImport(assetPath, ppu, pivot, SpriteAlignment.Custom);
            }
        }

        private static Vector2 ComputeTRexFootPivot(string assetPath, bool useFootCenterX, float defaultPivotX)
        {
            byte[] bytes = File.ReadAllBytes(assetPath);
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(bytes))
            {
                Object.DestroyImmediate(tex);
                return new Vector2(defaultPivotX, 0.07f);
            }

            int w = tex.width;
            int h = tex.height;
            Color32[] pixels = tex.GetPixels32();
            Object.DestroyImmediate(tex);

            // Texture2D.GetPixels32 has y = 0 at the bottom (matches Unity Sprite pivot coords)
            int bottomY = -1;
            for (int y = 0; y < h; y++)
            {
                int rowOffset = y * w;
                for (int x = 0; x < w; x++)
                {
                    if (pixels[rowOffset + x].a > 20)
                    {
                        bottomY = y;
                        break;
                    }
                }
                if (bottomY >= 0) break;
            }

            if (bottomY < 0)
            {
                return new Vector2(defaultPivotX, 0.07f);
            }

            float pivotY = (float)bottomY / h;
            float pivotX = defaultPivotX;

            if (useFootCenterX)
            {
                int minX = w;
                int maxX = -1;
                int scanTop = Mathf.Min(h - 1, bottomY + 30);
                for (int y = bottomY; y <= scanTop; y++)
                {
                    int rowOffset = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        if (pixels[rowOffset + x].a > 20)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                        }
                    }
                }
                if (maxX >= minX)
                {
                    pivotX = ((minX + maxX) * 0.5f) / w;
                }
            }

            return new Vector2(pivotX, pivotY);
        }

        private static void ApplySpriteImport(string path, float ppu, Vector2 pivot, SpriteAlignment alignment)
        {
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null)
            {
                return;
            }

            TextureImporterSettings tis = new TextureImporterSettings();
            ti.ReadTextureSettings(tis);

            bool needsReimport = ti.textureType != TextureImporterType.Sprite
                                 || ti.spriteImportMode != SpriteImportMode.Single
                                 || !Mathf.Approximately(ti.spritePixelsPerUnit, ppu)
                                 || tis.spriteAlignment != (int)alignment
                                 || Vector2.Distance(tis.spritePivot, pivot) > 0.002f;

            if (needsReimport)
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.spritePixelsPerUnit = ppu;
                ti.filterMode = FilterMode.Bilinear;
                ti.alphaIsTransparency = true;

                tis.spriteMode = (int)SpriteImportMode.Single;
                tis.spriteAlignment = (int)alignment;
                tis.spritePivot = pivot;
                tis.spritePixelsPerUnit = ppu;
                ti.SetTextureSettings(tis);

                ti.SaveAndReimport();
            }
        }

        private static void GenerateUISprites()
        {
            CreateHeartTexture($"{UISpriteRoot}/HeartFull.png", true);
            CreateHeartTexture($"{UISpriteRoot}/HeartEmpty.png", false);
            CreateRoundedPanelTexture($"{UISpriteRoot}/PanelRounded.png");
            CreateKeyTexture($"{UISpriteRoot}/KeyIcon.png");
            AssetDatabase.Refresh();

            ConfigureUISpriteImporter($"{UISpriteRoot}/HeartFull.png", Vector4.zero);
            ConfigureUISpriteImporter($"{UISpriteRoot}/HeartEmpty.png", Vector4.zero);
            ConfigureUISpriteImporter($"{UISpriteRoot}/PanelRounded.png", new Vector4(16, 16, 16, 16));
            ConfigureUISpriteImporter($"{UISpriteRoot}/KeyIcon.png", Vector4.zero);
        }

        private static void CreateKeyTexture(string path)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color gold = new Color(1f, 0.84f, 0.22f, 1f);
            Color shine = new Color(1f, 0.96f, 0.65f, 1f);
            Color outline = new Color(0.28f, 0.16f, 0.04f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Ring bow on the left (center 19, 32)
                    float dx = x - 19f;
                    float dy = y - 32f;
                    float distRing = Mathf.Sqrt(dx * dx + dy * dy);
                    bool inRing = distRing <= 13f && distRing >= 6f;
                    bool onRingOutline = (distRing <= 15f && distRing > 13f) || (distRing < 6f && distRing >= 4f);

                    // Horizontal shaft (x 29..56, y 29..35)
                    bool inShaft = x >= 29 && x <= 55 && y >= 29 && y <= 35;
                    bool onShaftOutline = x >= 28 && x <= 57 && y >= 27 && y <= 37 && !inShaft;

                    // Key teeth (x 43..47 and x 50..54, y 19..29)
                    bool inTeeth = ((x >= 43 && x <= 46) || (x >= 50 && x <= 54)) && y >= 20 && y <= 29;
                    bool onTeethOutline = ((x >= 41 && x <= 48) || (x >= 48 && x <= 56)) && y >= 18 && y <= 30 && !inTeeth && !inShaft;

                    if (inRing || inShaft || inTeeth)
                    {
                        bool isTopHighlight = y >= 33 || (inRing && dy > 4f);
                        tex.SetPixel(x, y, isTopHighlight ? shine : gold);
                    }
                    else if (onRingOutline || onShaftOutline || onTeethOutline)
                    {
                        tex.SetPixel(x, y, outline);
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void ConfigureUISpriteImporter(string path, Vector4 border)
        {
            TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return;

            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100f;
            ti.spriteBorder = border;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear;
            ti.SaveAndReimport();
        }

        private static void CreateHeartTexture(string path, bool filled)
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            Color fill = filled ? new Color(0.95f, 0.22f, 0.27f, 1f) : new Color(0.28f, 0.3f, 0.32f, 0.85f);
            Color highlight = filled ? new Color(1f, 0.65f, 0.68f, 1f) : new Color(0.42f, 0.44f, 0.46f, 0.85f);
            Color outline = new Color(0.16f, 0.08f, 0.08f, 1f);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float nx = (x - size * 0.5f) / (size * 0.36f);
                    float ny = (y - size * 0.44f) / (size * 0.36f);

                    float a = nx * nx + ny * ny - 1f;
                    float val = a * a * a - nx * nx * ny * ny * ny;

                    if (val <= -0.14f)
                    {
                        bool isShine = filled && nx < -0.15f && nx > -0.65f && ny > 0.15f && ny < 0.6f;
                        tex.SetPixel(x, y, isShine ? highlight : fill);
                    }
                    else if (val <= 0.06f)
                    {
                        tex.SetPixel(x, y, outline);
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static void CreateRoundedPanelTexture(string path)
        {
            const int size = 64;
            const int radius = 14;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs(x - (size - 1) * 0.5f) - (size * 0.5f - radius));
                    float dy = Mathf.Max(0f, Mathf.Abs(y - (size - 1) * 0.5f) - (size * 0.5f - radius));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);

                    if (dist <= radius - 2f)
                    {
                        tex.SetPixel(x, y, Color.white);
                    }
                    else if (dist <= radius)
                    {
                        tex.SetPixel(x, y, new Color(0.85f, 0.85f, 0.85f, 1f));
                    }
                    else
                    {
                        tex.SetPixel(x, y, Color.clear);
                    }
                }
            }

            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        private static AnimatorController BuildTRexAnimations()
        {
            string ctrlPath = $"{AnimRoot}/TRex/TRex.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsRunning", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsDucking", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("GetHit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("IsVictorious", AnimatorControllerParameterType.Bool);

            AnimationClip idleClip = CreateClip($"{AnimRoot}/TRex/TRex_Idle.anim",
                new[] { "Assets/TRex/01_TRex_Walk_6Frames/01_TRex_Walk_6Frames_Frame_01.png" }, 4f, true);
            AnimationClip walkClip = CreateClipFromFolder($"{AnimRoot}/TRex/TRex_Walk.anim",
                "Assets/TRex/01_TRex_Walk_6Frames", 10f, true);
            AnimationClip runClip = CreateClipFromFolder($"{AnimRoot}/TRex/TRex_Run.anim",
                "Assets/TRex/02_TRex_Run_8Frames", 14f, true);

            // Split Jump into Rise / Apex / Fall so frames synchronize naturally with the jump arc
            AnimationClip jumpRiseClip = CreateClip($"{AnimRoot}/TRex/TRex_JumpRise.anim",
                new[]
                {
                    "Assets/TRex/03_TRex_Jump_6Frames/03_TRex_Jump_6Frames_Frame_01.png",
                    "Assets/TRex/03_TRex_Jump_6Frames/03_TRex_Jump_6Frames_Frame_02.png"
                }, 12f, false);
            AnimationClip jumpApexClip = CreateClip($"{AnimRoot}/TRex/TRex_JumpApex.anim",
                new[]
                {
                    "Assets/TRex/03_TRex_Jump_6Frames/03_TRex_Jump_6Frames_Frame_03.png",
                    "Assets/TRex/03_TRex_Jump_6Frames/03_TRex_Jump_6Frames_Frame_04.png"
                }, 8f, false);
            AnimationClip jumpFallClip = CreateClip($"{AnimRoot}/TRex/TRex_JumpFall.anim",
                new[]
                {
                    "Assets/TRex/03_TRex_Jump_6Frames/03_TRex_Jump_6Frames_Frame_05.png",
                    "Assets/TRex/03_TRex_Jump_6Frames/03_TRex_Jump_6Frames_Frame_06.png"
                }, 10f, false);

            AnimationClip duckClip = CreateClipFromFolder($"{AnimRoot}/TRex/TRex_Duck.anim",
                "Assets/TRex/04_TRex_Duck_4Frames", 12f, false);
            AnimationClip flameAttackClip = CreateClipFromFolder($"{AnimRoot}/TRex/TRex_Flamethrower.anim",
                "Assets/TRex/07_TRex_Flamethrower_8Frames", 18f, false);
            AnimationClip getHitClip = CreateClipFromFolder($"{AnimRoot}/TRex/TRex_GetHit.anim",
                "Assets/TRex/06_TRex_GetHit_4Frames", 10f, false);
            AnimationClip victoryClip = CreateClipFromFolder($"{AnimRoot}/TRex/TRex_Victorious.anim",
                "Assets/TRex/05_TRex_Victorious_6Frames", 10f, true);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idleState = sm.AddState("Idle");
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState walkState = sm.AddState("Walk");
            walkState.motion = walkClip;

            AnimatorState runState = sm.AddState("Run");
            runState.motion = runClip;

            AnimatorState jumpRiseState = sm.AddState("JumpRise");
            jumpRiseState.motion = jumpRiseClip;

            AnimatorState jumpApexState = sm.AddState("JumpApex");
            jumpApexState.motion = jumpApexClip;

            AnimatorState jumpFallState = sm.AddState("JumpFall");
            jumpFallState.motion = jumpFallClip;

            AnimatorState duckState = sm.AddState("Duck");
            duckState.motion = duckClip;

            AnimatorState attackState = sm.AddState("Flamethrower");
            attackState.motion = flameAttackClip;

            AnimatorState getHitState = sm.AddState("GetHit");
            getHitState.motion = getHitClip;

            AnimatorState victoryState = sm.AddState("Victorious");
            victoryState.motion = victoryClip;

            // Idle <-> Walk <-> Run
            var t = AddInstantTransition(idleState, walkState);
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

            t = AddInstantTransition(walkState, idleState);
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");

            t = AddInstantTransition(walkState, runState);
            t.AddCondition(AnimatorConditionMode.If, 0f, "IsRunning");
            t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");

            t = AddInstantTransition(runState, walkState);
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsRunning");

            t = AddInstantTransition(runState, idleState);
            t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            // Grounded -> Duck -> Idle
            foreach (AnimatorState s in new[] { idleState, walkState, runState })
            {
                t = AddInstantTransition(s, duckState);
                t.AddCondition(AnimatorConditionMode.If, 0f, "IsDucking");
                t.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            }
            t = AddInstantTransition(duckState, idleState);
            t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsDucking");

            // Ground states -> JumpRise / JumpFall based on VerticalSpeed
            foreach (AnimatorState s in new[] { idleState, walkState, runState, duckState })
            {
                t = AddInstantTransition(s, jumpRiseState);
                t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
                t.AddCondition(AnimatorConditionMode.Greater, 0f, "VerticalSpeed");

                t = AddInstantTransition(s, jumpFallState);
                t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
                t.AddCondition(AnimatorConditionMode.Less, 0.01f, "VerticalSpeed");
            }

            // Jump arc transitions: Rise -> Apex -> Fall
            t = AddInstantTransition(jumpRiseState, jumpApexState);
            t.AddCondition(AnimatorConditionMode.Less, 3.0f, "VerticalSpeed");

            t = AddInstantTransition(jumpRiseState, jumpFallState);
            t.AddCondition(AnimatorConditionMode.Less, -2.0f, "VerticalSpeed");

            t = AddInstantTransition(jumpApexState, jumpFallState);
            t.AddCondition(AnimatorConditionMode.Less, -2.0f, "VerticalSpeed");

            // Any Jump state -> Ground states on landing
            foreach (AnimatorState jumpState in new[] { jumpRiseState, jumpApexState, jumpFallState })
            {
                t = AddInstantTransition(jumpState, idleState);
                t.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
                t.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

                t = AddInstantTransition(jumpState, walkState);
                t.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
                t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
                t.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsRunning");

                t = AddInstantTransition(jumpState, runState);
                t.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
                t.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
                t.AddCondition(AnimatorConditionMode.If, 0f, "IsRunning");
            }

            // AnyState -> Flamethrower -> Idle / Walk / Run / JumpRise / JumpFall
            AnimatorStateTransition atkTrans = sm.AddAnyStateTransition(attackState);
            atkTrans.hasExitTime = false;
            atkTrans.duration = 0f;
            atkTrans.canTransitionToSelf = true;
            atkTrans.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            atkTrans.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsVictorious");

            AnimatorStateTransition atkToIdle = attackState.AddTransition(idleState);
            atkToIdle.hasExitTime = true;
            atkToIdle.exitTime = 0.88f;
            atkToIdle.duration = 0f;
            atkToIdle.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            atkToIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            AnimatorStateTransition atkToWalk = attackState.AddTransition(walkState);
            atkToWalk.hasExitTime = true;
            atkToWalk.exitTime = 0.88f;
            atkToWalk.duration = 0f;
            atkToWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            atkToWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            atkToWalk.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsRunning");

            AnimatorStateTransition atkToRun = attackState.AddTransition(runState);
            atkToRun.hasExitTime = true;
            atkToRun.exitTime = 0.88f;
            atkToRun.duration = 0f;
            atkToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            atkToRun.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            atkToRun.AddCondition(AnimatorConditionMode.If, 0f, "IsRunning");

            AnimatorStateTransition atkToRise = attackState.AddTransition(jumpRiseState);
            atkToRise.hasExitTime = true;
            atkToRise.exitTime = 0.88f;
            atkToRise.duration = 0f;
            atkToRise.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
            atkToRise.AddCondition(AnimatorConditionMode.Greater, 0f, "VerticalSpeed");

            AnimatorStateTransition atkToFall = attackState.AddTransition(jumpFallState);
            atkToFall.hasExitTime = true;
            atkToFall.exitTime = 0.88f;
            atkToFall.duration = 0f;
            atkToFall.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");
            atkToFall.AddCondition(AnimatorConditionMode.Less, 0.01f, "VerticalSpeed");

            // AnyState -> GetHit -> Idle
            AnimatorStateTransition hitTrans = sm.AddAnyStateTransition(getHitState);
            hitTrans.hasExitTime = false;
            hitTrans.duration = 0f;
            hitTrans.canTransitionToSelf = false;
            hitTrans.AddCondition(AnimatorConditionMode.If, 0f, "GetHit");
            hitTrans.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsVictorious");

            AnimatorStateTransition hitExit = getHitState.AddTransition(idleState);
            hitExit.hasExitTime = true;
            hitExit.exitTime = 0.95f;
            hitExit.duration = 0f;

            // AnyState -> Victorious
            AnimatorStateTransition winTrans = sm.AddAnyStateTransition(victoryState);
            winTrans.hasExitTime = false;
            winTrans.duration = 0f;
            winTrans.canTransitionToSelf = false;
            winTrans.AddCondition(AnimatorConditionMode.If, 0f, "IsVictorious");

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorController BuildFlameVFXAnimations()
        {
            string ctrlPath = $"{AnimRoot}/TRex/FlameVFX.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            AnimationClip flameClip = CreateClipFromFolder($"{AnimRoot}/TRex/Flame_VFX.anim",
                "Assets/TRex/08_Flame_VFX_6Frames", 16f, true);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState flyState = sm.AddState("FlameFly");
            flyState.motion = flameClip;
            sm.defaultState = flyState;

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static FlameProjectile CreateFlameProjectilePrefab(AnimatorController flameController)
        {
            GameObject go = new GameObject("FlameProjectile");
            go.transform.localScale = new Vector3(0.45f, 0.45f, 1f);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite("Assets/TRex/08_Flame_VFX_6Frames/08_Flame_VFX_6Frames_Frame_03.png");
            sr.sortingOrder = 12;

            Animator anim = go.AddComponent<Animator>();
            anim.runtimeAnimatorController = flameController;

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.bodyType = RigidbodyType2D.Kinematic;

            BoxCollider2D col = go.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(3.6f, 1.55f);

            FlameProjectile fp = go.AddComponent<FlameProjectile>();
            SerializedObject fpSo = new SerializedObject(fp);
            fpSo.FindProperty("speed").floatValue = 13.5f;
            fpSo.FindProperty("maxRange").floatValue = 7.5f;
            fpSo.FindProperty("damage").intValue = 2;
            fpSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(go, FlamePrefabPath);
            PrefabUtility.SaveAsPrefabAsset(go, FlameResourcesPrefabPath);
            Object.DestroyImmediate(go);

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(FlamePrefabPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(FlameResourcesPrefabPath, ImportAssetOptions.ForceSynchronousImport);

            FlameProjectile loaded = AssetDatabase.LoadAssetAtPath<FlameProjectile>(FlamePrefabPath);
            if (loaded == null)
            {
                loaded = AssetDatabase.LoadAssetAtPath<FlameProjectile>(FlameResourcesPrefabPath);
            }
            return loaded;
        }

        private static AnimatorController BuildPlantAnimations()
        {
            string ctrlPath = $"{AnimRoot}/CarnivorousPlant/CarnivorousPlant.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            controller.AddParameter("IsBiting", AnimatorControllerParameterType.Bool);

            AnimationClip idleClip = CreateClipFromFolder($"{AnimRoot}/CarnivorousPlant/Plant_Idle.anim",
                "Assets/CarnivorousPlant/01_CarnivorousPlant_Idle_6Frames", 8f, true);
            AnimationClip biteClip = CreateClipFromFolder($"{AnimRoot}/CarnivorousPlant/Plant_Bite.anim",
                "Assets/CarnivorousPlant/02_CarnivorousPlant_Bite_6Frames", 12f, true);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idleState = sm.AddState("Idle");
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState biteState = sm.AddState("Bite");
            biteState.motion = biteClip;

            var toBite = AddInstantTransition(idleState, biteState);
            toBite.AddCondition(AnimatorConditionMode.If, 0f, "IsBiting");

            var toIdle = AddInstantTransition(biteState, idleState);
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsBiting");

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorController BuildMummyAnimations()
        {
            string ctrlPath = $"{AnimRoot}/Mummy/Mummy.controller";
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) != null)
            {
                AssetDatabase.DeleteAsset(ctrlPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Attack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("SpecialAttack", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            controller.AddParameter("Death", AnimatorControllerParameterType.Trigger);

            AnimationClip idleClip = CreateClipFromFolder($"{AnimRoot}/Mummy/Mummy_Idle.anim", "Assets/mummy/Idle", 6f, true);
            AnimationClip walkClip = CreateClipFromFolder($"{AnimRoot}/Mummy/Mummy_Walk.anim", "Assets/mummy/Walk", 10f, true);
            AnimationClip attackClip = CreateClipFromFolder($"{AnimRoot}/Mummy/Mummy_Attack.anim", "Assets/mummy/Attack", 12f, false);
            AnimationClip specialClip = CreateClipFromFolder($"{AnimRoot}/Mummy/Mummy_SpecialAttack.anim", "Assets/mummy/SpecialAttack", 14f, false);
            AnimationClip hitClip = CreateClipFromFolder($"{AnimRoot}/Mummy/Mummy_Hit.anim", "Assets/mummy/Hit", 12f, false);
            AnimationClip deathClip = CreateClipFromFolder($"{AnimRoot}/Mummy/Mummy_Death.anim", "Assets/mummy/Death", 10f, false);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            AnimatorState idleState = sm.AddState("Idle");
            idleState.motion = idleClip;
            sm.defaultState = idleState;

            AnimatorState walkState = sm.AddState("Walk");
            walkState.motion = walkClip;

            AnimatorState attackState = sm.AddState("Attack");
            attackState.motion = attackClip;

            AnimatorState specialState = sm.AddState("SpecialAttack");
            specialState.motion = specialClip;

            AnimatorState hitState = sm.AddState("Hit");
            hitState.motion = hitClip;

            AnimatorState deathState = sm.AddState("Death");
            deathState.motion = deathClip;

            var toWalk = AddInstantTransition(idleState, walkState);
            toWalk.AddCondition(AnimatorConditionMode.If, 0f, "IsMoving");

            var toIdle = AddInstantTransition(walkState, idleState);
            toIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsMoving");

            var atkTrans = sm.AddAnyStateTransition(attackState);
            atkTrans.hasExitTime = false;
            atkTrans.duration = 0f;
            atkTrans.canTransitionToSelf = false;
            atkTrans.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
            var atkExit = attackState.AddTransition(idleState);
            atkExit.hasExitTime = true;
            atkExit.exitTime = 0.92f;
            atkExit.duration = 0f;

            var spTrans = sm.AddAnyStateTransition(specialState);
            spTrans.hasExitTime = false;
            spTrans.duration = 0f;
            spTrans.canTransitionToSelf = false;
            spTrans.AddCondition(AnimatorConditionMode.If, 0f, "SpecialAttack");
            var spExit = specialState.AddTransition(idleState);
            spExit.hasExitTime = true;
            spExit.exitTime = 0.92f;
            spExit.duration = 0f;

            var hitTrans = sm.AddAnyStateTransition(hitState);
            hitTrans.hasExitTime = false;
            hitTrans.duration = 0f;
            hitTrans.canTransitionToSelf = false;
            hitTrans.AddCondition(AnimatorConditionMode.If, 0f, "Hit");
            var hitExit = hitState.AddTransition(idleState);
            hitExit.hasExitTime = true;
            hitExit.exitTime = 0.90f;
            hitExit.duration = 0f;

            var deathTrans = sm.AddAnyStateTransition(deathState);
            deathTrans.hasExitTime = false;
            deathTrans.duration = 0f;
            deathTrans.canTransitionToSelf = false;
            deathTrans.AddCondition(AnimatorConditionMode.If, 0f, "Death");

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static AnimatorStateTransition AddInstantTransition(AnimatorState from, AnimatorState to)
        {
            AnimatorStateTransition t = from.AddTransition(to);
            t.hasExitTime = false;
            t.duration = 0f;
            return t;
        }

        private static AnimationClip CreateClipFromFolder(string savePath, string folderPath, float fps, bool loop)
        {
            string[] files = Directory.GetFiles(folderPath, "*.png");
            System.Array.Sort(files, System.StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < files.Length; i++)
            {
                files[i] = files[i].Replace("\\", "/");
            }
            return CreateClip(savePath, files, fps, loop);
        }

        private static AnimationClip CreateClip(string savePath, string[] assetPaths, float fps, bool loop)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(savePath) != null)
            {
                AssetDatabase.DeleteAsset(savePath);
            }

            AnimationClip clip = new AnimationClip
            {
                frameRate = fps
            };

            List<ObjectReferenceKeyframe> keyframes = new List<ObjectReferenceKeyframe>();
            float frameStep = 1f / fps;
            for (int i = 0; i < assetPaths.Length; i++)
            {
                Sprite sprite = LoadSprite(assetPaths[i]);
                if (sprite == null)
                {
                    Debug.LogWarning("[JungleGameSetup] Missing sprite at " + assetPaths[i]);
                    continue;
                }
                keyframes.Add(new ObjectReferenceKeyframe
                {
                    time = i * frameStep,
                    value = sprite
                });
            }

            if (keyframes.Count > 1 && loop)
            {
                keyframes.Add(new ObjectReferenceKeyframe
                {
                    time = keyframes.Count * frameStep,
                    value = keyframes[0].value
                });
            }

            EditorCurveBinding binding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");
            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes.ToArray());

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, savePath);
            return clip;
        }

        private static Sprite LoadSprite(string path)
        {
            Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (s != null) return s;

            Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (Object obj in all)
            {
                if (obj is Sprite sub) return sub;
            }
            return null;
        }

        private static void BuildStage1Scene(AnimatorController trexController, GameObject plantPrefab, FlameProjectile flamePrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Camera & Lighting
            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.5f;
            cam.backgroundColor = new Color(0.55f, 0.85f, 0.78f, 1f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<UniversalAdditionalCameraData>();
            CameraFollow2D camFollow = camObj.AddComponent<CameraFollow2D>();
            camObj.transform.position = new Vector3(2.2f, 2.0f, -10f);

            GameObject lightObj = new GameObject("Global Light 2D");
            Light2D globalLight = lightObj.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.intensity = 1f;
            globalLight.color = Color.white;

            // 2. Parallax Jungle Background
            BuildParallaxLayer(
                "Parallax_Sky",
                "Assets/Background/Jungle/01_Layer1_Sky_Far_Jungle/01_Layer1_Sky_Far_Jungle_Frame_01.png",
                scale: 4.6f,
                sortingOrder: -30,
                parallaxFactor: 0.15f,
                verticalOffset: 0.2f,
                camObj.transform);

            BuildParallaxLayer(
                "Parallax_Trees",
                "Assets/Background/Jungle/02_Layer2_Far_Trees/02_Layer2_Far_Trees_Frame_01.png",
                scale: 3.8f,
                sortingOrder: -20,
                parallaxFactor: 0.4f,
                verticalOffset: -1.4f,
                camObj.transform);

            // 3. Extended Natural Jungle Level (4 Zones, ~158 units long)
            GameObject levelRoot = new GameObject("Level_Environment");
            Sprite groundSprite = LoadSprite("Assets/Background/Jungle/05_Ground_Main_Long/05_Ground_Main_Long_Frame_01.png");
            float groundScale = 1.5f;
            float groundTileWidth = groundSprite.bounds.size.x * groundScale - 0.04f;
            const float groundY = -2.5f;

            float[] groundStartsX =
            {
                -4f - groundTileWidth,
                -4f,
                -4f + groundTileWidth,
                -4f + groundTileWidth * 2f,
                -4f + groundTileWidth * 3f,
                30.5f,
                30.5f + groundTileWidth,
                30.5f + groundTileWidth * 2f,
                30.5f + groundTileWidth * 3f,
                71.0f,
                71.0f + groundTileWidth,
                71.0f + groundTileWidth * 2f,
                71.0f + groundTileWidth * 3f,
                109.5f,
                109.5f + groundTileWidth,
                109.5f + groundTileWidth * 2f,
                109.5f + groundTileWidth * 3f,
                109.5f + groundTileWidth * 4f
            };

            for (int i = 0; i < groundStartsX.Length; i++)
            {
                CreateGroundSegment($"Ground_{i + 1}", groundSprite, groundStartsX[i], groundY, groundScale, levelRoot.transform);
            }

            CreateGroundedPlatform("Zone1_StoneStep", 4, 14.5f, groundY, 0.72f, false, levelRoot.transform);
            CreatePlatformAtTopSurface("Zone1_HighLedge_Chest2", 6, 19.2f, 1.45f, 0.86f, false, levelRoot.transform);
            CreateGroundedPlatform("Zone1_CliffRoot", 2, 22.8f, groundY, 0.78f, false, levelRoot.transform);

            CreatePlatformAtTopSurface("Pit1_StoneBridge", 6, 27.7f, -0.7f, 0.84f, false, levelRoot.transform);

            CreateGroundedPlatform("Zone2_StoneStep", 4, 36.5f, groundY, 0.72f, false, levelRoot.transform);
            CreatePlatformAtTopSurface("Zone2_MidLedgeA", 5, 41.8f, 1.35f, 0.84f, false, levelRoot.transform);
            CreatePlatformAtTopSurface("Zone2_HighLedge_Chest3", 6, 47.4f, 2.85f, 0.86f, false, levelRoot.transform);
            CreatePlatformAtTopSurface("Zone2_MidLedgeB", 5, 53.0f, 1.35f, 0.84f, false, levelRoot.transform);
            CreateGroundedPlatform("Zone2_CliffRoot", 3, 56.8f, groundY, 0.88f, false, levelRoot.transform);

            CreatePlatformAtTopSurface("Pit2_StoneIsland", 6, 62.6f, -0.85f, 0.82f, false, levelRoot.transform);
            CreatePlatformAtTopSurface("Pit2_RootIsland_Chest5", 1, 67.6f, 0.55f, 0.84f, false, levelRoot.transform);

            CreateGroundedPlatform("Zone3_StoneStep", 4, 77.5f, groundY, 0.72f, false, levelRoot.transform);
            CreatePlatformAtTopSurface("Zone3_MidLedge", 5, 83.2f, 1.25f, 0.85f, false, levelRoot.transform);
            CreatePlatformAtTopSurface("Zone3_HighLedge_Chest6", 6, 89.2f, 2.65f, 0.86f, false, levelRoot.transform);
            CreateGroundedPlatform("Zone3_CliffRoot", 2, 97.2f, groundY, 0.78f, false, levelRoot.transform);

            CreatePlatformAtTopSurface("Pit3_StoneA", 5, 102.8f, -1.05f, 0.82f, false, levelRoot.transform);
            CreatePlatformAtTopSurface("Pit3_StoneB", 6, 106.8f, 0.45f, 0.82f, false, levelRoot.transform);

            CreateGroundedPlatform("Zone4_StoneBlock_Chest7", 4, 117.0f, groundY, 0.72f, false, levelRoot.transform);
            CreatePlatformAtTopSurface("Zone4_BridgeA", 5, 123.5f, 1.35f, 0.84f, false, levelRoot.transform);
            CreatePlatformAtTopSurface("Zone4_RootIsland_Chest8", 1, 129.2f, 2.55f, 0.84f, false, levelRoot.transform);
            CreatePlatformAtTopSurface("Zone4_BridgeB", 6, 135.0f, 1.15f, 0.84f, false, levelRoot.transform);

            GameObject playerObj = CreatePlayer(trexController, flamePrefab);
            camFollow.SetTarget(playerObj.transform);

            GameObject spawnerObj = new GameObject("Enemies_Spawner");
            EnemySpawner spawner = spawnerObj.AddComponent<EnemySpawner>();
            SerializedObject spawnerSo = new SerializedObject(spawner);
            spawnerSo.FindProperty("enemyPrefab").objectReferenceValue = plantPrefab;
            spawnerSo.FindProperty("fallbackResourceName").stringValue = "CarnivorousPlant";
            spawnerSo.FindProperty("groundLayer").intValue = 1 << GroundLayer;
            spawnerSo.ApplyModifiedPropertiesWithoutUndo();

            GameObject chestsRoot = new GameObject("Collectibles");
            CreateChest("TreasureChest_1", new Vector2(6.5f, groundY + 0.72f), chestsRoot.transform);
            CreateChest("TreasureChest_2", new Vector2(19.2f, 1.45f + 0.72f), chestsRoot.transform);
            CreateChest("TreasureChest_3", new Vector2(47.4f, 2.85f + 0.72f), chestsRoot.transform);
            CreateChest("TreasureChest_4", new Vector2(50.5f, groundY + 0.72f), chestsRoot.transform);
            CreateChest("TreasureChest_5", new Vector2(67.6f, 0.55f + 0.72f), chestsRoot.transform);
            CreateChest("TreasureChest_6", new Vector2(89.2f, 2.65f + 0.72f), chestsRoot.transform);
            CreateChest("TreasureChest_7", new Vector2(117.0f, -0.33f + 0.72f), chestsRoot.transform);
            CreateChest("TreasureChest_8", new Vector2(129.2f, 2.55f + 0.72f), chestsRoot.transform);

            CreateFinishGate(new Vector2(142.2f, groundY + 2.25f));

            var (uiManager, mathQuizUI) = CreateUIAndEventSystem();

            GameObject gmObj = new GameObject("GameManager");
            GameManager gm = gmObj.AddComponent<GameManager>();
            SerializedObject gmSo = new SerializedObject(gm);
            gmSo.FindProperty("stageNumber").intValue = 1;
            gmSo.FindProperty("nextStageSceneName").stringValue = "JungleStage2";
            gmSo.FindProperty("player").objectReferenceValue = playerObj.GetComponent<PlayerController>();
            gmSo.FindProperty("uiManager").objectReferenceValue = uiManager;
            gmSo.FindProperty("mathQuizUI").objectReferenceValue = mathQuizUI;
            gmSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        private static void BuildStage2Scene(AnimatorController trexController, GameObject mummyPrefab, FlameProjectile flamePrefab)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameObject camObj = new GameObject("Main Camera");
            camObj.tag = "MainCamera";
            Camera cam = camObj.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5.5f;
            cam.backgroundColor = new Color(0.95f, 0.78f, 0.56f, 1f);
            cam.clearFlags = CameraClearFlags.SolidColor;
            camObj.AddComponent<AudioListener>();
            camObj.AddComponent<UniversalAdditionalCameraData>();
            CameraFollow2D camFollow = camObj.AddComponent<CameraFollow2D>();
            camObj.transform.position = new Vector3(2.2f, 2.0f, -10f);

            GameObject lightObj = new GameObject("Global Light 2D");
            Light2D globalLight = lightObj.AddComponent<Light2D>();
            globalLight.lightType = Light2D.LightType.Global;
            globalLight.intensity = 1f;
            globalLight.color = Color.white;

            // Desert 3-layer Parallax Background
            BuildParallaxLayer(
                "Parallax_DesertSky",
                $"{DesertRoot}/Background/BG_Layer1_Sky_FarDunes_01.png",
                scale: 4.5f,
                sortingOrder: -30,
                parallaxFactor: 0.10f,
                verticalOffset: 0.25f,
                camObj.transform);

            BuildParallaxLayer(
                "Parallax_DesertFar",
                $"{DesertRoot}/Background/BG_Layer2_Far_Desert_01.png",
                scale: 3.9f,
                sortingOrder: -24,
                parallaxFactor: 0.24f,
                verticalOffset: -0.35f,
                camObj.transform);

            BuildParallaxLayer(
                "Parallax_DesertMid",
                $"{DesertRoot}/Background/BG_Layer3_Mid_Desert_01.png",
                scale: 3.6f,
                sortingOrder: -18,
                parallaxFactor: 0.42f,
                verticalOffset: -1.15f,
                camObj.transform);

            // Desert Ground & Platforms
            GameObject levelRoot = new GameObject("Level_Environment");
            Sprite sandGroundSprite = LoadSprite($"{DesertRoot}/Platforms/Sand_Ground_Main_01.png");
            float groundScale = 1.5f;
            float groundTileWidth = sandGroundSprite.bounds.size.x * groundScale - 0.04f; // ~7.13 units
            const float groundY = -2.5f;

            float[] groundStartsX =
            {
                // Zone 1 (-11.13 .. 17.39)
                -4f - groundTileWidth,
                -4f,
                -4f + groundTileWidth,
                -4f + groundTileWidth * 2f,
                // Pit 1 (17.39 .. 25.00)
                // Zone 2 (25.00 .. 53.52)
                25.0f,
                25.0f + groundTileWidth,
                25.0f + groundTileWidth * 2f,
                25.0f + groundTileWidth * 3f,
                // Pit 2 (53.52 .. 65.50)
                // Zone 3 (65.50 .. 94.02)
                65.5f,
                65.5f + groundTileWidth,
                65.5f + groundTileWidth * 2f,
                65.5f + groundTileWidth * 3f,
                // Pit 3 (94.02 .. 105.00)
                // Zone 4 (105.00 .. 147.78)
                105.0f,
                105.0f + groundTileWidth,
                105.0f + groundTileWidth * 2f,
                105.0f + groundTileWidth * 3f,
                105.0f + groundTileWidth * 4f,
                105.0f + groundTileWidth * 5f
            };

            for (int i = 0; i < groundStartsX.Length; i++)
            {
                CreateGroundSegment($"SandGround_{i + 1}", sandGroundSprite, groundStartsX[i], groundY, groundScale, levelRoot.transform, 0.92f);
            }

            // Zone 1 Desert Platforms
            CreateDesertGroundedPlatform("S2_Z1_SandstoneBlock", "StoneBlock_Platform_01.png", 14.0f, groundY, 0.85f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Pit1_FloatShort", "Floating_Platform_Short_01.png", 19.6f, -0.85f, 0.78f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Pit1_FloatMed_Chest2", "Floating_Platform_Medium_02.png", 23.2f, 0.75f, 0.82f, levelRoot.transform);

            // Zone 2 Desert Ruins & Bridges
            CreateDesertGroundedPlatform("S2_Z2_CliffStep", "Cliff_Platform_01.png", 29.5f, groundY, 0.85f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Z2_FloatMed", "Floating_Platform_Medium_02.png", 34.8f, 1.45f, 0.82f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Z2_HighLong_Chest3", "Floating_Platform_Long_03.png", 40.8f, 2.75f, 0.84f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Z2_StoneLedge", "StoneBlock_Platform_02.png", 46.8f, 1.25f, 0.82f, levelRoot.transform);
            CreateDesertGroundedPlatform("S2_Z2_CliffExit", "Cliff_Platform_03.png", 51.4f, groundY, 0.85f, levelRoot.transform);

            // Pit 2 Rope Bridge & Floating Island
            CreateDesertPlatformAtTop("S2_Pit2_WoodenBridge", "Wooden_Desert_Bridge_01.png", 57.2f, -0.80f, 0.92f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Pit2_FloatLong_Chest5", "Floating_Platform_Long_03.png", 62.6f, 0.80f, 0.84f, levelRoot.transform);

            // Zone 3 Sandstone Temple
            CreateDesertGroundedPlatform("S2_Z3_StoneStep", "StoneBlock_Platform_03.png", 71.0f, groundY, 0.85f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Z3_FloatShort", "Floating_Platform_Short_01.png", 76.5f, 1.45f, 0.78f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Z3_HighStone_Chest6", "StoneBlock_Platform_01.png", 82.2f, 2.75f, 0.82f, levelRoot.transform);
            CreateDesertGroundedPlatform("S2_Z3_CliffExit", "Cliff_Platform_02.png", 91.5f, groundY, 0.75f, levelRoot.transform);

            // Pit 3 Canyon Crossing
            CreateDesertPlatformAtTop("S2_Pit3_Bridge", "Wooden_Desert_Bridge_01.png", 97.6f, -0.75f, 0.92f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Pit3_FloatShort", "Floating_Platform_Short_01.png", 102.4f, 0.80f, 0.78f, levelRoot.transform);

            // Zone 4 Pharaoh Avenue & Obelisk
            CreateDesertGroundedPlatform("S2_Z4_StoneBlock_Chest7", "StoneBlock_Platform_02.png", 112.0f, groundY, 0.85f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Z4_FloatMed", "Floating_Platform_Medium_02.png", 118.5f, 1.45f, 0.82f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Z4_HighLong_Chest8", "Floating_Platform_Long_03.png", 124.5f, 2.75f, 0.84f, levelRoot.transform);
            CreateDesertPlatformAtTop("S2_Z4_StoneLedge", "StoneBlock_Platform_03.png", 130.4f, 1.25f, 0.82f, levelRoot.transform);

            // Atmospheric Desert Decorations
            GameObject decorRoot = new GameObject("Desert_Decorations");
            CreateDesertProp("Prop_Signpost", $"{DesertRoot}/Decorations/Desert_Signpost_10.png", 3.2f, groundY, 0.45f, -2, decorRoot.transform);
            CreateDesertProp("Prop_Palm1", $"{DesertRoot}/Environment/Desert_PalmTree_05.png", 10.2f, groundY, 0.95f, -2, decorRoot.transform);
            CreateDesertProp("Prop_Cactus1", $"{DesertRoot}/Environment/Desert_Cactus_Tall_01.png", 26.8f, groundY, 0.55f, -2, decorRoot.transform);
            CreateDesertProp("Prop_Pillar1", $"{DesertRoot}/Decorations/Desert_BrokenPillar_05.png", 44.2f, groundY, 0.65f, -2, decorRoot.transform);
            CreateDesertProp("Prop_PharaohStatue", $"{DesertRoot}/Decorations/Desert_PharaohStatue_11.png", 68.0f, groundY, 0.85f, -2, decorRoot.transform);
            CreateDesertProp("Prop_Palm2", $"{DesertRoot}/Environment/Desert_PalmTree_05.png", 86.2f, groundY, 0.95f, -2, decorRoot.transform);
            CreateDesertProp("Prop_ClayPots", $"{DesertRoot}/Decorations/Desert_ClayPots_09.png", 108.2f, groundY, 0.45f, -2, decorRoot.transform);
            CreateDesertProp("Prop_RockArch", $"{DesertRoot}/Environment/Desert_RockArch_03.png", 136.5f, groundY, 1.0f, -3, decorRoot.transform);

            GameObject playerObj = CreatePlayer(trexController, flamePrefab);
            camFollow.SetTarget(playerObj.transform);

            // Stage 2 EnemySpawner: Spawns ONLY Mummy randomly across Desert ground & platforms
            GameObject spawnerObj = new GameObject("Enemies_Spawner");
            EnemySpawner spawner = spawnerObj.AddComponent<EnemySpawner>();
            SerializedObject spawnerSo = new SerializedObject(spawner);
            spawnerSo.FindProperty("enemyPrefab").objectReferenceValue = mummyPrefab;
            spawnerSo.FindProperty("fallbackResourceName").stringValue = "Mummy";
            spawnerSo.FindProperty("groundLayer").intValue = 1 << GroundLayer;
            spawnerSo.FindProperty("minInitialEnemies").intValue = 9;
            spawnerSo.FindProperty("maxInitialEnemies").intValue = 12;
            spawnerSo.FindProperty("maxActiveEnemies").intValue = 13;
            spawnerSo.FindProperty("respawnInterval").floatValue = 3.6f;

            var s2Zones = new[]
            {
                new EnemySpawner.SpawnZone { minX = 9.0f, maxX = 16.5f, rayOriginY = -0.45f },
                new EnemySpawner.SpawnZone { minX = 26.2f, maxX = 48.0f, rayOriginY = -0.45f },
                new EnemySpawner.SpawnZone { minX = 34.0f, maxX = 35.6f, rayOriginY = 3.2f },
                new EnemySpawner.SpawnZone { minX = 45.8f, maxX = 47.7f, rayOriginY = 3.2f },
                new EnemySpawner.SpawnZone { minX = 56.1f, maxX = 58.3f, rayOriginY = 1.0f },
                new EnemySpawner.SpawnZone { minX = 66.8f, maxX = 89.0f, rayOriginY = -0.45f },
                new EnemySpawner.SpawnZone { minX = 75.9f, maxX = 77.0f, rayOriginY = 3.2f },
                new EnemySpawner.SpawnZone { minX = 106.5f, maxX = 138.0f, rayOriginY = -0.45f },
                new EnemySpawner.SpawnZone { minX = 117.7f, maxX = 119.3f, rayOriginY = 3.2f },
                new EnemySpawner.SpawnZone { minX = 129.4f, maxX = 131.3f, rayOriginY = 3.2f }
            };
            SerializedProperty zonesProp = spawnerSo.FindProperty("spawnZones");
            zonesProp.arraySize = s2Zones.Length;
            for (int i = 0; i < s2Zones.Length; i++)
            {
                SerializedProperty elem = zonesProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("minX").floatValue = s2Zones[i].minX;
                elem.FindPropertyRelative("maxX").floatValue = s2Zones[i].maxX;
                elem.FindPropertyRelative("rayOriginY").floatValue = s2Zones[i].rayOriginY;
            }
            spawnerSo.ApplyModifiedPropertiesWithoutUndo();

            // Desert Treasure Chests
            string desertChestSprite = $"{DesertRoot}/Collectibles/Collectible_TreasureChest_07.png";
            GameObject chestsRoot = new GameObject("Collectibles");
            CreateChest("DesertChest_1", new Vector2(7.5f, groundY + 0.72f), chestsRoot.transform, desertChestSprite);
            CreateChest("DesertChest_2", new Vector2(23.2f, 0.75f + 0.72f), chestsRoot.transform, desertChestSprite);
            CreateChest("DesertChest_3", new Vector2(40.8f, 2.75f + 0.72f), chestsRoot.transform, desertChestSprite);
            CreateChest("DesertChest_4", new Vector2(49.5f, groundY + 0.72f), chestsRoot.transform, desertChestSprite);
            CreateChest("DesertChest_5", new Vector2(62.6f, 0.80f + 0.72f), chestsRoot.transform, desertChestSprite);
            CreateChest("DesertChest_6", new Vector2(82.2f, 2.75f + 0.72f), chestsRoot.transform, desertChestSprite);
            CreateChest("DesertChest_7", new Vector2(112.0f, -0.88f + 0.72f), chestsRoot.transform, desertChestSprite);
            CreateChest("DesertChest_8", new Vector2(124.5f, 2.75f + 0.72f), chestsRoot.transform, desertChestSprite);

            // Desert Sandstone Obelisk Finish
            CreateFinishGate(
                new Vector2(142.5f, groundY + 2.2f),
                $"{DesertRoot}/Checkpoints_Finish/Checkpoint_SandstoneObelisk_02.png",
                1.0f,
                "OBELISK TERKUNCI (Butuh 1 Kunci)",
                "OBELISK TERBUKA! MASUK!");

            var (uiManager, mathQuizUI) = CreateUIAndEventSystem();

            GameObject gmObj = new GameObject("GameManager");
            GameManager gm = gmObj.AddComponent<GameManager>();
            SerializedObject gmSo = new SerializedObject(gm);
            gmSo.FindProperty("stageNumber").intValue = 2;
            gmSo.FindProperty("nextStageSceneName").stringValue = "";
            gmSo.FindProperty("player").objectReferenceValue = playerObj.GetComponent<PlayerController>();
            gmSo.FindProperty("uiManager").objectReferenceValue = uiManager;
            gmSo.FindProperty("mathQuizUI").objectReferenceValue = mathQuizUI;
            gmSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, Stage2ScenePath);
        }

        private static void BuildParallaxLayer(
            string name,
            string spritePath,
            float scale,
            int sortingOrder,
            float parallaxFactor,
            float verticalOffset,
            Transform camTransform)
        {
            Sprite sprite = LoadSprite(spritePath);
            if (sprite == null)
            {
                return;
            }

            float tileWidth = sprite.bounds.size.x * scale - 0.08f;
            GameObject root = new GameObject(name);
            root.transform.position = new Vector3(camTransform.position.x, camTransform.position.y + verticalOffset, 0f);

            ParallaxBackground pb = root.AddComponent<ParallaxBackground>();
            SerializedObject so = new SerializedObject(pb);
            so.FindProperty("cameraTransform").objectReferenceValue = camTransform;
            so.FindProperty("parallaxFactor").floatValue = parallaxFactor;
            so.FindProperty("spriteWorldWidth").floatValue = tileWidth;
            so.FindProperty("lockVerticalToCamera").boolValue = true;
            so.FindProperty("verticalOffset").floatValue = verticalOffset;
            so.ApplyModifiedPropertiesWithoutUndo();

            for (int i = -1; i <= 1; i++)
            {
                float sx = (i != 0) ? -scale : scale;
                GameObject tile = new GameObject($"{name}_Tile_{i + 2}");
                tile.transform.SetParent(root.transform, false);
                tile.transform.localScale = new Vector3(sx, scale, 1f);
                tile.transform.localPosition = new Vector3(
                    i * tileWidth - sprite.bounds.center.x * sx,
                    -sprite.bounds.center.y * scale,
                    0f);

                SpriteRenderer sr = tile.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                sr.sortingOrder = sortingOrder;
            }
        }

        private static void CreateGroundSegment(string name, Sprite sprite, float startX, float topSurfaceY, float scale, Transform parent, float colliderHeightRatio = 0.72f)
        {
            GameObject obj = new GameObject(name);
            obj.layer = GroundLayer;
            obj.transform.SetParent(parent, false);
            obj.transform.localScale = new Vector3(scale, scale, 1f);

            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 0;

            float localLeft = sprite.bounds.min.x;
            float localTop = sprite.bounds.max.y;
            obj.transform.position = new Vector3(startX - localLeft * scale, topSurfaceY - localTop * scale, 0f);

            BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
            col.size = new Vector2(sprite.bounds.size.x, sprite.bounds.size.y * colliderHeightRatio);
            col.offset = new Vector2(sprite.bounds.center.x, sprite.bounds.center.y - sprite.bounds.size.y * (1f - colliderHeightRatio) * 0.5f);
        }

        private static void CreateGroundedPlatform(string name, int frameNumber, float centerX, float groundY, float scale, bool flipX, Transform parent)
        {
            GetPlatformMetrics(frameNumber, out float localBotY, out _, out _, out _, out _, out _);
            float posY = (groundY - 0.02f) - localBotY * scale;
            CreatePlatformInternal(name, frameNumber, new Vector2(centerX, posY), scale, flipX, parent);
        }

        private static void CreatePlatformAtTopSurface(string name, int frameNumber, float centerX, float desiredTopY, float scale, bool flipX, Transform parent)
        {
            GetPlatformMetrics(frameNumber, out _, out float localTopY, out _, out _, out _, out _);
            float posY = desiredTopY - localTopY * scale;
            CreatePlatformInternal(name, frameNumber, new Vector2(centerX, posY), scale, flipX, parent);
        }

        private static void CreatePlatformInternal(string name, int frameNumber, Vector2 pos, float scale, bool flipX, Transform parent)
        {
            string path = $"Assets/Background/Jungle/08_Root_Stone_Platforms/08_Root_Stone_Platforms_Frame_{frameNumber:00}.png";
            Sprite sprite = LoadSprite(path);
            if (sprite == null)
            {
                return;
            }

            GameObject obj = new GameObject(name);
            obj.layer = GroundLayer;
            obj.transform.SetParent(parent, false);
            obj.transform.position = pos;
            obj.transform.localScale = new Vector3(flipX ? -scale : scale, scale, 1f);

            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 1;

            GetPlatformMetrics(frameNumber, out _, out _, out Vector2 colOffset, out Vector2 colSize, out bool hasBaseCol, out Vector2 baseSize);

            BoxCollider2D topCol = obj.AddComponent<BoxCollider2D>();
            topCol.offset = colOffset;
            topCol.size = colSize;

            if (hasBaseCol)
            {
                BoxCollider2D baseCol = obj.AddComponent<BoxCollider2D>();
                baseCol.offset = new Vector2(0f, -0.7f);
                baseCol.size = baseSize;
            }
        }

        private static void GetPlatformMetrics(
            int frameNumber,
            out float localBotY,
            out float localTopY,
            out Vector2 topColOffset,
            out Vector2 topColSize,
            out bool hasBaseCol,
            out Vector2 baseColSize)
        {
            hasBaseCol = false;
            baseColSize = Vector2.zero;

            switch (frameNumber)
            {
                case 1:
                    localBotY = -2.23f;
                    localTopY = 2.20f;
                    topColOffset = new Vector2(0f, 1.92f);
                    topColSize = new Vector2(4.25f, 0.56f);
                    break;
                case 2:
                    localBotY = -1.25f;
                    localTopY = 1.24f;
                    topColOffset = new Vector2(0.99f, 1.00f);
                    topColSize = new Vector2(2.35f, 0.48f);
                    break;
                case 3:
                    localBotY = -0.98f;
                    localTopY = 0.98f;
                    topColOffset = new Vector2(1.21f, 0.75f);
                    topColSize = new Vector2(1.90f, 0.46f);
                    break;
                case 4:
                    localBotY = -1.51f;
                    localTopY = 1.50f;
                    topColOffset = new Vector2(-0.06f, 0.72f);
                    topColSize = new Vector2(2.85f, 1.56f);
                    hasBaseCol = true;
                    baseColSize = new Vector2(4.15f, 1.50f);
                    break;
                case 5:
                    localBotY = -1.16f;
                    localTopY = 1.14f;
                    topColOffset = new Vector2(0.05f, 0.74f);
                    topColSize = new Vector2(4.25f, 0.80f);
                    break;
                default: // Frame 6
                    localBotY = -0.92f;
                    localTopY = 0.90f;
                    topColOffset = new Vector2(0f, 0.52f);
                    topColSize = new Vector2(4.35f, 0.76f);
                    break;
            }
        }

        private static GameObject CreatePlayer(AnimatorController trexController, FlameProjectile flamePrefab)
        {
            GameObject player = new GameObject("TRex_Player");
            player.tag = "Player";
            player.layer = PlayerLayer;
            player.transform.position = new Vector3(0f, -2.4f, 0f);
            player.transform.localScale = new Vector3(0.55f, 0.55f, 1f);

            // Visual child isolates squash-and-stretch/breathing from physics collider
            GameObject visualObj = new GameObject("Visual");
            visualObj.transform.SetParent(player.transform, false);
            visualObj.transform.localPosition = Vector3.zero;
            visualObj.transform.localScale = Vector3.one;

            SpriteRenderer sr = visualObj.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite("Assets/TRex/01_TRex_Walk_6Frames/01_TRex_Walk_6Frames_Frame_01.png");
            sr.sortingOrder = 10;

            Animator anim = visualObj.AddComponent<Animator>();
            anim.runtimeAnimatorController = trexController;

            Rigidbody2D rb = player.AddComponent<Rigidbody2D>();
            rb.gravityScale = 2.8f;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            BoxCollider2D col = player.AddComponent<BoxCollider2D>();
            col.size = new Vector2(2.15f, 3.85f);
            col.offset = new Vector2(0f, 1.925f);

            GameObject groundCheck = new GameObject("GroundCheck");
            groundCheck.transform.SetParent(player.transform, false);
            groundCheck.transform.localPosition = new Vector3(0f, -0.05f, 0f);

            GameObject muzzlePoint = new GameObject("MuzzlePoint");
            muzzlePoint.transform.SetParent(player.transform, false);
            muzzlePoint.transform.localPosition = new Vector3(2.41f, 2.54f, 0f);

            PlayerController pc = player.AddComponent<PlayerController>();
            SerializedObject so = new SerializedObject(pc);
            so.FindProperty("visualTransform").objectReferenceValue = visualObj.transform;
            so.FindProperty("groundCheck").objectReferenceValue = groundCheck.transform;
            so.FindProperty("groundCheckSize").vector2Value = new Vector2(1.05f, 0.22f);
            so.FindProperty("groundLayer").intValue = 1 << GroundLayer;
            so.FindProperty("flameProjectilePrefab").objectReferenceValue = flamePrefab;
            so.FindProperty("muzzlePoint").objectReferenceValue = muzzlePoint.transform;
            so.ApplyModifiedPropertiesWithoutUndo();

            return player;
        }

        private static void CreateDesertGroundedPlatform(string name, string fileName, float centerX, float groundY, float scale, Transform parent)
        {
            GetDesertPlatformMetrics(fileName, out float localBotY, out _, out _, out _);
            float posY = (groundY - 0.02f) - localBotY * scale;
            CreateDesertPlatformInternal(name, fileName, new Vector2(centerX, posY), scale, parent);
        }

        private static void CreateDesertPlatformAtTop(string name, string fileName, float centerX, float desiredTopY, float scale, Transform parent)
        {
            GetDesertPlatformMetrics(fileName, out _, out float localTopY, out _, out _);
            float posY = desiredTopY - localTopY * scale;
            CreateDesertPlatformInternal(name, fileName, new Vector2(centerX, posY), scale, parent);
        }

        private static void CreateDesertPlatformInternal(string name, string fileName, Vector2 pos, float scale, Transform parent)
        {
            Sprite sprite = LoadSprite($"{DesertRoot}/Platforms/{fileName}");
            if (sprite == null)
            {
                return;
            }

            GameObject obj = new GameObject(name);
            obj.layer = GroundLayer;
            obj.transform.SetParent(parent, false);
            obj.transform.position = pos;
            obj.transform.localScale = new Vector3(scale, scale, 1f);

            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 1;

            GetDesertPlatformMetrics(fileName, out _, out _, out Vector2 colOffset, out Vector2 colSize);
            BoxCollider2D col = obj.AddComponent<BoxCollider2D>();
            col.offset = colOffset;
            col.size = colSize;
        }

        private static void GetDesertPlatformMetrics(string fileName, out float localBotY, out float localTopY, out Vector2 colOffset, out Vector2 colSize)
        {
            if (fileName.StartsWith("Floating_Platform_Short"))
            {
                localBotY = -1.62f;
                localTopY = 1.30f;
                colOffset = new Vector2(-0.04f, 0.85f);
                colSize = new Vector2(3.10f, 0.90f);
            }
            else if (fileName.StartsWith("Floating_Platform_Medium"))
            {
                localBotY = -1.16f;
                localTopY = 0.91f;
                colOffset = new Vector2(0.01f, 0.46f);
                colSize = new Vector2(3.50f, 0.90f);
            }
            else if (fileName.StartsWith("Floating_Platform_Long"))
            {
                localBotY = -0.98f;
                localTopY = 0.67f;
                colOffset = new Vector2(0.02f, 0.28f);
                colSize = new Vector2(4.02f, 0.78f);
            }
            else if (fileName.StartsWith("Wooden_Desert_Bridge"))
            {
                localBotY = -0.57f;
                localTopY = 0.25f;
                colOffset = new Vector2(0f, 0f);
                colSize = new Vector2(4.40f, 0.50f);
            }
            else if (fileName.StartsWith("Cliff_Platform_02"))
            {
                localBotY = -1.52f;
                localTopY = 1.52f;
                colOffset = new Vector2(-0.38f, 0f);
                colSize = new Vector2(2.60f, 3.04f);
            }
            else if (fileName.StartsWith("Cliff_Platform_03"))
            {
                localBotY = -1.09f;
                localTopY = 1.09f;
                colOffset = new Vector2(0.04f, 0f);
                colSize = new Vector2(1.76f, 2.18f);
            }
            else if (fileName.StartsWith("Cliff_Platform"))
            {
                localBotY = -1.12f;
                localTopY = 1.12f;
                colOffset = new Vector2(0.02f, 0f);
                colSize = new Vector2(2.50f, 2.24f);
            }
            else // StoneBlock_Platform_01/02/03
            {
                localBotY = -0.92f;
                localTopY = 0.92f;
                colOffset = new Vector2(0f, 0f);
                colSize = new Vector2(3.86f, 1.84f);
            }
        }

        private static void CreateDesertProp(string name, string assetPath, float centerX, float groundY, float scale, int sortingOrder, Transform parent)
        {
            Sprite sprite = LoadSprite(assetPath);
            if (sprite == null)
            {
                return;
            }

            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.transform.localScale = new Vector3(scale, scale, 1f);
            float posY = groundY - sprite.bounds.min.y * scale - 0.05f;
            obj.transform.position = new Vector3(centerX, posY, 0f);

            SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
        }

        private static PlantHealthBar CreateHealthBarCanvas(Transform parent, float localY)
        {
            GameObject hbCanvasObj = new GameObject("HealthBarCanvas");
            hbCanvasObj.transform.SetParent(parent, false);
            hbCanvasObj.transform.localPosition = new Vector3(0f, localY, 0f);
            hbCanvasObj.transform.localScale = new Vector3(0.025f, 0.025f, 1f);

            Canvas hbCanvas = hbCanvasObj.AddComponent<Canvas>();
            hbCanvas.renderMode = RenderMode.WorldSpace;
            hbCanvas.sortingOrder = 22;

            RectTransform hbRect = hbCanvasObj.GetComponent<RectTransform>();
            hbRect.sizeDelta = new Vector2(120f, 24f);

            Image frameImg = hbCanvasObj.AddComponent<Image>();
            frameImg.color = new Color(0.06f, 0.08f, 0.07f, 0.9f);

            Image[] barImages = new Image[4];
            float startX = -42f;
            float stepX = 28f;
            for (int i = 0; i < 4; i++)
            {
                GameObject segObj = new GameObject($"HP_Bar_{i + 1}");
                segObj.transform.SetParent(hbCanvasObj.transform, false);
                RectTransform srBar = segObj.AddComponent<RectTransform>();
                srBar.anchorMin = new Vector2(0.5f, 0.5f);
                srBar.anchorMax = new Vector2(0.5f, 0.5f);
                srBar.pivot = new Vector2(0.5f, 0.5f);
                srBar.anchoredPosition = new Vector2(startX + i * stepX, 0f);
                srBar.sizeDelta = new Vector2(24f, 14f);

                Image segImg = segObj.AddComponent<Image>();
                segImg.color = new Color(0.24f, 0.85f, 0.34f, 1f);
                barImages[i] = segImg;
            }

            PlantHealthBar healthBar = hbCanvasObj.AddComponent<PlantHealthBar>();
            SerializedObject hbSo = new SerializedObject(healthBar);
            SerializedProperty segsProp = hbSo.FindProperty("barSegments");
            segsProp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                segsProp.GetArrayElementAtIndex(i).objectReferenceValue = barImages[i];
            }
            hbSo.ApplyModifiedPropertiesWithoutUndo();
            return healthBar;
        }

        private static GameObject CreatePlantPrefab(AnimatorController plantController)
        {
            GameObject plant = new GameObject("CarnivorousPlant");
            plant.layer = EnemyLayer;
            plant.transform.localScale = new Vector3(0.52f, 0.52f, 1f);

            SpriteRenderer sr = plant.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite("Assets/CarnivorousPlant/01_CarnivorousPlant_Idle_6Frames/01_CarnivorousPlant_Idle_6Frames_Frame_01.png");
            sr.sortingOrder = 8;

            Animator anim = plant.AddComponent<Animator>();
            anim.runtimeAnimatorController = plantController;

            BoxCollider2D triggerCol = plant.AddComponent<BoxCollider2D>();
            triggerCol.isTrigger = true;
            triggerCol.size = new Vector2(2.4f, 3.4f);
            triggerCol.offset = new Vector2(0f, 1.7f);

            PlantHealthBar healthBar = CreateHealthBarCanvas(plant.transform, 4.55f);

            CarnivorousPlantAI ai = plant.AddComponent<CarnivorousPlantAI>();
            SerializedObject so = new SerializedObject(ai);
            so.FindProperty("maxHealth").intValue = 4;
            so.FindProperty("healthBar").objectReferenceValue = healthBar;
            so.FindProperty("playerLayer").intValue = 1 << PlayerLayer;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(plant, PlantPrefabPath);
            PrefabUtility.SaveAsPrefabAsset(plant, PlantResourcesPrefabPath);
            Object.DestroyImmediate(plant);

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(PlantPrefabPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(PlantResourcesPrefabPath, ImportAssetOptions.ForceSynchronousImport);

            GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(PlantPrefabPath);
            return loaded != null ? loaded : AssetDatabase.LoadAssetAtPath<GameObject>(PlantResourcesPrefabPath);
        }

        private static GameObject CreateMummyPrefab(AnimatorController mummyController)
        {
            GameObject mummy = new GameObject("Mummy");
            mummy.layer = EnemyLayer;
            mummy.transform.localScale = new Vector3(0.52f, 0.52f, 1f);

            SpriteRenderer sr = mummy.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite("Assets/mummy/Idle/Mummy_Idle_01.png");
            sr.sortingOrder = 8;

            Animator anim = mummy.AddComponent<Animator>();
            anim.runtimeAnimatorController = mummyController;

            BoxCollider2D triggerCol = mummy.AddComponent<BoxCollider2D>();
            triggerCol.isTrigger = true;
            triggerCol.size = new Vector2(2.4f, 4.1f);
            triggerCol.offset = new Vector2(0f, 2.05f);

            PlantHealthBar healthBar = CreateHealthBarCanvas(mummy.transform, 4.75f);

            MummyAI ai = mummy.AddComponent<MummyAI>();
            SerializedObject so = new SerializedObject(ai);
            so.FindProperty("maxHealth").intValue = 4;
            so.FindProperty("healthBar").objectReferenceValue = healthBar;
            so.FindProperty("groundLayer").intValue = 1 << GroundLayer;
            so.FindProperty("playerLayer").intValue = 1 << PlayerLayer;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(mummy, MummyPrefabPath);
            PrefabUtility.SaveAsPrefabAsset(mummy, MummyResourcesPrefabPath);
            Object.DestroyImmediate(mummy);

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(MummyPrefabPath, ImportAssetOptions.ForceSynchronousImport);
            AssetDatabase.ImportAsset(MummyResourcesPrefabPath, ImportAssetOptions.ForceSynchronousImport);

            GameObject loaded = AssetDatabase.LoadAssetAtPath<GameObject>(MummyPrefabPath);
            return loaded != null ? loaded : AssetDatabase.LoadAssetAtPath<GameObject>(MummyResourcesPrefabPath);
        }

        private static void CreateChest(string name, Vector2 pos, Transform parent, string spritePath = "Assets/Background/Jungle/14_Collectibles/14_Collectibles_Frame_06.png")
        {
            GameObject chest = new GameObject(name);
            chest.transform.SetParent(parent, false);
            chest.transform.position = pos;
            chest.transform.localScale = new Vector3(0.35f, 0.35f, 1f);

            SpriteRenderer sr = chest.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite(spritePath);
            sr.sortingOrder = 6;

            BoxCollider2D col = chest.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(3.8f, 3.8f);

            GameObject promptCanvasObj = new GameObject("InteractPrompt");
            promptCanvasObj.transform.SetParent(chest.transform, false);
            promptCanvasObj.transform.localPosition = new Vector3(0f, 3.1f, 0f);
            promptCanvasObj.transform.localScale = new Vector3(0.03f, 0.03f, 1f);
            Canvas promptCanvas = promptCanvasObj.AddComponent<Canvas>();
            promptCanvas.renderMode = RenderMode.WorldSpace;
            promptCanvas.sortingOrder = 25;

            RectTransform pcr = promptCanvasObj.GetComponent<RectTransform>();
            pcr.sizeDelta = new Vector2(180f, 52f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 24);
            Text promptText = CreateUIText("PromptText", promptCanvasObj.transform, font, "[E] Buka Peti", 26, TextAnchor.MiddleCenter, new Color(1f, 0.94f, 0.45f, 1f));
            RectTransform ptr = promptText.rectTransform;
            ptr.anchorMin = Vector2.zero;
            ptr.anchorMax = Vector2.one;
            ptr.offsetMin = Vector2.zero;
            ptr.offsetMax = Vector2.zero;

            TreasureChest tc = chest.AddComponent<TreasureChest>();
            SerializedObject tcSo = new SerializedObject(tc);
            tcSo.FindProperty("interactPrompt").objectReferenceValue = promptCanvasObj;
            tcSo.ApplyModifiedPropertiesWithoutUndo();
            promptCanvasObj.SetActive(false);
        }

        private static void CreateFinishGate(
            Vector2 pos,
            string spritePath = "Assets/Background/Jungle/15_Checkpoints_Finish/15_Checkpoints_Finish_Frame_03.png",
            float scale = 1.1f,
            string lockedText = "TERKUNCI (Butuh 1 Kunci)",
            string unlockedText = "GOA TERBUKA! MASUK!")
        {
            GameObject gate = new GameObject("FinishGate");
            gate.transform.position = pos;
            gate.transform.localScale = new Vector3(scale, scale, 1f);

            SpriteRenderer sr = gate.AddComponent<SpriteRenderer>();
            sr.sprite = LoadSprite(spritePath);
            sr.sortingOrder = 5;

            BoxCollider2D col = gate.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.2f, 3.0f);
            col.offset = new Vector2(0f, -0.35f);

            GameObject statusCanvasObj = new GameObject("CaveStatusCanvas");
            statusCanvasObj.transform.SetParent(gate.transform, false);
            statusCanvasObj.transform.localPosition = new Vector3(0f, 2.55f, 0f);
            statusCanvasObj.transform.localScale = new Vector3(0.015f, 0.015f, 1f);
            Canvas statusCanvas = statusCanvasObj.AddComponent<Canvas>();
            statusCanvas.renderMode = RenderMode.WorldSpace;
            statusCanvas.sortingOrder = 26;
            RectTransform scr = statusCanvasObj.GetComponent<RectTransform>();
            scr.sizeDelta = new Vector2(360f, 54f);

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 24);
            Text statusText = CreateUIText("StatusText", statusCanvasObj.transform, font, lockedText, 24, TextAnchor.MiddleCenter, new Color(1f, 0.58f, 0.42f, 1f));
            RectTransform str = statusText.rectTransform;
            str.anchorMin = Vector2.zero;
            str.anchorMax = Vector2.one;
            str.offsetMin = Vector2.zero;
            str.offsetMax = Vector2.zero;

            FinishGate fg = gate.AddComponent<FinishGate>();
            SerializedObject fgSo = new SerializedObject(fg);
            fgSo.FindProperty("statusLabel").objectReferenceValue = statusText;
            fgSo.FindProperty("lockedText").stringValue = lockedText;
            fgSo.FindProperty("unlockedText").stringValue = unlockedText;
            fgSo.ApplyModifiedPropertiesWithoutUndo();
        }

        private static (UIManager, MathQuizUI) CreateUIAndEventSystem()
        {
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont("Arial", 24);
            }

            Sprite heartFull = LoadSprite($"{UISpriteRoot}/HeartFull.png");
            Sprite heartEmpty = LoadSprite($"{UISpriteRoot}/HeartEmpty.png");
            Sprite panelSprite = LoadSprite($"{UISpriteRoot}/PanelRounded.png");
            Sprite keySprite = LoadSprite($"{UISpriteRoot}/KeyIcon.png");
            Sprite flameIconSprite = LoadSprite("Assets/TRex/08_Flame_VFX_6Frames/08_Flame_VFX_6Frames_Frame_04.png");

            GameObject esObj = new GameObject("EventSystem");
            esObj.AddComponent<EventSystem>();
            esObj.AddComponent<InputSystemUIInputModule>();

            GameObject canvasObj = new GameObject("GameCanvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            UIManager uiManager = canvasObj.AddComponent<UIManager>();
            MathQuizUI mathQuizUI = canvasObj.AddComponent<MathQuizUI>();

            // HUD Top Bar
            GameObject hudBar = CreateUIPanel("HUD_Bar", canvasObj.transform, panelSprite, new Color(0.08f, 0.16f, 0.11f, 0.78f));
            RectTransform hudRect = hudBar.GetComponent<RectTransform>();
            hudRect.anchorMin = new Vector2(0f, 1f);
            hudRect.anchorMax = new Vector2(1f, 1f);
            hudRect.pivot = new Vector2(0.5f, 1f);
            hudRect.anchoredPosition = new Vector2(0f, -16f);
            hudRect.sizeDelta = new Vector2(-48f, 84f);

            Image[] hearts = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                GameObject hObj = new GameObject($"Heart_{i + 1}");
                hObj.transform.SetParent(hudBar.transform, false);
                RectTransform hr = hObj.AddComponent<RectTransform>();
                hr.anchorMin = new Vector2(0f, 0.5f);
                hr.anchorMax = new Vector2(0f, 0.5f);
                hr.pivot = new Vector2(0f, 0.5f);
                hr.anchoredPosition = new Vector2(28f + i * 66f, 0f);
                hr.sizeDelta = new Vector2(52f, 52f);
                Image hi = hObj.AddComponent<Image>();
                hi.sprite = heartFull;
                hearts[i] = hi;
            }

            // Ammo HUD (Flame icon + count)
            GameObject ammoIconObj = new GameObject("AmmoIcon");
            ammoIconObj.transform.SetParent(hudBar.transform, false);
            RectTransform ammoIconRect = ammoIconObj.AddComponent<RectTransform>();
            ammoIconRect.anchorMin = new Vector2(0f, 0.5f);
            ammoIconRect.anchorMax = new Vector2(0f, 0.5f);
            ammoIconRect.pivot = new Vector2(0f, 0.5f);
            ammoIconRect.anchoredPosition = new Vector2(260f, 0f);
            ammoIconRect.sizeDelta = new Vector2(54f, 44f);
            Image ammoIcon = ammoIconObj.AddComponent<Image>();
            ammoIcon.sprite = flameIconSprite;
            ammoIcon.preserveAspect = true;

            Text ammoText = CreateUIText("AmmoText", hudBar.transform, font, "Peluru: 0", 30, TextAnchor.MiddleLeft, new Color(1f, 0.68f, 0.25f, 1f));
            RectTransform ammoTextRect = ammoText.GetComponent<RectTransform>();
            ammoTextRect.anchorMin = new Vector2(0f, 0.5f);
            ammoTextRect.anchorMax = new Vector2(0f, 0.5f);
            ammoTextRect.pivot = new Vector2(0f, 0.5f);
            ammoTextRect.anchoredPosition = new Vector2(322f, 0f);
            ammoTextRect.sizeDelta = new Vector2(210f, 56f);

            // Key HUD (Key icon + Kunci: 0/1)
            GameObject keyIconObj = new GameObject("KeyIcon");
            keyIconObj.transform.SetParent(hudBar.transform, false);
            RectTransform keyIconRect = keyIconObj.AddComponent<RectTransform>();
            keyIconRect.anchorMin = new Vector2(0f, 0.5f);
            keyIconRect.anchorMax = new Vector2(0f, 0.5f);
            keyIconRect.pivot = new Vector2(0f, 0.5f);
            keyIconRect.anchoredPosition = new Vector2(530f, 0f);
            keyIconRect.sizeDelta = new Vector2(46f, 46f);
            Image keyIcon = keyIconObj.AddComponent<Image>();
            keyIcon.sprite = keySprite;
            keyIcon.preserveAspect = true;

            Text keyStatusText = CreateUIText("KeyStatusText", hudBar.transform, font, "Kunci: 0/1", 30, TextAnchor.MiddleLeft, new Color(0.65f, 0.68f, 0.65f, 0.8f));
            RectTransform keyTextRect = keyStatusText.GetComponent<RectTransform>();
            keyTextRect.anchorMin = new Vector2(0f, 0.5f);
            keyTextRect.anchorMax = new Vector2(0f, 0.5f);
            keyTextRect.pivot = new Vector2(0f, 0.5f);
            keyTextRect.anchoredPosition = new Vector2(582f, 0f);
            keyTextRect.sizeDelta = new Vector2(210f, 56f);

            Text stageText = CreateUIText("StageText", hudBar.transform, font, "Stage 1", 30, TextAnchor.MiddleCenter, new Color(0.75f, 0.96f, 0.72f, 1f));
            RectTransform stageRect = stageText.GetComponent<RectTransform>();
            stageRect.anchorMin = new Vector2(0.5f, 0.5f);
            stageRect.anchorMax = new Vector2(0.5f, 0.5f);
            stageRect.anchoredPosition = new Vector2(-15f, 0f);
            stageRect.sizeDelta = new Vector2(180f, 56f);

            Text scoreText = CreateUIText("ScoreText", hudBar.transform, font, "Skor: 0", 32, TextAnchor.MiddleCenter, Color.white);
            RectTransform scoreRect = scoreText.GetComponent<RectTransform>();
            scoreRect.anchorMin = new Vector2(0.5f, 0.5f);
            scoreRect.anchorMax = new Vector2(0.5f, 0.5f);
            scoreRect.anchoredPosition = new Vector2(220f, 0f);
            scoreRect.sizeDelta = new Vector2(280f, 60f);

            Text chestText = CreateUIText("ChestProgressText", hudBar.transform, font, "Peti: 0/8", 32, TextAnchor.MiddleRight, new Color(1f, 0.88f, 0.38f, 1f));
            RectTransform chestRect = chestText.GetComponent<RectTransform>();
            chestRect.anchorMin = new Vector2(1f, 0.5f);
            chestRect.anchorMax = new Vector2(1f, 0.5f);
            chestRect.pivot = new Vector2(1f, 0.5f);
            chestRect.anchoredPosition = new Vector2(-32f, 0f);
            chestRect.sizeDelta = new Vector2(300f, 60f);

            Text toastText = CreateUIText("ToastText", canvasObj.transform, font, "", 32, TextAnchor.MiddleCenter, new Color(1f, 0.96f, 0.72f, 1f));
            RectTransform toastRect = toastText.GetComponent<RectTransform>();
            toastRect.anchorMin = new Vector2(0.5f, 1f);
            toastRect.anchorMax = new Vector2(0.5f, 1f);
            toastRect.pivot = new Vector2(0.5f, 1f);
            toastRect.anchoredPosition = new Vector2(0f, -118f);
            toastRect.sizeDelta = new Vector2(960f, 56f);

            // Start Overlay
            GameObject startPanel = CreateFullOverlay("StartPanel", canvasObj.transform, panelSprite, new Color(0.06f, 0.14f, 0.09f, 0.92f), 1060f, 600f);
            Text startTitle = CreateUIText("StartTitle", startPanel.transform, font, "PETUALANGAN T-REX: KUIS HUTAN", 48, TextAnchor.MiddleCenter, new Color(1f, 0.88f, 0.35f, 1f));
            SetAnchoredPos(startTitle.rectTransform, 0f, 175f, 940f, 80f);

            Text startControls = CreateUIText(
                "StartControls",
                startPanel.transform,
                font,
                "Misi: Cari 1 Kunci tersembunyi di salah satu peti, lalu masuk ke goa!\n\nKontrol:\nA / D atau Panah Kiri / Kanan : Jalan   |   Shift : Lari Cepat\nW / Space / Panah Atas : Lompat   |   S / Panah Bawah : Menunduk\nF / J / K / Klik Kiri : Sembur Api   |   E / Sentuh Peti : Kuis Matematika",
                26,
                TextAnchor.MiddleCenter,
                Color.white);
            SetAnchoredPos(startControls.rectTransform, 0f, 0f, 960f, 240f);

            Button startBtn = CreateUIButton("StartButton", startPanel.transform, panelSprite, font, "MULAI MAIN", new Color(0.24f, 0.72f, 0.32f, 1f), Color.white, 36);
            SetAnchoredPos(startBtn.GetComponent<RectTransform>(), 0f, -195f, 340f, 78f);

            // Quiz Popup
            GameObject quizPanel = CreateFullOverlay("MathQuizPanel", canvasObj.transform, panelSprite, new Color(0.07f, 0.14f, 0.12f, 0.95f), 880f, 580f);
            Text quizTitle = CreateUIText("QuizTitle", quizPanel.transform, font, "KUIS PETI HARTA KARUN", 36, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.32f, 1f));
            SetAnchoredPos(quizTitle.rectTransform, 0f, 220f, 760f, 60f);

            Text quizQuestion = CreateUIText("QuizQuestion", quizPanel.transform, font, "12 + 8 = ?", 62, TextAnchor.MiddleCenter, Color.white);
            SetAnchoredPos(quizQuestion.rectTransform, 0f, 125f, 760f, 95f);

            Text quizFeedback = CreateUIText("QuizFeedback", quizPanel.transform, font, "Pilih jawaban:", 28, TextAnchor.MiddleCenter, new Color(0.95f, 0.92f, 0.78f, 1f));
            SetAnchoredPos(quizFeedback.rectTransform, 0f, 45f, 780f, 50f);

            Button[] optButtons = new Button[4];
            Text[] optLabels = new Text[4];
            Vector2[] optPositions =
            {
                new Vector2(-195f, -65f),
                new Vector2(195f, -65f),
                new Vector2(-195f, -175f),
                new Vector2(195f, -175f)
            };

            for (int i = 0; i < 4; i++)
            {
                Button btn = CreateUIButton($"OptionButton_{i + 1}", quizPanel.transform, panelSprite, font, $"Opt {i + 1}", new Color(0.95f, 0.96f, 0.92f, 1f), new Color(0.1f, 0.15f, 0.12f, 1f), 34);
                SetAnchoredPos(btn.GetComponent<RectTransform>(), optPositions[i].x, optPositions[i].y, 350f, 82f);
                optButtons[i] = btn;
                optLabels[i] = btn.GetComponentInChildren<Text>();
            }
            quizPanel.SetActive(false);

            // Game Over Overlay
            GameObject gameOverPanel = CreateFullOverlay("GameOverPanel", canvasObj.transform, panelSprite, new Color(0.22f, 0.06f, 0.06f, 0.93f), 780f, 440f);
            Text goTitle = CreateUIText("GameOverTitle", gameOverPanel.transform, font, "GAME OVER", 60, TextAnchor.MiddleCenter, new Color(1f, 0.42f, 0.42f, 1f));
            SetAnchoredPos(goTitle.rectTransform, 0f, 120f, 680f, 85f);

            Text goSummary = CreateUIText("GameOverSummary", gameOverPanel.transform, font, "Skor Akhir: 0", 30, TextAnchor.MiddleCenter, Color.white);
            SetAnchoredPos(goSummary.rectTransform, 0f, 10f, 700f, 105f);

            Button restartBtn = CreateUIButton("RestartButton", gameOverPanel.transform, panelSprite, font, "RESTART", new Color(0.86f, 0.3f, 0.25f, 1f), Color.white, 34);
            SetAnchoredPos(restartBtn.GetComponent<RectTransform>(), 0f, -125f, 320f, 76f);
            gameOverPanel.SetActive(false);

            // Victory Overlay
            GameObject victoryPanel = CreateFullOverlay("VictoryPanel", canvasObj.transform, panelSprite, new Color(0.08f, 0.22f, 0.12f, 0.93f), 820f, 460f);
            Text winTitle = CreateUIText("VictoryTitle", victoryPanel.transform, font, "VICTORY! MENANG!", 58, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.3f, 1f));
            SetAnchoredPos(winTitle.rectTransform, 0f, 125f, 720f, 85f);

            Text winSummary = CreateUIText("VictorySummary", victoryPanel.transform, font, "Total Skor: 0", 32, TextAnchor.MiddleCenter, Color.white);
            SetAnchoredPos(winSummary.rectTransform, 0f, 10f, 740f, 110f);

            Button playAgainBtn = CreateUIButton("PlayAgainButton", victoryPanel.transform, panelSprite, font, "MAIN LAGI", new Color(0.24f, 0.74f, 0.34f, 1f), Color.white, 34);
            SetAnchoredPos(playAgainBtn.GetComponent<RectTransform>(), 0f, -130f, 320f, 76f);
            victoryPanel.SetActive(false);

            // Wire UIManager fields
            SerializedObject uiSo = new SerializedObject(uiManager);
            SerializedProperty heartsProp = uiSo.FindProperty("heartIcons");
            heartsProp.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                heartsProp.GetArrayElementAtIndex(i).objectReferenceValue = hearts[i];
            }
            uiSo.FindProperty("heartFullSprite").objectReferenceValue = heartFull;
            uiSo.FindProperty("heartEmptySprite").objectReferenceValue = heartEmpty;
            uiSo.FindProperty("stageText").objectReferenceValue = stageText;
            uiSo.FindProperty("scoreText").objectReferenceValue = scoreText;
            uiSo.FindProperty("chestProgressText").objectReferenceValue = chestText;
            uiSo.FindProperty("ammoIcon").objectReferenceValue = ammoIcon;
            uiSo.FindProperty("ammoText").objectReferenceValue = ammoText;
            uiSo.FindProperty("keyIcon").objectReferenceValue = keyIcon;
            uiSo.FindProperty("keyStatusText").objectReferenceValue = keyStatusText;
            uiSo.FindProperty("toastText").objectReferenceValue = toastText;
            uiSo.FindProperty("startPanel").objectReferenceValue = startPanel;
            uiSo.FindProperty("startButton").objectReferenceValue = startBtn;
            uiSo.FindProperty("gameOverPanel").objectReferenceValue = gameOverPanel;
            uiSo.FindProperty("gameOverSummaryText").objectReferenceValue = goSummary;
            uiSo.FindProperty("restartButton").objectReferenceValue = restartBtn;
            uiSo.FindProperty("victoryPanel").objectReferenceValue = victoryPanel;
            uiSo.FindProperty("victoryTitleText").objectReferenceValue = winTitle;
            uiSo.FindProperty("victorySummaryText").objectReferenceValue = winSummary;
            uiSo.FindProperty("playAgainButton").objectReferenceValue = playAgainBtn;
            uiSo.FindProperty("playAgainButtonLabel").objectReferenceValue = playAgainBtn.GetComponentInChildren<Text>();
            uiSo.ApplyModifiedPropertiesWithoutUndo();

            // Wire MathQuizUI fields
            SerializedObject quizSo = new SerializedObject(mathQuizUI);
            quizSo.FindProperty("panelRoot").objectReferenceValue = quizPanel;
            quizSo.FindProperty("titleText").objectReferenceValue = quizTitle;
            quizSo.FindProperty("questionText").objectReferenceValue = quizQuestion;
            quizSo.FindProperty("feedbackText").objectReferenceValue = quizFeedback;
            SerializedProperty optBtnsProp = quizSo.FindProperty("optionButtons");
            SerializedProperty optLabelsProp = quizSo.FindProperty("optionLabels");
            optBtnsProp.arraySize = 4;
            optLabelsProp.arraySize = 4;
            for (int i = 0; i < 4; i++)
            {
                optBtnsProp.GetArrayElementAtIndex(i).objectReferenceValue = optButtons[i];
                optLabelsProp.GetArrayElementAtIndex(i).objectReferenceValue = optLabels[i];
            }
            quizSo.ApplyModifiedPropertiesWithoutUndo();

            return (uiManager, mathQuizUI);
        }

        private static GameObject CreateUIPanel(string name, Transform parent, Sprite sprite, Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();
            Image img = obj.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            return obj;
        }

        private static GameObject CreateFullOverlay(string name, Transform parent, Sprite panelSprite, Color cardColor, float width = 1040f, float height = 560f)
        {
            GameObject backdrop = new GameObject(name);
            backdrop.transform.SetParent(parent, false);
            RectTransform br = backdrop.AddComponent<RectTransform>();
            br.anchorMin = Vector2.zero;
            br.anchorMax = Vector2.one;
            br.offsetMin = Vector2.zero;
            br.offsetMax = Vector2.zero;

            Image dimImg = backdrop.AddComponent<Image>();
            dimImg.color = new Color(0f, 0f, 0f, 0.55f);

            GameObject card = CreateUIPanel($"{name}_Card", backdrop.transform, panelSprite, cardColor);
            RectTransform cr = card.GetComponent<RectTransform>();
            cr.anchorMin = new Vector2(0.5f, 0.5f);
            cr.anchorMax = new Vector2(0.5f, 0.5f);
            cr.sizeDelta = new Vector2(width, height);

            return backdrop;
        }

        private static Text CreateUIText(string name, Transform parent, Font font, string content, int fontSize, TextAnchor alignment, Color color)
        {
            GameObject obj = new GameObject(name);
            obj.transform.SetParent(parent, false);
            obj.AddComponent<RectTransform>();
            Text txt = obj.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = alignment;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;

            Shadow shadow = obj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.65f);
            shadow.effectDistance = new Vector2(2f, -2f);
            return txt;
        }

        private static Button CreateUIButton(string name, Transform parent, Sprite panelSprite, Font font, string label, Color bgColor, Color textColor, int fontSize)
        {
            GameObject obj = CreateUIPanel(name, parent, panelSprite, bgColor);
            Button btn = obj.AddComponent<Button>();
            ColorBlock colors = btn.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.92f, 0.95f, 0.92f, 1f);
            colors.pressedColor = new Color(0.8f, 0.85f, 0.8f, 1f);
            btn.colors = colors;

            Text txt = CreateUIText($"{name}_Label", obj.transform, font, label, fontSize, TextAnchor.MiddleCenter, textColor);
            RectTransform tr = txt.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = new Vector2(12f, 6f);
            tr.offsetMax = new Vector2(-12f, -6f);

            return btn;
        }

        private static void SetAnchoredPos(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(w, h);
        }
    }
}
