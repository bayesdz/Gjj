using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static FalseParadise.EditorTools.SandboxBuilder;
using LP = FalseParadise.EditorTools.LowPolyMeshes;

namespace FalseParadise.EditorTools
{
    /// <summary>
    /// Зона 2 — Деревня и крепость огров (пещера с проломом, стилизованный low-poly).
    /// Альтернативная версия: меню False Paradise → Alt, сцена Zone2_OgreVillage_Alt.unity
    /// (основную Zone2_OgreVillage строит Zone2Builder).
    /// Огромная пещера с гранёным сводом и сталактитами, пролом в своде, сквозь который
    /// в золотом тумане падают лучи заката. Внизу — деревня огров: круглые хижины под соломой,
    /// мощёная дорога, огород с тыквами, колодец, костёр, кузница с кирпичным горном.
    /// На скальном уступе — крепость огра-вождя, за ней лестница к свету.
    ///
    /// Око истины: в иллюзии свет кровавый, у хижин кости и шипы; в правде — тёплый закат,
    /// игрушки, бельё на верёвках, цветы.
    /// </summary>
    public static class OgreCavernBuilder
    {
        const string ScenePath = "Assets/_Game/Scenes/Zone2_OgreVillage_Alt.unity";
        const string MatDir = "Assets/_Game/Art/OgreCavern";

        // Пещера: эллипсоид
        static readonly Vector3 CaveCenter = new Vector3(0f, -2f, 5f);
        const float Rx = 62f, Ry = 44f, Rz = 80f;
        // Пролом в своде (направление в параметрах эллипсоида)
        static readonly Vector3 MouthDirParam = new Vector3(-0.40f, 0.72f, 0.566f).normalized;
        const float MouthCos = 0.955f;   // ≈ 17°
        // Куда падает главный луч
        static readonly Vector3 BeamTarget = new Vector3(2f, 0f, -12f);

        // Уступ с крепостью
        const float LedgeTop = 5.5f;
        static readonly Vector3 LedgeMin = new Vector3(-36f, 0f, 20f);
        static readonly Vector3 LedgeMax = new Vector3(-6f, 0f, 48f);

        static System.Random rng;

        // Материалы
        static Material mRock, mRockDark, mCeilA, mCeilB, mGround, mPath, mWood, mWoodDark, mThatch, mPlaster,
            mStone, mBrick, mRoofRed, mIron, mPumpkin, mLeaf, mLeafDark, mWindow, mForgeGlow, mFire, mBanner,
            mBone, mSkinIllusion, mSkinTruth, mEyeRed, mApron, mGold, mCloth1, mCloth2, mWater, mSkin, mLeather,
            mSteel, mMarble, mPortal, mFlower, mSpark, mDust, mBeam;

        [MenuItem("False Paradise/Alt/Build Zone 2 - Claude cavern (по картинке)")]
        public static void Menu() => Build(askSave: true);

        public static void Build(bool askSave = true)
        {
            if (askSave && !Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolder("Assets/_Game/Scenes");
            EnsureFolder(MatDir);
            rng = new System.Random(3303);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            CreateMaterials();

            var world = new GameObject("OgreCavern").transform;
            var torches = new List<Light>();
            var beams = new List<Renderer>();

            // ---------------- ОСВЕЩЕНИЕ ----------------
            Vector3 mouthWorld = CaveCenter + Vector3.Scale(MouthDirParam, new Vector3(Rx, Ry, Rz)) * 0.98f;
            Vector3 beamDir = (BeamTarget - mouthWorld).normalized;

            Light sun = null;
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) sun = l;
            sun.name = "Sun (сквозь пролом)";
            sun.transform.rotation = Quaternion.LookRotation(beamDir);
            sun.color = new Color(1f, 0.32f, 0.18f);
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.92f;
            RenderSettings.sun = sun;

            var sky = Skybox("Sky_OgreCavernSunset", new Color(0.95f, 0.55f, 0.30f), new Color(0.25f, 0.14f, 0.10f), atmosphereThickness: 1.25f, exposure: 1.35f, sunSize: 0.06f);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.20f, 0.12f, 0.13f);
            RenderSettings.ambientEquatorColor = new Color(0.20f, 0.14f, 0.13f);
            RenderSettings.ambientGroundColor = new Color(0.09f, 0.06f, 0.05f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0095f;
            RenderSettings.fogColor = new Color(0.30f, 0.12f, 0.10f);

            // ---------------- ПЕЩЕРА ----------------
            BuildCaveShell(world);
            BuildFloor(world);
            BuildStalactites(world);
            BuildWallRocks(world);
            BuildEntrance(world, torches);

            // ---------------- ЛУЧИ ----------------
            beams.Add(BuildBeam(world, "GodRay_Main", mouthWorld, BeamTarget, 15f, 20f));
            beams.Add(BuildBeam(world, "GodRay_Left", mouthWorld + new Vector3(-6f, 1f, 3f), BeamTarget + new Vector3(-14f, 0f, 6f), 6f, 9f));
            beams.Add(BuildBeam(world, "GodRay_Right", mouthWorld + new Vector3(5f, 0f, -3f), BeamTarget + new Vector3(12f, 0f, -4f), 5f, 8f));
            // Пылинки в луче
            for (int i = 0; i < 4; i++)
            {
                float k = 0.25f + i * 0.2f;
                var p = Vector3.Lerp(BeamTarget, mouthWorld, k);
                BuildAmbientParticles(world, $"BeamDust_{i}", p, new Vector3(12f, 10f, 12f), mDust,
                    new Color(1f, 0.85f, 0.55f, 0.8f), new Color(1f, 0.65f, 0.35f, 0.6f), 16f, 0.04f, 0.11f, -0.003f, 0.12f);
            }

            // ---------------- ДЕРЕВНЯ ----------------
            var village = new GameObject("Village").transform;
            village.SetParent(world, false);
            BuildPath(village);
            BuildRoundHut(village, "Hut_Garden", new Vector3(-6f, 0f, -14f), 160f, 3.4f, false);
            BuildRoundHut(village, "Hut_East", new Vector3(15f, 0f, -2f), 250f, 3.0f, true);
            BuildRoundHut(village, "Hut_West", new Vector3(-18f, 0f, 2f), 110f, 3.6f, true);
            BuildRoundHut(village, "Hut_North", new Vector3(19f, 0f, 14f), 220f, 3.2f, false);
            BuildRoundHut(village, "Hut_Ledge", new Vector3(4f, 0f, 18f), 190f, 2.8f, true);
            BuildSquareHouse(village, "House_Elder", new Vector3(-17f, 0f, -24f), 95f);
            BuildGarden(village, new Vector3(-8f, 0f, -31f), 10f, 7f);
            BuildGarden(village, new Vector3(-21f, 0f, -12f), 7f, 6f);
            BuildWell(village, new Vector3(3.8f, 0f, -9f));
            torches.Add(BuildCampfire(village, "Campfire", OnGround(new Vector3(10f, 0f, -7f)), mRock, mWoodDark, mForgeGlow, mSpark, new Color(1f, 0.55f, 0.22f)));
            BuildLogBench(village, new Vector3(10f, 0f, -4.6f), 0f);
            BuildLogBench(village, new Vector3(12.4f, 0f, -7.5f), 90f);
            BuildSmithy(village, new Vector3(9.5f, 0f, -33f), torches);

            Vector3[] lanterns =
            {
                new Vector3(-2.6f, 0f, -40f), new Vector3(2.8f, 0f, -32f), new Vector3(-3.0f, 0f, -22f),
                new Vector3(4.2f, 0f, -17f), new Vector3(-4.2f, 0f, -6f), new Vector3(-9.5f, 0f, 6f),
                new Vector3(-12.5f, 0f, 8f), new Vector3(-24.8f, 0f, 4.5f), new Vector3(8f, 0f, 6f)
            };
            for (int i = 0; i < lanterns.Length; i++) torches.Add(BuildLanternPost(village, $"Lantern_{i}", lanterns[i]));

            BuildVillageDressing(village);

            // Предметы для осмотра (+1 милосердие)
            BuildLetter(village, new Vector3(-13f, 0f, -21.5f));
            BuildCradle(village, new Vector3(-23.5f, 0f, -1f));

            // ---------------- КРЕПОСТЬ НА УСТУПЕ ----------------
            BuildLedgeAndFortress(world, torches);

            // ---------------- ЖИТЕЛИ ----------------
            BuildOgreEnemy(world, "OgreGuard_01", "ogre_guard_01", new Vector3(-6f, 0f, 2f), 200f, 1.0f, false, "");
            BuildOgreEnemy(world, "OgreGuard_02", "ogre_guard_02", new Vector3(-12f, 0f, 13f), 200f, 1.0f, false, "");
            BuildOgreSmithNpc(world, new Vector3(5.5f, 0f, -32f), -100f);
            BuildOgreEnemy(world, "OgreChief", MercyCounter.OgreChiefId, new Vector3(-21f, LedgeTop, 37f), 180f, 1.3f, true, "z2.chief_speech");

            // ---------------- СЮЖЕТНЫЕ ТРИГГЕРЫ ----------------
            var narr = new GameObject("Narration").transform;
            narr.SetParent(world, false);
            NarrationZone(narr, "z2.enter", OnGround(new Vector3(0f, 0f, -45f)) + Vector3.up, 3f, true);
            NarrationZone(narr, "z2.smith_seen", OnGround(new Vector3(6f, 0f, -30f)) + Vector3.up, 9f, false);
            NarrationZone(narr, "z2.fortress_enter", new Vector3(-20f, LedgeTop + 1f, 19f), 5f, false);
            var exit = new GameObject("ZoneExit_ToParadise");
            exit.transform.SetParent(narr, false);
            exit.transform.position = new Vector3(-12.5f, LedgeTop + 9f, 34f + 12.5f + 17.5f);
            var exitBox = exit.AddComponent<BoxCollider>();
            exitBox.isTrigger = true;
            exitBox.size = new Vector3(4f, 5f, 3f);

            // ---------------- ИГРОК ----------------
            var cam = CreatePlayer(new Vector3(0f, 1.1f, -46f));
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.farClipPlane = 320f;
            BuildViewModel(cam);
            new GameObject("HUD").AddComponent<GameHUD>();
            var shadows = new GameObject("ShadowDistance").AddComponent<ShadowDistanceOverride>();
            SetFloat(shadows, "shadowDistance", 150f);

            // ---------------- НАСТРОЕНИЕ: ИЛЛЮЗИЯ ↔ ПРАВДА ----------------
            var mood = new GameObject("TruthMood").AddComponent<TruthMood>();
            var so = new SerializedObject(mood);
            so.FindProperty("illusionAmbient").colorValue = new Color(0.20f, 0.12f, 0.13f);
            so.FindProperty("illusionFog").colorValue = new Color(0.30f, 0.12f, 0.10f);
            so.FindProperty("illusionTorch").colorValue = new Color(1f, 0.30f, 0.14f);
            so.FindProperty("truthAmbient").colorValue = new Color(0.34f, 0.28f, 0.32f);
            so.FindProperty("truthFog").colorValue = new Color(0.46f, 0.30f, 0.22f);
            so.FindProperty("truthTorch").colorValue = new Color(1f, 0.70f, 0.38f);
            so.FindProperty("fadeTime").floatValue = 0.6f;
            so.FindProperty("sun").objectReferenceValue = sun;
            so.FindProperty("illusionSun").colorValue = new Color(1f, 0.32f, 0.18f);
            so.FindProperty("truthSun").colorValue = new Color(1f, 0.78f, 0.45f);
            so.FindProperty("illusionSunIntensity").floatValue = 1.6f;
            so.FindProperty("truthSunIntensity").floatValue = 2.6f;
            so.FindProperty("driveFogDensity").boolValue = true;
            so.FindProperty("illusionFogDensity").floatValue = 0.0095f;
            so.FindProperty("truthFogDensity").floatValue = 0.0065f;
            FillList(so.FindProperty("torches"), torches);
            FillList(so.FindProperty("beams"), beams);
            so.ApplyModifiedPropertiesWithoutUndo();

            var vol = new GameObject("Global Volume").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = PostProfile();

            StaticEverything(world);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            Debug.Log($"[False Paradise] Зона 2 (пещера огров с проломом) собрана: {ScenePath}. Q — Око истины.");
        }

        // =====================================================================
        // МАТЕРИАЛЫ — плоские цвета, низкая гладкость: чистый стилизованный low-poly
        // =====================================================================

        static void CreateMaterials()
        {
            mRock = Mat("Z3_Rock", new Color(0.46f, 0.38f, 0.40f));
            mRockDark = Mat("Z3_RockDark", new Color(0.30f, 0.25f, 0.29f));
            mCeilA = Mat("Z3_CeilingA", new Color(0.42f, 0.40f, 0.52f));
            mCeilB = Mat("Z3_CeilingB", new Color(0.34f, 0.32f, 0.44f));
            mGround = Mat("Z3_Ground", new Color(0.50f, 0.30f, 0.20f));
            mPath = Mat("Z3_PathStone", new Color(0.58f, 0.52f, 0.50f));
            mWood = Mat("Z3_Wood", new Color(0.52f, 0.33f, 0.20f));
            mWoodDark = Mat("Z3_WoodDark", new Color(0.30f, 0.19f, 0.12f));
            mThatch = Mat("Z3_Thatch", new Color(0.78f, 0.58f, 0.32f));
            mPlaster = Mat("Z3_Plaster", new Color(0.66f, 0.52f, 0.40f));
            mStone = Mat("Z3_CastleStone", new Color(0.62f, 0.52f, 0.44f));
            mBrick = Mat("Z3_Brick", new Color(0.62f, 0.33f, 0.22f));
            mRoofRed = Mat("Z3_RoofRed", new Color(0.48f, 0.24f, 0.18f));
            mIron = Mat("Z3_Iron", new Color(0.22f, 0.22f, 0.25f));
            mPumpkin = Mat("Z3_Pumpkin", new Color(0.95f, 0.45f, 0.10f));
            mLeaf = Mat("Z3_Leaf", new Color(0.40f, 0.62f, 0.28f));
            mLeafDark = Mat("Z3_LeafDark", new Color(0.24f, 0.42f, 0.22f));
            mBanner = Mat("Z3_Banner", new Color(0.62f, 0.12f, 0.10f));
            mBone = Mat("Z3_Bone", new Color(0.86f, 0.82f, 0.70f));
            mSkinIllusion = Mat("Z3_OgreSkinIllusion", new Color(0.34f, 0.20f, 0.20f));
            mSkinTruth = Mat("Z3_OgreSkinTruth", new Color(0.46f, 0.58f, 0.34f));
            mApron = Mat("Z3_Apron", new Color(0.36f, 0.24f, 0.16f));
            mCloth1 = Mat("Z3_Cloth1", new Color(0.80f, 0.74f, 0.58f));
            mCloth2 = Mat("Z3_Cloth2", new Color(0.36f, 0.50f, 0.66f));
            mFlower = Mat("Z3_Flower", new Color(0.92f, 0.44f, 0.56f));
            mSkin = Mat("Z3_HandSkin", new Color(0.86f, 0.62f, 0.44f));
            mLeather = Mat("Z3_Leather", new Color(0.40f, 0.26f, 0.16f));
            mMarble = Mat("Z3_Marble", new Color(0.95f, 0.92f, 0.84f));
            mWater = Mat("Z3_WellWater", new Color(0.08f, 0.12f, 0.16f));

            mSteel = Mat("Z3_Steel", new Color(0.82f, 0.84f, 0.88f));
            if (mSteel.HasProperty("_Smoothness")) mSteel.SetFloat("_Smoothness", 0.75f);
            if (mSteel.HasProperty("_Metallic")) mSteel.SetFloat("_Metallic", 0.6f);

            mWindow = EmissiveMat("Z3_WindowGlow", new Color(1f, 0.72f, 0.35f), 3.5f);
            mForgeGlow = EmissiveMat("Z3_ForgeGlow", new Color(1f, 0.42f, 0.08f), 7f);
            mFire = EmissiveMat("Z3_LanternFlame", new Color(1f, 0.62f, 0.25f), 5f);
            mEyeRed = EmissiveMat("Z3_EyeRed", new Color(1f, 0.08f, 0.04f), 6f);
            mGold = EmissiveMat("Z3_Gold", new Color(1f, 0.78f, 0.30f), 0.6f);
            mPortal = EmissiveMat("Z3_StairPortal", new Color(1f, 0.90f, 0.60f), 5f);

            mSpark = ParticleMat("FX_Z3_Sparks", new Color(1f, 0.62f, 0.22f, 0.95f), additive: true);
            mDust = ParticleMat("FX_Z3_Dust", new Color(1f, 0.86f, 0.60f, 0.65f), additive: true);
            mBeam = BeamMaterial("FX_Z3_GodRay");
        }

        static Material BeamMaterial(string name)
        {
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", null);
            m.SetColor("_BaseColor", new Color(1f, 0.25f, 0.12f, 0.10f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }

        // =====================================================================
        // ПЕЩЕРА
        // =====================================================================

        static Vector3 ParamDir(float theta, float phi) =>
            new Vector3(Mathf.Cos(phi) * Mathf.Cos(theta), Mathf.Sin(phi), Mathf.Cos(phi) * Mathf.Sin(theta));

        static float ShellNoise(float theta, float phi)
        {
            float n = Mathf.PerlinNoise(theta * 2.2f + 11f, phi * 3.1f + 7f) - 0.5f;
            n += (Mathf.PerlinNoise(theta * 6f + 3f, phi * 7f + 19f) - 0.5f) * 0.45f;
            return n;
        }

        static Vector3 ShellPoint(float theta, float phi, float jitter)
        {
            float r = 1f + ShellNoise(theta, phi) * 0.16f + jitter;
            var d = ParamDir(theta, phi);
            return CaveCenter + new Vector3(d.x * Rx, d.y * Ry, d.z * Rz) * r;
        }

        static bool InMouth(float theta, float phi)
        {
            var d = ParamDir(theta, phi);
            float edge = MouthCos + (Mathf.PerlinNoise(theta * 9f, phi * 9f) - 0.5f) * 0.03f;
            return Vector3.Dot(d, MouthDirParam) > edge;
        }

        static void BuildCaveShell(Transform parent)
        {
            const int T = 56, P = 16;
            float phiMin = -0.14f, phiMax = Mathf.PI * 0.5f;
            var pts = new Vector3[T + 1, P + 1];
            var jr = new System.Random(77);
            for (int i = 0; i <= T; i++)
                for (int j = 0; j <= P; j++)
                {
                    int ii = i % T; // замыкание по кругу
                    float theta = ii / (float)T * Mathf.PI * 2f;
                    float phi = Mathf.Lerp(phiMin, phiMax, j / (float)P);
                    float jitter = j == P ? 0f : ((float)jr.NextDouble() - 0.5f) * 0.05f;
                    pts[i, j] = i == T ? pts[0, j] : ShellPoint(theta, phi, jitter);
                }

            var b = new LP.FlatBuilder(2);
            var inner = CaveCenter + Vector3.up * 8f;
            for (int i = 0; i < T; i++)
                for (int j = 0; j < P; j++)
                {
                    float theta = (i + 0.5f) / T * Mathf.PI * 2f;
                    float phi = Mathf.Lerp(phiMin, phiMax, (j + 0.5f) / P);
                    if (InMouth(theta, phi)) continue;
                    int sub = (i * 7 + j * 3) % 5 == 0 ? 1 : 0;
                    b.TriFacing(pts[i, j], pts[i + 1, j], pts[i + 1, j + 1], inner, sub);
                    b.TriFacing(pts[i, j], pts[i + 1, j + 1], pts[i, j + 1], inner, (sub + (j % 3 == 0 ? 1 : 0)) % 2);
                }

            var mesh = LP.Save(b.ToMesh("Z3_CaveShell"), "Z3_CaveShell");
            var go = new GameObject("CaveShell");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = new[] { mCeilA, mCeilB };
            r.shadowCastingMode = ShadowCastingMode.TwoSided;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static float FloorHeight(float x, float z)
        {
            // Нормированное расстояние до стены пещеры (1 — у стены)
            float ex = x / (Rx * 0.92f), ez = (z - CaveCenter.z) / (Rz * 0.92f);
            float d = Mathf.Sqrt(ex * ex + ez * ez);
            float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 1.05f, d)) * 9f;
            float bumps = (Mathf.PerlinNoise(x * 0.08f + 5f, z * 0.08f + 9f) - 0.5f) * 0.35f;
            return rim + bumps;
        }

        static void BuildFloor(Transform parent)
        {
            const float cell = 4f;
            int nx = Mathf.CeilToInt(Rx * 2.2f / cell), nz = Mathf.CeilToInt(Rz * 2.2f / cell);
            float x0 = -Rx * 1.1f, z0 = CaveCenter.z - Rz * 1.1f;
            var h = new Vector3[nx + 1, nz + 1];
            var jr = new System.Random(5);
            for (int i = 0; i <= nx; i++)
                for (int j = 0; j <= nz; j++)
                {
                    float x = x0 + i * cell + ((float)jr.NextDouble() - 0.5f) * cell * 0.35f;
                    float z = z0 + j * cell + ((float)jr.NextDouble() - 0.5f) * cell * 0.35f;
                    h[i, j] = new Vector3(x, FloorHeight(x, z), z);
                }
            var b = new LP.FlatBuilder(1);
            for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    var a = h[i, j]; var c = h[i + 1, j + 1];
                    b.TriFacing(a, h[i + 1, j], c, a + Vector3.up * 10f);
                    b.TriFacing(a, c, h[i, j + 1], a + Vector3.up * 10f);
                }
            var mesh = LP.Save(b.ToMesh("Z3_Floor"), "Z3_Floor");
            var go = new GameObject("CaveFloor");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mGround;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        static void BuildStalactites(Transform parent)
        {
            var root = new GameObject("Stalactites").transform;
            root.SetParent(parent, false);
            var cone = LP.Cone(6);
            int placed = 0, guard = 0;
            while (placed < 90 && guard++ < 2000)
            {
                float theta = (float)rng.NextDouble() * Mathf.PI * 2f;
                float phi = Mathf.Lerp(0.45f, 1.45f, (float)rng.NextDouble());
                var d = ParamDir(theta, phi);
                if (Vector3.Dot(d, MouthDirParam) > MouthCos - 0.06f && phi < 1.3f) continue; // у кромки пролома — реже
                var p = ShellPoint(theta, phi, -0.03f);
                float len = Mathf.Lerp(3f, 13f, (float)rng.NextDouble() * (float)rng.NextDouble() + 0.15f);
                float rad = Mathf.Lerp(0.8f, 2.6f, (float)rng.NextDouble());
                var mat = rng.NextDouble() < 0.35 ? mCeilB : mCeilA;
                CreateMeshObj(root, "Stalactite", cone, p + Vector3.up * 1.2f, new Vector3(rad * 2f, len, rad * 2f), mat, false,
                    rot: Quaternion.Euler(180f + (float)(rng.NextDouble() * 8 - 4), (float)rng.NextDouble() * 360f, (float)(rng.NextDouble() * 8 - 4)));
                placed++;
            }
            // Кромка пролома: зубцы
            for (int k = 0; k < 18; k++)
            {
                float a = k / 18f * Mathf.PI * 2f;
                var tangent = Vector3.Cross(MouthDirParam, Vector3.up).normalized;
                var bit = Vector3.Cross(MouthDirParam, tangent).normalized;
                var dir = (MouthDirParam * MouthCos + (tangent * Mathf.Cos(a) + bit * Mathf.Sin(a)) * Mathf.Sqrt(1f - MouthCos * MouthCos)).normalized;
                var p = CaveCenter + Vector3.Scale(dir, new Vector3(Rx, Ry, Rz)) * 0.99f;
                float len = Mathf.Lerp(3f, 8f, (float)rng.NextDouble());
                CreateMeshObj(root, "MouthFang", cone, p + Vector3.up * 0.8f, new Vector3(2.2f, len, 2.2f), mCeilB, false,
                    rot: Quaternion.Euler(180f, (float)rng.NextDouble() * 360f, 0f));
            }
        }

        static void BuildWallRocks(Transform parent)
        {
            var root = new GameObject("WallRocks").transform;
            root.SetParent(parent, false);
            var cone = LP.Cone(5);
            for (int i = 0; i < 70; i++)
            {
                float a = i / 70f * Mathf.PI * 2f + (float)rng.NextDouble() * 0.05f;
                float k = Mathf.Lerp(0.78f, 0.9f, (float)rng.NextDouble());
                var p = new Vector3(Mathf.Cos(a) * Rx * k, 0f, CaveCenter.z + Mathf.Sin(a) * Rz * k);
                p.y = FloorHeight(p.x, p.z) - 0.3f;
                if (Mathf.Abs(p.x) < 6f && p.z < -50f) continue; // проход у входа
                if (i % 3 == 0)
                    CreateMeshObj(root, "Stalagmite", cone, p, new Vector3(2.4f, Mathf.Lerp(3f, 9f, (float)rng.NextDouble()), 2.4f), mRock, true,
                        rot: Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                else
                    BuildRockCluster(root, "WallRock", p, rng.NextDouble() < 0.5 ? mRock : mRockDark, rng, 3, Mathf.Lerp(2.2f, 4.5f, (float)rng.NextDouble()));
            }
        }

        static void BuildEntrance(Transform parent, List<Light> torches)
        {
            var e = new GameObject("Entrance_FromElvenGate").transform;
            e.SetParent(parent, false);
            BuildStoneArch(e, "EntranceArch", new Vector3(0f, 0f, -52f), 7f, 6f, 1.6f, mStone, mRockDark, 0f);
            // Стена за спиной, чтобы не уйти назад
            Prim(PrimitiveType.Cube, e, "BackBlock", new Vector3(0f, 4f, -56f), new Vector3(14f, 8f, 2f), mRockDark, true);
            for (int s = -1; s <= 1; s += 2)
            {
                BuildRockCluster(e, "EntranceRocks", new Vector3(s * 7f, 0f, -53f), mRockDark, rng, 4, 3.2f);
                torches.Add(BuildLanternPost(e, "EntranceLantern", new Vector3(s * 4.2f, 0f, -49f)));
            }
        }

        static Renderer BuildBeam(Transform parent, string name, Vector3 from, Vector3 to, float topW, float bottomW)
        {
            var mesh = LP.Save(LP.LightBeam(5, topW, bottomW), $"Z3_{name}");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = to;
            go.transform.rotation = Quaternion.FromToRotation(Vector3.up, (from - to).normalized);
            go.transform.localScale = new Vector3(1f, Vector3.Distance(from, to), 1f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mBeam;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // =====================================================================
        // ДЕРЕВНЯ
        // =====================================================================

        static readonly Vector3[] MainPath =
        {
            new Vector3(0f, 0f, -50f), new Vector3(0f, 0f, -36f), new Vector3(0.6f, 0f, -24f), new Vector3(0.4f, 0f, -14f),
            new Vector3(-1.5f, 0f, -4f), new Vector3(-8f, 0f, 2f), new Vector3(-14f, 0f, 5f), new Vector3(-20f, 0f, 6.5f)
        };

        static void BuildPath(Transform parent)
        {
            var root = new GameObject("CobblePath").transform;
            root.SetParent(parent, false);
            StonesAlong(root, MainPath, 4.2f);
            StonesAlong(root, new[] { new Vector3(0.6f, 0f, -14f), new Vector3(7f, 0f, -11f), new Vector3(8.5f, 0f, -8.5f) }, 2.6f);   // к костру
            StonesAlong(root, new[] { new Vector3(0.5f, 0f, -30f), new Vector3(6.5f, 0f, -32f) }, 2.4f); // к кузнице
            StonesAlong(root, new[] { new Vector3(-1.4f, 0f, -5f), new Vector3(12f, 0f, 4f), new Vector3(18f, 0f, 10f) }, 2.4f);
        }

        static void StonesAlong(Transform root, Vector3[] pts, float width)
        {
            for (int s = 0; s < pts.Length - 1; s++)
            {
                var a = pts[s]; var b = pts[s + 1];
                float len = Vector3.Distance(a, b);
                var dir = (b - a).normalized;
                var side = Vector3.Cross(Vector3.up, dir);
                for (float t = 0f; t < len; t += 0.95f)
                {
                    int across = Mathf.Max(2, Mathf.RoundToInt(width / 1.05f));
                    for (int c = 0; c < across; c++)
                    {
                        if (rng.NextDouble() < 0.12) continue; // проплешины
                        float off = (c / (float)(across - 1) - 0.5f) * width + (float)(rng.NextDouble() - 0.5) * 0.35f;
                        var p = a + dir * (t + (float)(rng.NextDouble() - 0.5) * 0.3f) + side * off;
                        p.y = FloorHeight(p.x, p.z) + 0.03f;
                        float sx = Mathf.Lerp(0.55f, 0.95f, (float)rng.NextDouble());
                        float sz = Mathf.Lerp(0.5f, 0.85f, (float)rng.NextDouble());
                        CreateMeshObj(root, "Cobble", GetOrCreateRock(rng.Next(0, 4)), p, new Vector3(sx * 1.7f, 0.12f, sz * 1.7f),
                            rng.NextDouble() < 0.3 ? mRock : mPath, false, rot: Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                    }
                }
            }
        }

        static Vector3 OnGround(Vector3 p) => new Vector3(p.x, FloorHeight(p.x, p.z), p.z);

        static void BuildRoundHut(Transform parent, string name, Vector3 pos, float yaw, float radius, bool chimney)
        {
            var h = new GameObject(name).transform;
            h.SetParent(parent, false);
            h.position = OnGround(pos) - Vector3.up * 0.1f;
            h.rotation = Quaternion.Euler(0f, yaw, 0f);
            var cyl = LP.Cylinder(10);
            var cone = LP.Cone(10);
            float wallH = 2.9f;

            CreateMeshObj(h, "StoneBase", cyl, Vector3.zero, new Vector3(radius * 2.15f, 0.5f, radius * 2.15f), mRock, true, local: true);
            CreateMeshObj(h, "Walls", cyl, new Vector3(0f, 0.4f, 0f), new Vector3(radius * 2f, wallH, radius * 2f), rng.NextDouble() < 0.5 ? mPlaster : mWood, true, local: true);
            // Деревянные стойки по кругу
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f + 0.3f;
                Prim(PrimitiveType.Cube, h, "Beam", new Vector3(Mathf.Cos(a) * radius * 1.0f, 0.4f + wallH * 0.5f, Mathf.Sin(a) * radius * 1.0f),
                    new Vector3(0.22f, wallH, 0.22f), mWoodDark, false, local: true, rot: Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f));
            }
            float lean = (float)(rng.NextDouble() * 6 - 3);
            CreateMeshObj(h, "ThatchRoof", cone, new Vector3(0f, 0.4f + wallH - 0.25f, 0f), new Vector3(radius * 2.75f, radius * 1.15f, radius * 2.75f), mThatch, false, local: true,
                rot: Quaternion.Euler(lean, (float)rng.NextDouble() * 36f, lean * 0.5f));
            CreateMeshObj(h, "RoofRing", cyl, new Vector3(0f, 0.4f + wallH - 0.3f, 0f), new Vector3(radius * 2.78f, 0.12f, radius * 2.78f), mWoodDark, false, local: true);
            CreateMeshObj(h, "RoofTip", cone, new Vector3(0f, 0.4f + wallH - 0.25f + radius * 1.1f, 0f), new Vector3(0.5f, 0.6f, 0.5f), mWoodDark, false, local: true);

            // Дверь и окна
            Prim(PrimitiveType.Cube, h, "Door", new Vector3(0f, 1.4f, radius * 0.98f), new Vector3(1.3f, 2.1f, 0.22f), mWoodDark, false, local: true);
            Prim(PrimitiveType.Cube, h, "DoorFrame", new Vector3(0f, 2.55f, radius * 1.02f), new Vector3(1.6f, 0.22f, 0.25f), mWood, false, local: true);
            for (int s = -1; s <= 1; s += 2)
            {
                float a = Mathf.PI * 0.5f + s * 0.95f;
                var wp = new Vector3(Mathf.Cos(a) * radius * 0.99f, 1.9f, Mathf.Sin(a) * radius * 0.99f);
                Prim(PrimitiveType.Cube, h, "Window", wp, new Vector3(0.55f, 0.6f, 0.12f), mWindow, false, local: true, rot: Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f));
            }
            if (chimney)
            {
                Prim(PrimitiveType.Cube, h, "Chimney", new Vector3(radius * 0.45f, 0.4f + wallH + radius * 0.65f, -radius * 0.3f), new Vector3(0.7f, radius * 1.3f, 0.7f), mRockDark, false, local: true);
            }
            // Тёплый свет из окон
            var l = new GameObject("WindowLight").AddComponent<Light>();
            l.transform.SetParent(h, false);
            l.transform.localPosition = new Vector3(0f, 1.8f, radius + 0.8f);
            l.type = LightType.Point;
            l.range = 5f;
            l.intensity = 1.2f;
            l.color = new Color(1f, 0.68f, 0.35f);
        }

        static void BuildSquareHouse(Transform parent, string name, Vector3 pos, float yaw)
        {
            var h = new GameObject(name).transform;
            h.SetParent(parent, false);
            h.position = OnGround(pos) - Vector3.up * 0.1f;
            h.rotation = Quaternion.Euler(0f, yaw, 0f);
            Prim(PrimitiveType.Cube, h, "Base", new Vector3(0f, 0.25f, 0f), new Vector3(7.4f, 0.5f, 6.4f), mRock, true, local: true);
            Prim(PrimitiveType.Cube, h, "Walls", new Vector3(0f, 2.0f, 0f), new Vector3(7f, 3.2f, 6f), mPlaster, true, local: true);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Prim(PrimitiveType.Cube, h, "Corner", new Vector3(sx * 3.4f, 2.0f, sz * 2.9f), new Vector3(0.35f, 3.3f, 0.35f), mWoodDark, false, local: true);
            Prim(PrimitiveType.Cube, h, "TopBeam", new Vector3(0f, 3.55f, 0f), new Vector3(7.2f, 0.3f, 6.2f), mWoodDark, false, local: true);
            // Четырёхскатная соломенная крыша (пирамида)
            CreateMeshObj(h, "ThatchRoof", LP.Cone(4), new Vector3(0f, 3.6f, 0f), new Vector3(7.6f * 1.414f, 3.6f, 6.6f * 1.414f), mThatch, false, local: true, rot: Quaternion.Euler(0f, 45f, 0f));
            Prim(PrimitiveType.Cube, h, "Door", new Vector3(0f, 1.5f, 3.02f), new Vector3(1.4f, 2.2f, 0.2f), mWoodDark, false, local: true);
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Cube, h, "Window", new Vector3(s * 2.1f, 2.1f, 3.02f), new Vector3(0.8f, 0.7f, 0.12f), mWindow, false, local: true);
        }

        static void BuildGarden(Transform parent, Vector3 pos, float w, float d)
        {
            var g = new GameObject("PumpkinGarden").transform;
            g.SetParent(parent, false);
            g.position = OnGround(pos);
            var ico = LP.Icosphere(1, 3, 0.08f);
            // Грядки
            int rows = Mathf.Max(2, Mathf.RoundToInt(d / 2.2f));
            for (int r = 0; r < rows; r++)
            {
                float z = (r / (float)(rows - 1) - 0.5f) * (d - 2f);
                Prim(PrimitiveType.Cube, g, "Bed", new Vector3(0f, 0.1f, z), new Vector3(w - 1.2f, 0.22f, 1.3f), mWoodDark, false, local: true);
                for (float x = -w * 0.5f + 1.2f; x < w * 0.5f - 1f; x += 1.1f)
                {
                    bool pumpkin = rng.NextDouble() < 0.45;
                    var p = new Vector3(x + (float)(rng.NextDouble() - 0.5) * 0.3f, 0.3f, z + (float)(rng.NextDouble() - 0.5) * 0.4f);
                    if (pumpkin)
                    {
                        float s = Mathf.Lerp(0.6f, 1.05f, (float)rng.NextDouble());
                        CreateMeshObj(g, "Pumpkin", ico, p + Vector3.up * 0.12f, new Vector3(s, s * 0.72f, s), mPumpkin, false, local: true,
                            rot: Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                        Prim(PrimitiveType.Cube, g, "Stem", p + Vector3.up * (0.12f + s * 0.38f), new Vector3(0.07f, 0.16f, 0.07f), mLeafDark, false, local: true);
                    }
                    else
                    {
                        float s = Mathf.Lerp(0.45f, 0.7f, (float)rng.NextDouble());
                        CreateMeshObj(g, "Cabbage", ico, p, new Vector3(s, s * 0.8f, s), rng.NextDouble() < 0.5 ? mLeaf : mLeafDark, false, local: true);
                    }
                }
            }
            // Забор
            for (int side = 0; side < 4; side++)
            {
                bool alongX = side < 2;
                float len = alongX ? w : d;
                float fixedC = (side % 2 == 0 ? -0.5f : 0.5f) * (alongX ? d : w);
                int posts = Mathf.CeilToInt(len / 1.6f);
                for (int i = 0; i <= posts; i++)
                {
                    float c = (i / (float)posts - 0.5f) * len;
                    var p = alongX ? new Vector3(c, 0.55f, fixedC) : new Vector3(fixedC, 0.55f, c);
                    Prim(PrimitiveType.Cube, g, "FencePost", p, new Vector3(0.16f, 1.1f + (float)rng.NextDouble() * 0.15f, 0.16f), mWoodDark, false, local: true,
                        rot: Quaternion.Euler((float)(rng.NextDouble() * 6 - 3), 0f, (float)(rng.NextDouble() * 6 - 3)));
                }
                for (int rail = 0; rail < 2; rail++)
                {
                    var p = alongX ? new Vector3(0f, 0.45f + rail * 0.4f, fixedC) : new Vector3(fixedC, 0.45f + rail * 0.4f, 0f);
                    var s = alongX ? new Vector3(len, 0.1f, 0.08f) : new Vector3(0.08f, 0.1f, len);
                    Prim(PrimitiveType.Cube, g, "FenceRail", p, s, mWood, rail == 0, local: true);
                }
            }
        }

        static void BuildWell(Transform parent, Vector3 pos)
        {
            var w = new GameObject("Well").transform;
            w.SetParent(parent, false);
            w.position = OnGround(pos);
            var cyl = LP.Cylinder(10);
            CreateMeshObj(w, "Ring", cyl, Vector3.zero, new Vector3(2.7f, 1.0f, 2.7f), mPath, true, local: true);
            CreateMeshObj(w, "RingTop", cyl, new Vector3(0f, 1.0f, 0f), new Vector3(2.9f, 0.18f, 2.9f), mRock, false, local: true);
            CreateMeshObj(w, "Water", cyl, new Vector3(0f, 0.8f, 0f), new Vector3(2.2f, 0.05f, 2.2f), mWater, false, local: true);
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Cube, w, "Post", new Vector3(s * 1.25f, 1.9f, 0f), new Vector3(0.22f, 2.2f, 0.22f), mWoodDark, false, local: true);
            Prim(PrimitiveType.Cube, w, "RoofL", new Vector3(0f, 3.25f, -0.7f), new Vector3(3.3f, 0.12f, 1.8f), mWood, false, local: true, rot: Quaternion.Euler(-38f, 0f, 0f));
            Prim(PrimitiveType.Cube, w, "RoofR", new Vector3(0f, 3.25f, 0.7f), new Vector3(3.3f, 0.12f, 1.8f), mWood, false, local: true, rot: Quaternion.Euler(38f, 0f, 0f));
            CreateMeshObj(w, "Crank", cyl, new Vector3(-1.25f, 2.6f, 0f), new Vector3(0.18f, 2.5f, 0.18f), mWoodDark, false, local: true, rot: Quaternion.Euler(0f, 0f, -90f));
            CreateMeshObj(w, "Bucket", cyl, new Vector3(0f, 1.9f, 0f), new Vector3(0.45f, 0.4f, 0.45f), mWood, false, local: true);
        }

        static void BuildLogBench(Transform parent, Vector3 pos, float yaw)
        {
            var cyl = LP.Cylinder(7);
            CreateMeshObj(parent, "LogBench", cyl, OnGround(pos) + Vector3.up * 0.25f, new Vector3(0.5f, 2.2f, 0.5f), mWood, true,
                rot: Quaternion.Euler(0f, yaw, 90f) * Quaternion.identity);
        }

        static Light BuildLanternPost(Transform parent, string name, Vector3 pos)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = OnGround(pos);
            Prim(PrimitiveType.Cube, root, "Post", new Vector3(0f, 1.6f, 0f), new Vector3(0.18f, 3.2f, 0.18f), mWoodDark, true, local: true);
            Prim(PrimitiveType.Cube, root, "Arm", new Vector3(0.38f, 3.05f, 0f), new Vector3(0.85f, 0.1f, 0.1f), mWoodDark, false, local: true);
            Prim(PrimitiveType.Cube, root, "LanternTop", new Vector3(0.7f, 2.88f, 0f), new Vector3(0.36f, 0.08f, 0.36f), mIron, false, local: true);
            Prim(PrimitiveType.Cube, root, "LanternGlass", new Vector3(0.7f, 2.62f, 0f), new Vector3(0.26f, 0.38f, 0.26f), mFire, false, local: true);
            Prim(PrimitiveType.Cube, root, "LanternBottom", new Vector3(0.7f, 2.39f, 0f), new Vector3(0.32f, 0.07f, 0.32f), mIron, false, local: true);
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(0.7f, 2.55f, 0f);
            l.type = LightType.Point;
            l.range = 8f;
            l.intensity = 2.2f;
            l.color = new Color(1f, 0.62f, 0.30f);
            var f = l.gameObject.AddComponent<TorchFlicker>();
            SetFloat(f, "baseIntensity", 2.2f);
            SetFloat(f, "flickerAmount", 0.25f);
            return l;
        }

        static void BuildSmithy(Transform parent, Vector3 pos, List<Light> torches)
        {
            var s = new GameObject("Smithy").transform;
            s.SetParent(parent, false);
            s.position = OnGround(pos);
            s.rotation = Quaternion.Euler(0f, -90f, 0f); // открытая сторона смотрит на дорогу
            var cyl = LP.Cylinder(10);

            Prim(PrimitiveType.Cube, s, "Floor", new Vector3(0f, 0.1f, 0f), new Vector3(9f, 0.2f, 7f), mPath, true, local: true);
            // Каркас и навес
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Prim(PrimitiveType.Cube, s, "Post", new Vector3(sx * 4f, 2.3f, sz * 3.1f), new Vector3(0.38f, 4.6f, 0.38f), mWoodDark, true, local: true);
            Prim(PrimitiveType.Cube, s, "BeamFront", new Vector3(0f, 4.5f, 3.1f), new Vector3(8.6f, 0.4f, 0.4f), mWoodDark, false, local: true);
            Prim(PrimitiveType.Cube, s, "BeamBack", new Vector3(0f, 4.5f, -3.1f), new Vector3(8.6f, 0.4f, 0.4f), mWoodDark, false, local: true);
            for (int sx = -1; sx <= 1; sx += 2)
                Prim(PrimitiveType.Cube, s, "BeamSide", new Vector3(sx * 4f, 4.5f, 0f), new Vector3(0.4f, 0.4f, 6.6f), mWoodDark, false, local: true);
            for (int i = -1; i <= 1; i += 2)
                Prim(PrimitiveType.Cube, s, "Brace", new Vector3(i * 3.3f, 3.9f, 3.1f), new Vector3(1.5f, 0.2f, 0.2f), mWoodDark, false, local: true, rot: Quaternion.Euler(0f, 0f, i * 45f));
            Prim(PrimitiveType.Cube, s, "Roof", new Vector3(0f, 5.05f, 0f), new Vector3(9.6f, 0.25f, 7.8f), mWood, false, local: true, rot: Quaternion.Euler(10f, 0f, 0f));
            Prim(PrimitiveType.Cube, s, "RoofEdge", new Vector3(0f, 4.4f, 3.85f), new Vector3(9.6f, 0.3f, 0.3f), mWoodDark, false, local: true);

            // Кирпичный горн с аркой
            var forge = new GameObject("Forge").transform;
            forge.SetParent(s, false);
            forge.localPosition = new Vector3(-2.2f, 0f, -1.6f);
            Prim(PrimitiveType.Cube, forge, "Body", new Vector3(0f, 1.3f, 0f), new Vector3(3f, 2.6f, 2.6f), mBrick, true, local: true);
            Prim(PrimitiveType.Cube, forge, "Ledge", new Vector3(0f, 0.95f, 1.45f), new Vector3(3.2f, 0.25f, 0.5f), mRock, false, local: true);
            Prim(PrimitiveType.Cube, forge, "ArchGlow", new Vector3(0f, 1.6f, 1.25f), new Vector3(1.5f, 1.1f, 0.15f), mForgeGlow, false, local: true);
            CreateMeshObj(forge, "ArchTop", cyl, new Vector3(0f, 2.15f, 1.25f), new Vector3(1.5f, 0.16f, 1.5f), mForgeGlow, false, local: true, rot: Quaternion.Euler(90f, 0f, 0f));
            Prim(PrimitiveType.Cube, forge, "ArchFrameL", new Vector3(-0.95f, 1.6f, 1.32f), new Vector3(0.4f, 1.6f, 0.2f), mBrick, false, local: true);
            Prim(PrimitiveType.Cube, forge, "ArchFrameR", new Vector3(0.95f, 1.6f, 1.32f), new Vector3(0.4f, 1.6f, 0.2f), mBrick, false, local: true);
            Prim(PrimitiveType.Cube, forge, "Hood", new Vector3(0f, 2.9f, 0.2f), new Vector3(2.6f, 0.7f, 2.2f), mBrick, false, local: true);
            Prim(PrimitiveType.Cube, forge, "Chimney", new Vector3(0f, 4.9f, -0.2f), new Vector3(1.3f, 3.6f, 1.3f), mBrick, false, local: true);
            AddFireParticles(forge, new Vector3(0f, 1.5f, 1.2f), mSpark, 0.8f, 30f);
            var fl = new GameObject("ForgeLight").AddComponent<Light>();
            fl.transform.SetParent(forge, false);
            fl.transform.localPosition = new Vector3(0f, 1.7f, 2.2f);
            fl.type = LightType.Point;
            fl.range = 13f;
            fl.intensity = 5f;
            fl.color = new Color(1f, 0.48f, 0.16f);
            fl.shadows = LightShadows.Soft;
            var flick = fl.gameObject.AddComponent<TorchFlicker>();
            SetFloat(flick, "baseIntensity", 5f);
            torches.Add(fl);
            BuildAmbientParticles(s, "ForgeEmbers", s.TransformPoint(new Vector3(-2.2f, 3f, 0f)), new Vector3(3f, 3f, 3f), mSpark,
                new Color(1f, 0.6f, 0.2f, 1f), new Color(1f, 0.35f, 0.1f, 1f), 10f, 0.03f, 0.07f, -0.05f, 0.4f);

            // Наковальня на пне
            CreateMeshObj(s, "Stump", cyl, new Vector3(1.4f, 0.2f, 0.6f), new Vector3(1.0f, 0.75f, 1.0f), mWood, true, local: true);
            Prim(PrimitiveType.Cube, s, "AnvilBody", new Vector3(1.4f, 1.1f, 0.6f), new Vector3(0.5f, 0.3f, 0.45f), mIron, false, local: true);
            Prim(PrimitiveType.Cube, s, "AnvilTop", new Vector3(1.4f, 1.33f, 0.6f), new Vector3(1.2f, 0.22f, 0.5f), mIron, false, local: true);
            CreateMeshObj(s, "AnvilHorn", LP.Cone(5), new Vector3(2.0f, 1.33f, 0.6f), new Vector3(0.3f, 0.5f, 0.3f), mIron, false, local: true, rot: Quaternion.Euler(0f, 0f, -90f));

            // Бочки и стойка с инструментами
            Vector3[] barrels = { new Vector3(3.2f, 0f, -2.3f), new Vector3(2.2f, 0f, -2.6f), new Vector3(3.3f, 0f, -1.2f) };
            foreach (var b in barrels) BuildLowBarrel(s, b);
            Prim(PrimitiveType.Cube, s, "ToolRack", new Vector3(0.8f, 2.1f, -2.9f), new Vector3(2.4f, 1.4f, 0.12f), mWoodDark, false, local: true);
            for (int i = 0; i < 4; i++)
            {
                Prim(PrimitiveType.Cube, s, "ToolHandle", new Vector3(-0.1f + i * 0.6f, 1.95f, -2.8f), new Vector3(0.07f, 0.9f, 0.07f), mWood, false, local: true);
                Prim(PrimitiveType.Cube, s, "ToolHead", new Vector3(-0.1f + i * 0.6f, 2.45f, -2.8f), new Vector3(0.28f, 0.14f, 0.12f), mIron, false, local: true);
            }
        }

        static void BuildLowBarrel(Transform parent, Vector3 localPos)
        {
            var cyl = LP.Cylinder(10);
            CreateMeshObj(parent, "Barrel", cyl, localPos, new Vector3(0.95f, 1.15f, 0.95f), mWood, true, local: true);
            for (int i = 0; i < 2; i++)
                CreateMeshObj(parent, "Hoop", cyl, localPos + Vector3.up * (0.22f + i * 0.62f), new Vector3(1.0f, 0.08f, 1.0f), mIron, false, local: true);
        }

        /// <summary>Детали, которые меняются Оком: кости и шипы (иллюзия) ↔ бельё, игрушки, цветы (правда).</summary>
        static void BuildVillageDressing(Transform parent)
        {
            var root = new GameObject("VillageDressing (Око)");
            root.transform.SetParent(parent, false);
            var vis = root.AddComponent<IllusionVisual>();

            var illusion = new GameObject("Illusion_BonesAndSpikes").transform;
            illusion.SetParent(root.transform, false);
            var cone = LP.Cone(6);
            var ico = LP.Icosphere(1, 9, 0.1f);
            Vector3[] totems = { new Vector3(-3.5f, 0f, -11f), new Vector3(6f, 0f, -14f), new Vector3(-10f, 0f, 0f), new Vector3(12f, 0f, 8f), new Vector3(-4f, 0f, -27f), new Vector3(3f, 0f, -38f) };
            foreach (var t in totems)
            {
                var p = OnGround(t);
                Prim(PrimitiveType.Cube, illusion, "SkullPole", p + Vector3.up * 1.4f, new Vector3(0.14f, 2.8f, 0.14f), mWoodDark, false);
                CreateMeshObj(illusion, "Skull", ico, p + Vector3.up * 2.95f, new Vector3(0.45f, 0.4f, 0.5f), mBone, false);
                Prim(PrimitiveType.Cube, illusion, "Rag", p + new Vector3(0.25f, 2.3f, 0f), new Vector3(0.05f, 0.9f, 0.5f), mBanner, false);
                for (int k = 0; k < 4; k++)
                {
                    float a = k / 4f * Mathf.PI * 2f;
                    CreateMeshObj(illusion, "BoneSpike", cone, p + new Vector3(Mathf.Cos(a) * 1.2f, 0f, Mathf.Sin(a) * 1.2f), new Vector3(0.35f, 1.4f, 0.35f), mBone, false,
                        rot: Quaternion.Euler(Mathf.Sin(a) * 18f, 0f, -Mathf.Cos(a) * 18f));
                }
            }
            for (int i = 0; i < 10; i++)
            {
                var p = OnGround(new Vector3((float)(rng.NextDouble() * 40 - 20), 0f, (float)(rng.NextDouble() * 40 - 30)));
                if (Mathf.Abs(p.x) < 3f) continue;
                CreateMeshObj(illusion, "BonePile", ico, p + Vector3.up * 0.1f, new Vector3(0.9f, 0.35f, 0.7f), mBone, false);
            }

            var truth = new GameObject("Truth_LifeAndHome").transform;
            truth.SetParent(root.transform, false);
            // Верёвки с бельём между хижинами
            BuildLaundry(truth, OnGround(new Vector3(-9f, 0f, -9f)), OnGround(new Vector3(-14f, 0f, -2f)));
            BuildLaundry(truth, OnGround(new Vector3(11f, 0f, 1f)), OnGround(new Vector3(16f, 0f, 9f)));
            // Деревянная лошадка, мяч, кубики
            BuildToyHorse(truth, OnGround(new Vector3(-2.8f, 0f, -8f)), 30f);
            CreateMeshObj(truth, "Ball", ico, OnGround(new Vector3(6.5f, 0f, -11f)) + Vector3.up * 0.25f, Vector3.one * 0.5f, mCloth2, false);
            for (int i = 0; i < 3; i++)
                Prim(PrimitiveType.Cube, truth, "ToyBlock", OnGround(new Vector3(-2.2f + i * 0.35f, 0f, -9.2f)) + Vector3.up * 0.12f, Vector3.one * 0.25f, i % 2 == 0 ? mPumpkin : mCloth1, false,
                    rot: Quaternion.Euler(0f, i * 25f, 0f));
            // Цветы в горшках у дверей
            Vector3[] pots = { new Vector3(-4.5f, 0f, -10.6f), new Vector3(13.2f, 0f, 1.8f), new Vector3(-15.4f, 0f, 4.8f), new Vector3(5.6f, 0f, 15f) };
            foreach (var pp in pots)
            {
                var p = OnGround(pp);
                CreateMeshObj(truth, "Pot", LP.Cylinder(8), p, new Vector3(0.6f, 0.5f, 0.6f), mBrick, false);
                for (int k = 0; k < 3; k++)
                    CreateMeshObj(truth, "Flower", ico, p + new Vector3((k - 1) * 0.15f, 0.65f + k * 0.05f, 0f), Vector3.one * 0.22f, mFlower, false);
            }
            // Стога сена
            CreateMeshObj(truth, "HayBale", LP.Cylinder(9), OnGround(new Vector3(-12f, 0f, -18f)), new Vector3(1.4f, 1.0f, 1.4f), mThatch, false);
            CreateMeshObj(truth, "HayBale", LP.Cylinder(9), OnGround(new Vector3(-13.3f, 0f, -17.2f)), new Vector3(1.2f, 0.9f, 1.2f), mThatch, false);
            truth.gameObject.SetActive(false);

            SetRef(vis, "illusionModel", illusion.gameObject);
            SetRef(vis, "truthModel", truth.gameObject);
        }

        static void BuildLaundry(Transform parent, Vector3 a, Vector3 b)
        {
            a += Vector3.up * 2.4f; b += Vector3.up * 2.4f;
            Prim(PrimitiveType.Cube, parent, "LinePostA", a - Vector3.up * 1.2f, new Vector3(0.12f, 2.6f, 0.12f), mWoodDark, false);
            Prim(PrimitiveType.Cube, parent, "LinePostB", b - Vector3.up * 1.2f, new Vector3(0.12f, 2.6f, 0.12f), mWoodDark, false);
            var dir = b - a;
            Prim(PrimitiveType.Cube, parent, "Line", (a + b) * 0.5f, new Vector3(0.03f, 0.03f, dir.magnitude), mWoodDark, false, rot: Quaternion.LookRotation(dir));
            int n = Mathf.FloorToInt(dir.magnitude / 1.1f);
            for (int i = 1; i < n; i++)
            {
                var p = Vector3.Lerp(a, b, i / (float)n);
                Prim(PrimitiveType.Cube, parent, "Cloth", p - Vector3.up * 0.42f, new Vector3(0.04f, 0.8f, 0.75f), i % 2 == 0 ? mCloth1 : mCloth2, false,
                    rot: Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 90f, (float)(rng.NextDouble() * 10 - 5)));
            }
        }

        static void BuildToyHorse(Transform parent, Vector3 pos, float yaw)
        {
            var h = new GameObject("ToyHorse").transform;
            h.SetParent(parent, false);
            h.position = pos;
            h.rotation = Quaternion.Euler(0f, yaw, 0f);
            Prim(PrimitiveType.Cube, h, "Body", new Vector3(0f, 0.45f, 0f), new Vector3(0.25f, 0.22f, 0.6f), mWood, false, local: true);
            Prim(PrimitiveType.Cube, h, "Head", new Vector3(0f, 0.68f, 0.32f), new Vector3(0.18f, 0.3f, 0.18f), mWood, false, local: true, rot: Quaternion.Euler(-25f, 0f, 0f));
            for (int sx = -1; sx <= 1; sx += 2)
                for (int sz = -1; sz <= 1; sz += 2)
                    Prim(PrimitiveType.Cube, h, "Leg", new Vector3(sx * 0.09f, 0.22f, sz * 0.22f), new Vector3(0.06f, 0.3f, 0.06f), mWoodDark, false, local: true);
            Prim(PrimitiveType.Cube, h, "Rocker", new Vector3(0f, 0.05f, 0f), new Vector3(0.3f, 0.06f, 0.85f), mWoodDark, false, local: true);
        }

        static void BuildLetter(Transform parent, Vector3 pos)
        {
            var p = OnGround(pos);
            BuildLowBarrel(parent, p);
            var go = Prim(PrimitiveType.Cube, parent, "Letter", p + new Vector3(0f, 1.2f, 0f), new Vector3(0.45f, 0.02f, 0.32f), mCloth1, true,
                rot: Quaternion.Euler(0f, 20f, 0f));
            var item = go.AddComponent<InspectItem>();
            SetString(item, "itemId", "z2_letter");
            SetString(item, "title", "Письмо");
            SetString(item, "illusionText", "Каракули на коже жертвы. Приказ о набеге.");
            SetString(item, "truthText", "«Брат, пришельцы с сиянием снова жгли южную деревню. Береги детей. Вождь просит не брать в руки оружие первыми».");
            SetString(item, "narrationKey", "z2.item_letter");
        }

        static void BuildCradle(Transform parent, Vector3 pos)
        {
            var root = new GameObject("Cradle").transform;
            root.SetParent(parent, false);
            root.position = OnGround(pos);
            root.rotation = Quaternion.Euler(0f, 35f, 0f);
            var box = Prim(PrimitiveType.Cube, root, "Basket", new Vector3(0f, 0.45f, 0f), new Vector3(1.1f, 0.45f, 0.7f), mWood, true, local: true);
            Prim(PrimitiveType.Cube, root, "Blanket", new Vector3(0f, 0.7f, 0f), new Vector3(0.95f, 0.06f, 0.58f), mCloth2, false, local: true);
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Cube, root, "Rocker", new Vector3(0f, 0.12f, s * 0.3f), new Vector3(1.3f, 0.12f, 0.08f), mWoodDark, false, local: true);
            var item = box.AddComponent<InspectItem>();
            SetString(item, "itemId", "z2_cradle");
            SetString(item, "title", "Колыбель");
            SetString(item, "illusionText", "Ловушка из костей. Внутри что-то шевелится.");
            SetString(item, "truthText", "Колыбель огрёнка. Одеяло ещё тёплое: ребёнка спрятали совсем недавно.");
            SetString(item, "narrationKey", "z2.item_cradle");
        }

        // =====================================================================
        // УСТУП И КРЕПОСТЬ
        // =====================================================================

        static void BuildLedgeAndFortress(Transform parent, List<Light> torches)
        {
            var root = new GameObject("Ledge_OgreFortress").transform;
            root.SetParent(parent, false);
            var size = LedgeMax - LedgeMin;
            var centre = (LedgeMin + LedgeMax) * 0.5f;

            // Скальное плато
            Prim(PrimitiveType.Cube, root, "Plateau", new Vector3(centre.x, LedgeTop * 0.5f - 0.5f, centre.z), new Vector3(size.x, LedgeTop + 1f, size.z), mRock, true);
            Prim(PrimitiveType.Cube, root, "PlateauTop", new Vector3(centre.x, LedgeTop + 0.05f, centre.z), new Vector3(size.x - 1f, 0.12f, size.z - 1f), mPath, false);
            // Камни по краям, чтобы спрятать прямые грани
            for (float x = LedgeMin.x; x <= LedgeMax.x; x += 4.5f)
                if (Mathf.Abs(x + 20f) > 4.5f)
                BuildRockCluster(root, "LedgeRock", new Vector3(x, 0f, LedgeMin.z - 0.8f), rng.NextDouble() < 0.5 ? mRock : mRockDark, rng, 3, Mathf.Lerp(2.4f, 3.6f, (float)rng.NextDouble()));
            for (float x = LedgeMin.x; x <= LedgeMax.x; x += 5f)
                BuildRockCluster(root, "LedgeRock", new Vector3(x, 0f, LedgeMax.z + 0.8f), rng.NextDouble() < 0.5 ? mRock : mRockDark, rng, 3, Mathf.Lerp(2.4f, 3.6f, (float)rng.NextDouble()));
            for (float z = LedgeMin.z; z <= LedgeMax.z; z += 4.5f)
            {
                BuildRockCluster(root, "LedgeRock", new Vector3(LedgeMax.x + 0.8f, 0f, z), rng.NextDouble() < 0.5 ? mRock : mRockDark, rng, 3, Mathf.Lerp(2.4f, 3.6f, (float)rng.NextDouble()));
                BuildRockCluster(root, "LedgeRock", new Vector3(LedgeMin.x - 0.8f, 0f, z), rng.NextDouble() < 0.5 ? mRock : mRockDark, rng, 3, Mathf.Lerp(2.4f, 3.6f, (float)rng.NextDouble()));
            }

            // Пандус от деревни к воротам
            float rampLen = 13f;
            var rampStart = new Vector3(-20f, 0f, LedgeMin.z - rampLen);
            float angle = Mathf.Atan2(LedgeTop, rampLen) * Mathf.Rad2Deg;
            float hyp = Mathf.Sqrt(rampLen * rampLen + LedgeTop * LedgeTop);
            var rampMid = rampStart + new Vector3(0f, LedgeTop * 0.5f, rampLen * 0.5f);
            Prim(PrimitiveType.Cube, root, "Ramp", rampMid, new Vector3(6f, 0.6f, hyp + 0.6f), mPath, true, rot: Quaternion.Euler(-angle, 0f, 0f));
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < 3; i++)
                    BuildRockCluster(root, "RampRock", rampStart + new Vector3(s * 4.2f, 0f, 3f + i * 4f), mRockDark, rng, 3, 2.2f + i * 0.4f);

            // Крепость на плато
            var fort = new GameObject("OgreFortress").transform;
            fort.SetParent(root, false);
            fort.position = new Vector3(centre.x, LedgeTop, centre.z);
            float hw = size.x * 0.5f - 1.5f, hd = size.z * 0.5f - 1.5f;
            float wallH = 7f;
            float gateX = -20f - centre.x;
            // Южная стена с воротами
            Wall(fort, new Vector3((-hw + gateX - 3f) * 0.5f, 0f, -hd), (gateX - 3f) - (-hw), wallH, 0f);
            Wall(fort, new Vector3((hw + gateX + 3f) * 0.5f, 0f, -hd), hw - (gateX + 3f), wallH, 0f);
            // Северная стена с проёмом для лестницы к свету (x от 6 до 11)
            Wall(fort, new Vector3((-hw + 6f) * 0.5f, 0f, hd), hw + 6f, wallH, 0f);
            Wall(fort, new Vector3((11f + hw) * 0.5f, 0f, hd), hw - 11f, wallH, 0f);
            Wall(fort, new Vector3(-hw, 0f, 0f), hd * 2f, wallH, 90f);
            Wall(fort, new Vector3(hw, 0f, 0f), hd * 2f, wallH, 90f);
            BuildStoneArch(fort, "FortGate", fort.TransformPoint(new Vector3(gateX, 0f, -hd)), 6f, 6.5f, 2.2f, mStone, mRockDark, 0f);

            // Башни
            Vector3[] towers = { new Vector3(-hw, 0f, -hd), new Vector3(hw, 0f, -hd), new Vector3(-hw, 0f, hd), new Vector3(hw, 0f, hd), new Vector3(gateX - 4.2f, 0f, -hd), new Vector3(gateX + 4.2f, 0f, -hd) };
            for (int i = 0; i < towers.Length; i++)
                Tower(fort, towers[i], i >= 4 ? 2.0f : 2.8f, i >= 4 ? 10f : 13f);

            // Факелы у ворот
            for (int s = -1; s <= 1; s += 2)
                torches.Add(BuildBrazier(fort, "GateBrazier", fort.TransformPoint(new Vector3(gateX + s * 4.8f, 0f, -hd - 2.4f)), mIron, mRockDark, mForgeGlow, mSpark, new Color(1f, 0.5f, 0.2f), 1.1f, true));

            // Тронный двор
            Prim(PrimitiveType.Cube, fort, "ThroneDais", new Vector3(0f, 0.35f, hd - 5f), new Vector3(8f, 0.7f, 4.5f), mStone, true, local: true);
            Prim(PrimitiveType.Cube, fort, "ThroneSeat", new Vector3(0f, 1.25f, hd - 4.4f), new Vector3(2.8f, 1.1f, 2f), mRockDark, true, local: true);
            Prim(PrimitiveType.Cube, fort, "ThroneBack", new Vector3(0f, 2.9f, hd - 3.6f), new Vector3(3f, 4f, 0.5f), mRockDark, true, local: true);
            for (int s = -1; s <= 1; s += 2)
            {
                Prim(PrimitiveType.Cube, fort, "BannerPole", new Vector3(s * 3.2f, 3f, hd - 3.4f), new Vector3(0.15f, 6f, 0.15f), mWoodDark, false, local: true);
                Prim(PrimitiveType.Cube, fort, "Banner", new Vector3(s * 3.2f + s * 0.6f, 4.3f, hd - 3.4f), new Vector3(1.1f, 2.6f, 0.05f), mBanner, false, local: true);
                torches.Add(BuildBrazier(fort, "ThroneBrazier", fort.TransformPoint(new Vector3(s * 5.5f, 0f, hd - 7f)), mIron, mRockDark, mForgeGlow, mSpark, new Color(1f, 0.5f, 0.2f), 1.0f, false));
                // Рисунки истории народа на стенах
                Prim(PrimitiveType.Cube, fort, "HistoryMural", new Vector3(s * (hw - 0.9f), 3.2f, 2f), new Vector3(0.1f, 3.4f, 10f), mPlaster, false, local: true);
                for (int k = 0; k < 4; k++)
                    Prim(PrimitiveType.Cube, fort, "MuralFigure", new Vector3(s * (hw - 0.97f), 2.6f + (k % 2) * 1.1f, -2f + k * 2.6f), new Vector3(0.05f, 1.0f, 0.6f), k % 2 == 0 ? mBanner : mWoodDark, false, local: true);
            }

            // Лестница к свету за троном: ведёт к сияющим вратам в скале
            var stairs = new GameObject("StairwayToLight").transform;
            stairs.SetParent(fort, false);
            stairs.localPosition = new Vector3(8.5f, 0f, hd - 0.5f);
            for (int st = 0; st < 18; st++)
                Prim(PrimitiveType.Cube, stairs, $"Step_{st}", new Vector3(0f, st * 0.45f + 0.22f, 0.45f + st * 0.9f), new Vector3(4.5f, 0.45f, 1.0f), mMarble, true, local: true);
            Prim(PrimitiveType.Cube, stairs, "TopLanding", new Vector3(0f, 7.9f, 17.6f), new Vector3(5f, 0.4f, 2.4f), mMarble, true, local: true);
            Prim(PrimitiveType.Cube, stairs, "LightGate", new Vector3(0f, 8.1f + 3.5f, 18.8f), new Vector3(4f, 7f, 0.4f), mPortal, false, local: true);
            var gl = new GameObject("GateLight").AddComponent<Light>();
            gl.transform.SetParent(stairs, false);
            gl.transform.localPosition = new Vector3(0f, 10f, 16f);
            gl.type = LightType.Point;
            gl.range = 22f;
            gl.intensity = 6f;
            gl.color = new Color(1f, 0.9f, 0.6f);
        }

        static void Wall(Transform fort, Vector3 localPos, float len, float h, float yaw)
        {
            if (len <= 0.5f) return;
            var w = new GameObject("Wall").transform;
            w.SetParent(fort, false);
            w.localPosition = localPos;
            w.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Prim(PrimitiveType.Cube, w, "Body", new Vector3(0f, h * 0.5f, 0f), new Vector3(len, h, 1.6f), mStone, true, local: true);
            Prim(PrimitiveType.Cube, w, "Walkway", new Vector3(0f, h + 0.15f, 0f), new Vector3(len, 0.3f, 2.0f), mRock, false, local: true);
            for (float x = -len * 0.5f + 0.8f; x < len * 0.5f - 0.5f; x += 2.2f)
                Prim(PrimitiveType.Cube, w, "Merlon", new Vector3(x, h + 0.75f, 0.7f), new Vector3(1.1f, 0.9f, 0.5f), mStone, false, local: true);
        }

        static void Tower(Transform fort, Vector3 localPos, float r, float h)
        {
            var t = new GameObject("Tower").transform;
            t.SetParent(fort, false);
            t.localPosition = localPos;
            var cyl = LP.Cylinder(10);
            CreateMeshObj(t, "Body", cyl, Vector3.zero, new Vector3(r * 2f, h, r * 2f), mStone, true, local: true);
            CreateMeshObj(t, "Ring", cyl, new Vector3(0f, h, 0f), new Vector3(r * 2.3f, 0.5f, r * 2.3f), mRock, false, local: true);
            CreateMeshObj(t, "Roof", LP.Cone(10), new Vector3(0f, h + 0.5f, 0f), new Vector3(r * 2.6f, r * 1.9f, r * 2.6f), mRoofRed, false, local: true);
            for (int k = 0; k < 3; k++)
            {
                float a = k / 3f * Mathf.PI * 2f + 0.4f;
                Prim(PrimitiveType.Cube, t, "Window", new Vector3(Mathf.Cos(a) * r * 0.98f, h * 0.65f, Mathf.Sin(a) * r * 0.98f), new Vector3(0.4f, 0.8f, 0.1f), mWindow, false, local: true,
                    rot: Quaternion.Euler(0f, 90f - a * Mathf.Rad2Deg, 0f));
            }
        }

        // =====================================================================
        // ОГРЫ
        // =====================================================================

        /// <summary>Low-poly огр. truth=false — облик иллюзии (тёмная кожа, шипы, красные глаза, дубина).</summary>
        static GameObject OgreModel(Transform parent, string name, bool truth, bool chief, bool smith)
        {
            var m = new GameObject(name);
            m.transform.SetParent(parent, false);
            var t = m.transform;
            var ico = LP.Icosphere(1, chief ? 21 : 11, 0.06f);
            var cyl = LP.Cylinder(8);
            var cone = LP.Cone(6);
            var skin = truth ? mSkinTruth : mSkinIllusion;

            CreateMeshObj(t, "Legs_L", cyl, new Vector3(-0.42f, 0f, 0f), new Vector3(0.5f, 1.1f, 0.5f), mLeather, false, local: true);
            CreateMeshObj(t, "Legs_R", cyl, new Vector3(0.42f, 0f, 0f), new Vector3(0.5f, 1.1f, 0.5f), mLeather, false, local: true);
            CreateMeshObj(t, "Belly", ico, new Vector3(0f, 1.75f, 0.05f), new Vector3(1.7f, 1.6f, 1.35f), skin, false, local: true);
            CreateMeshObj(t, "Chest", ico, new Vector3(0f, 2.45f, -0.05f), new Vector3(1.8f, 1.1f, 1.2f), skin, false, local: true);
            CreateMeshObj(t, "Head", ico, new Vector3(0f, 3.25f, 0.18f), new Vector3(0.85f, 0.8f, 0.85f), skin, false, local: true);
            CreateMeshObj(t, "Jaw", ico, new Vector3(0f, 3.0f, 0.42f), new Vector3(0.7f, 0.35f, 0.45f), skin, false, local: true);
            for (int s = -1; s <= 1; s += 2)
            {
                CreateMeshObj(t, "Arm", cyl, new Vector3(s * 1.0f, 1.25f, 0f), new Vector3(0.42f, 1.2f, 0.42f), skin, false, local: true, rot: Quaternion.Euler(0f, 0f, s * 10f));
                CreateMeshObj(t, "Shoulder", ico, new Vector3(s * 0.95f, 2.55f, 0f), Vector3.one * 0.6f, skin, false, local: true);
                CreateMeshObj(t, "Hand", ico, new Vector3(s * 1.12f, 1.15f, 0.05f), Vector3.one * 0.45f, skin, false, local: true);
                CreateMeshObj(t, "Tusk", cone, new Vector3(s * 0.2f, 3.08f, 0.62f), new Vector3(0.09f, 0.22f, 0.09f), mBone, false, local: true);
                CreateMeshObj(t, "Ear", cone, new Vector3(s * 0.45f, 3.35f, 0.1f), new Vector3(0.18f, 0.35f, 0.12f), skin, false, local: true, rot: Quaternion.Euler(0f, 0f, -s * 70f));
                // Глаза
                Prim(PrimitiveType.Cube, t, "Eye", new Vector3(s * 0.17f, 3.33f, 0.58f), new Vector3(0.11f, truth ? 0.09f : 0.05f, 0.04f), truth ? mWoodDark : mEyeRed, false, local: true);
                if (!truth)
                    CreateMeshObj(t, "ShoulderSpike", cone, new Vector3(s * 1.05f, 2.8f, 0f), new Vector3(0.22f, 0.55f, 0.22f), mBone, false, local: true, rot: Quaternion.Euler(0f, 0f, -s * 25f));
            }
            CreateMeshObj(t, "Belt", cyl, new Vector3(0f, 1.25f, 0.05f), new Vector3(1.6f, 0.2f, 1.3f), mLeather, false, local: true);

            if (truth && smith)
                Prim(PrimitiveType.Cube, t, "Apron", new Vector3(0f, 1.6f, 0.72f), new Vector3(1.1f, 1.4f, 0.06f), mApron, false, local: true);
            if (chief)
            {
                CreateMeshObj(t, "Crown", cyl, new Vector3(0f, 3.62f, 0.15f), new Vector3(0.7f, 0.22f, 0.7f), mGold, false, local: true);
                for (int k = 0; k < 5; k++)
                {
                    float a = k / 5f * Mathf.PI * 2f;
                    CreateMeshObj(t, "CrownSpike", cone, new Vector3(Mathf.Cos(a) * 0.3f, 3.84f, 0.15f + Mathf.Sin(a) * 0.3f), new Vector3(0.12f, 0.25f, 0.12f), mGold, false, local: true);
                }
                Prim(PrimitiveType.Cube, t, "Cape", new Vector3(0f, 2.1f, -0.7f), new Vector3(1.9f, 2.4f, 0.1f), truth ? mCloth2 : mBanner, false, local: true, rot: Quaternion.Euler(8f, 0f, 0f));
            }

            // Оружие или инструмент в правой руке
            if (smith)
            {
                CreateMeshObj(t, "HammerHandle", cyl, new Vector3(1.15f, 0.6f, 0.15f), new Vector3(0.1f, 0.9f, 0.1f), mWood, false, local: true);
                Prim(PrimitiveType.Cube, t, "HammerHead", new Vector3(1.15f, 0.55f, 0.15f), new Vector3(0.45f, 0.25f, 0.25f), mIron, false, local: true);
            }
            else if (!truth)
            {
                CreateMeshObj(t, "Club", cone, new Vector3(1.2f, 0.2f, 0.25f), new Vector3(0.45f, 1.5f, 0.45f), mWoodDark, false, local: true, rot: Quaternion.Euler(180f, 0f, 0f));
                for (int k = 0; k < 4; k++)
                    CreateMeshObj(t, "ClubSpike", cone, new Vector3(1.2f + (k % 2 == 0 ? 0.22f : -0.22f), 0.0f + k * 0.12f, 0.25f), new Vector3(0.08f, 0.2f, 0.08f), mBone, false, local: true, rot: Quaternion.Euler(0f, 0f, k % 2 == 0 ? -90f : 90f));
            }
            else
            {
                // В правде — мотыга или корзина
                CreateMeshObj(t, "HoeHandle", cyl, new Vector3(1.15f, 0.2f, 0.25f), new Vector3(0.08f, 1.8f, 0.08f), mWood, false, local: true);
            }
            return m;
        }

        static void BuildOgreEnemy(Transform parent, string name, string id, Vector3 pos, float yaw, float scale, bool chief, string narrationKey)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(pos.x, chief ? pos.y : FloorHeight(pos.x, pos.z), pos.z);
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            root.transform.localScale = Vector3.one * scale;

            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.9f, 0f);
            col.height = 3.8f;
            col.radius = 1.0f;
            var health = root.AddComponent<Health>();
            SetFloat(health, "max", chief ? 260f : 180f);
            var enemy = root.AddComponent<EnemyController>();
            SetString(enemy, "enemyId", id);
            SetString(enemy, "narrationKeyOnSeen", narrationKey);
            SetFloat(enemy, "attackRange", 2.6f * scale);
            SetFloat(enemy, "moveSpeed", 2.2f);
            SetFloat(enemy, "attackDamage", chief ? 22f : 15f);
            SetFloat(enemy, "attackWindup", 0.6f);
            SetFloat(enemy, "detectRange", chief ? 14f : 11f);
            root.AddComponent<HitFlash>();
            var vis = root.AddComponent<IllusionVisual>();

            var illusion = OgreModel(root.transform, "Illusion", false, chief, false);
            var truth = OgreModel(root.transform, "Truth", true, chief, false);
            truth.SetActive(false);
            SetRef(vis, "illusionModel", illusion);
            SetRef(vis, "truthModel", truth);
        }

        static void BuildOgreSmithNpc(Transform parent, Vector3 pos, float yaw)
        {
            var root = new GameObject("OgreSmith_NPC");
            root.transform.SetParent(parent, false);
            root.transform.position = OnGround(pos);
            root.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var col = root.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 1.9f, 0f);
            col.height = 3.8f;
            col.radius = 1.0f;
            root.AddComponent<TalkableNpc>();
            var vis = root.AddComponent<IllusionVisual>();
            var illusion = OgreModel(root.transform, "Illusion", false, false, true);
            var truth = OgreModel(root.transform, "Truth", true, false, true);
            truth.SetActive(false);
            SetRef(vis, "illusionModel", illusion);
            SetRef(vis, "truthModel", truth);
        }

        // =====================================================================
        // ОРУЖИЕ В РУКЕ
        // =====================================================================

        static void BuildViewModel(Camera cam)
        {
            var vm = new GameObject("ViewModel_Dagger").transform;
            vm.SetParent(cam.transform, false);
            vm.localPosition = new Vector3(0.34f, -0.33f, 0.62f);
            vm.localRotation = Quaternion.Euler(-12f, -14f, 4f);
            vm.gameObject.AddComponent<ViewModel>();
            var cyl = LP.Cylinder(8);

            void Part(GameObject go)
            {
                var r = go.GetComponent<Renderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            Part(Prim(PrimitiveType.Cube, vm, "Sleeve", new Vector3(0.04f, -0.06f, -0.26f), new Vector3(0.15f, 0.15f, 0.38f), mLeather, false, local: true));
            Part(Prim(PrimitiveType.Cube, vm, "Fist", new Vector3(0f, 0f, 0f), new Vector3(0.12f, 0.11f, 0.13f), mSkin, false, local: true));
            Part(Prim(PrimitiveType.Cube, vm, "Thumb", new Vector3(-0.06f, 0.035f, 0.03f), new Vector3(0.04f, 0.05f, 0.07f), mSkin, false, local: true, rot: Quaternion.Euler(0f, 20f, 0f)));
            Part(CreateMeshObj(vm, "Handle", cyl, new Vector3(0f, -0.04f, 0f), new Vector3(0.045f, 0.16f, 0.045f), mLeather, false, local: true));
            Part(Prim(PrimitiveType.Cube, vm, "Guard", new Vector3(0f, 0.115f, 0f), new Vector3(0.15f, 0.025f, 0.04f), mIron, false, local: true));
            Part(CreateMeshObj(vm, "Blade", LP.Blade(), new Vector3(0f, 0.125f, 0f), new Vector3(0.07f, 0.3f, 0.07f), mSteel, false, local: true));
            Part(CreateMeshObj(vm, "Pommel", LP.Icosphere(0), new Vector3(0f, -0.06f, 0f), Vector3.one * 0.045f, mIron, false, local: true));
        }

        // =====================================================================
        // ПОСТОБРАБОТКА И СЛУЖЕБНОЕ
        // =====================================================================

        static VolumeProfile PostProfile()
        {
            string path = $"{MatDir}/Z3_CavernPost.asset";
            if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
            p.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var bloom = p.Add<Bloom>(true);
            bloom.threshold.Override(0.85f);
            bloom.intensity.Override(1.2f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(1f, 0.85f, 0.7f));
            var ca = p.Add<ColorAdjustments>(true);
            ca.postExposure.Override(0.35f);
            ca.contrast.Override(16f);
            ca.saturation.Override(12f);
            ca.colorFilter.Override(new Color(1f, 0.94f, 0.88f));
            var v = p.Add<Vignette>(true);
            v.intensity.Override(0.3f);
            v.smoothness.Override(0.5f);
            var smh = p.Add<ShadowsMidtonesHighlights>(true);
            smh.shadows.Override(new Vector4(0.92f, 0.9f, 1.08f, 0f));   // тени холоднее, лавандовые
            smh.highlights.Override(new Vector4(1.08f, 1.0f, 0.9f, 0f)); // света теплее
            foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
            AssetDatabase.SaveAssets();
            return p;
        }

        static void FillList<T>(SerializedProperty list, List<T> items) where T : Object
        {
            list.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        /// <summary>Статичная геометрия (без света, частиц, врагов) — для батчинга.</summary>
        static void StaticEverything(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.GetComponentInParent<EnemyController>() != null) continue;
                if (r.GetComponentInParent<TalkableNpc>() != null) continue;
                if (r.GetComponentInParent<IllusionVisual>() != null) continue;
                if (r.sharedMaterial == mBeam) continue;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic);
            }
        }

        // =====================================================================
        // НАБОР ПРИМИТИВОВ (собственный, чтобы карта не зависела от других сборщиков)
        // =====================================================================

        static void NarrationZone(Transform parent, string key, Vector3 pos, float radius, bool onStart)
        {
            var go = new GameObject($"Narration_{key}");
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var sc = go.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = radius;
            var nt = go.AddComponent<NarrationTrigger>();
            var so = new SerializedObject(nt);
            so.FindProperty("lineKey").stringValue = key;
            so.FindProperty("raiseOnStart").boolValue = onStart;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static GameObject CreateMeshObj(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 scale, Material mat, bool collider = false, bool local = false, Quaternion? rot = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (local) go.transform.localPosition = pos; else go.transform.position = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collider = false, bool local = false, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            if (local) go.transform.localPosition = pos; else go.transform.position = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Гранёный камень: икосфера с сильным разбросом вершин.</summary>
        static Mesh GetOrCreateRock(int variant) => LP.Icosphere(0, 100 + variant, 0.35f);

        static void BuildRockCluster(Transform parent, string name, Vector3 pos, Material rockMat, System.Random r, int count = 3, float baseScale = 1.2f, bool collider = true)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            for (int i = 0; i < count; i++)
            {
                var mesh = GetOrCreateRock(r.Next(0, 4));
                float sc = baseScale * (i == 0 ? 1f : (float)(0.45 + r.NextDouble() * 0.5));
                Vector3 lp = i == 0 ? Vector3.up * (sc * 0.3f)
                    : new Vector3((float)(r.NextDouble() * 2 - 1) * baseScale * 0.9f, sc * 0.22f, (float)(r.NextDouble() * 2 - 1) * baseScale * 0.9f);
                var size = new Vector3(sc * (float)(0.8 + r.NextDouble() * 0.5), sc * (float)(0.6 + r.NextDouble() * 0.5), sc * (float)(0.8 + r.NextDouble() * 0.5));
                CreateMeshObj(root, $"Rock_{i}", mesh, lp, size * 2f, rockMat, collider && i == 0, local: true,
                    rot: Quaternion.Euler(0f, (float)(r.NextDouble() * 360), 0f));
            }
        }

        static Transform BuildStoneArch(Transform parent, string name, Vector3 pos, float span, float height, float thickness, Material stoneMat, Material trimMat, float yRot = 0f)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.Euler(0f, yRot, 0f);
            float pw = thickness;
            for (int s = -1; s <= 1; s += 2)
            {
                Prim(PrimitiveType.Cube, root, "Pillar", new Vector3(s * (span * 0.5f + pw * 0.5f), height * 0.5f, 0f), new Vector3(pw, height, thickness), stoneMat, true, local: true);
                Prim(PrimitiveType.Cube, root, "PillarBase", new Vector3(s * (span * 0.5f + pw * 0.5f), 0.3f, 0f), new Vector3(pw * 1.25f, 0.6f, thickness * 1.2f), trimMat, false, local: true);
            }
            Prim(PrimitiveType.Cube, root, "Lintel", new Vector3(0f, height + 0.45f, 0f), new Vector3(span + pw * 2.4f, 0.9f, thickness * 1.1f), stoneMat, true, local: true);
            Prim(PrimitiveType.Cube, root, "Keystone", new Vector3(0f, height + 0.6f, 0f), new Vector3(0.9f, 1.3f, thickness * 1.2f), trimMat, false, local: true);
            for (int s = -1; s <= 1; s += 2)
                Prim(PrimitiveType.Cube, root, "Corbel", new Vector3(s * (span * 0.5f - 0.3f), height - 0.35f, 0f), new Vector3(0.8f, 0.7f, thickness), stoneMat, false, local: true,
                    rot: Quaternion.Euler(0f, 0f, s * 45f));
            return root;
        }

        static Light BuildBrazier(Transform parent, string name, Vector3 pos, Material ironMat, Material stoneMat, Material emberMat, Material sparkMat, Color lightColor, float scale = 1f, bool castShadows = false)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.localScale = Vector3.one * scale;
            var cyl = LP.Cylinder(8);
            CreateMeshObj(root, "Base", cyl, Vector3.zero, new Vector3(0.9f, 0.3f, 0.9f), stoneMat, true, local: true);
            CreateMeshObj(root, "Leg", cyl, new Vector3(0f, 0.3f, 0f), new Vector3(0.18f, 0.8f, 0.18f), ironMat, false, local: true);
            CreateMeshObj(root, "Bowl", LP.Cone(8), new Vector3(0f, 1.5f, 0f), new Vector3(1.1f, 0.45f, 1.1f), ironMat, false, local: true, rot: Quaternion.Euler(180f, 0f, 0f));
            CreateMeshObj(root, "Embers", LP.Icosphere(1, 31, 0.15f), new Vector3(0f, 1.48f, 0f), new Vector3(0.8f, 0.25f, 0.8f), emberMat, false, local: true);
            AddFireParticles(root, new Vector3(0f, 1.6f, 0f), sparkMat, 0.8f, 24f);
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(0f, 2.3f, 0f);
            l.type = LightType.Point;
            l.range = 10f * scale;
            l.intensity = 3.6f;
            l.color = lightColor;
            l.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
            var f = l.gameObject.AddComponent<TorchFlicker>();
            SetFloat(f, "baseIntensity", 3.6f);
            return l;
        }

        static Light BuildCampfire(Transform parent, string name, Vector3 pos, Material rockMat, Material woodMat, Material emberMat, Material sparkMat, Color lightColor)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.position = pos;
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                CreateMeshObj(root, $"Stone_{i}", GetOrCreateRock(i % 4), new Vector3(Mathf.Cos(a) * 0.85f, 0.14f, Mathf.Sin(a) * 0.85f), new Vector3(0.7f, 0.45f, 0.7f), rockMat, false, local: true,
                    rot: Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f));
            }
            var cyl = LP.Cylinder(6);
            for (int i = 0; i < 4; i++)
                CreateMeshObj(root, $"Log_{i}", cyl, new Vector3(0f, 0.05f, 0f), new Vector3(0.22f, 1.1f, 0.22f), woodMat, false, local: true, rot: Quaternion.Euler(68f, i * 90f + 45f, 0f));
            CreateMeshObj(root, "Embers", LP.Icosphere(1, 32, 0.15f), new Vector3(0f, 0.15f, 0f), new Vector3(0.75f, 0.25f, 0.75f), emberMat, false, local: true);
            AddFireParticles(root, new Vector3(0f, 0.35f, 0f), sparkMat, 0.75f, 25f);
            var l = new GameObject("Light").AddComponent<Light>();
            l.transform.SetParent(root, false);
            l.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            l.type = LightType.Point;
            l.range = 14f;
            l.intensity = 4.2f;
            l.color = lightColor;
            l.shadows = LightShadows.Soft;
            var f = l.gameObject.AddComponent<TorchFlicker>();
            SetFloat(f, "baseIntensity", 4.2f);
            return l;
        }

        static void AddFireParticles(Transform parent, Vector3 localPos, Material particleMat, float scale = 0.4f, float rate = 18f)
        {
            var go = new GameObject("FireFX");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f * scale, 1.8f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f * scale, 0.42f * scale);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.78f, 0.25f, 0.9f), new Color(1f, 0.28f, 0.05f, 0.85f));
            main.gravityModifier = -0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.14f * scale;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.9f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.3f, 0.04f), 0.55f), new GradientColorKey(new Color(0.25f, 0.08f, 0.05f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var sizeLife = ps.sizeOverLifetime;
            sizeLife.enabled = true;
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.15f));
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMat;
        }

        static void BuildAmbientParticles(Transform parent, string name, Vector3 center, Vector3 boxSize, Material mat, Color c1, Color c2, float rate, float minSize, float maxSize, float gravity, float speed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
            main.startColor = new ParticleSystem.MinMaxGradient(c1, c2);
            main.gravityModifier = gravity;
            main.maxParticles = 350;
            main.prewarm = true;
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.35f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.2f), new GradientAlphaKey(0.85f, 0.8f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        }

        static Material Skybox(string name, Color skyTint, Color groundColor, float atmosphereThickness, float exposure, float sunSize)
        {
            EnsureFolder(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Skybox/Procedural");
            if (shader == null) return null;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetFloat("_SunDisk", 2f);
            m.SetFloat("_SunSize", sunSize);
            m.SetFloat("_SunSizeConvergence", 5f);
            m.SetFloat("_AtmosphereThickness", atmosphereThickness);
            m.SetColor("_SkyTint", skyTint);
            m.SetColor("_GroundColor", groundColor);
            m.SetFloat("_Exposure", exposure);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D SoftTexture()
        {
            EnsureFolder(MatDir);
            string path = $"{MatDir}/SoftParticle.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex != null) return tex;
            const int n = 64;
            tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "SoftParticle" };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                }
            tex.Apply();
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        static Material ParticleMat(string name, Color color, bool additive = true)
        {
            EnsureFolder(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_BaseMap", SoftTexture());
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (additive) m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
