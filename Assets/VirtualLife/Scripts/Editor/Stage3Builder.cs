#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using VirtualLife.World;
using UObj = UnityEngine.Object;

namespace VirtualLife.EditorTools
{
    /// <summary>
    /// Stage 3: builds the Community One subdivision into the EXISTING CommunityOne scene.
    /// Tools > VirtualLife > Stage 3 > Build Community One Environment.
    /// All geometry is procedural primitive/modular geometry with generated textures (not photoscanned art).
    /// </summary>
    public static partial class VirtualLifeStage3Builder
    {
        private const string ScenePath = Root + "/Scenes/CommunityOne.unity";
        private const float RW = 8f, SW = 2f; // road width, sidewalk width

        private enum End { Free, Corner, T }
        private sealed class RoadDef
        {
            public string name; public bool alongZ; public float fixedC, start, end;
            public float[] cross = new float[0]; public End sEnd, eEnd; public int sOuter, eOuter;
        }

        private static readonly List<Rect> KeepOut = new();
        private static readonly List<Vector2> Planted = new();
        private static Transform tTerrain, tRoads, tSidewalks, tBounds, tEntrance, tHouses, tClub, tStore, tPlaza, tPark, tCourt, tTrees, tPlants, tLights, tDecor;
        private static System.Random rng;
        private static readonly List<RoadDef> Roads = new();

        [MenuItem("Tools/VirtualLife/Stage 3/Build Community One Environment")]
        public static void Build()
        {
            log = new StringBuilder("[Stage3] ===== Build report =====\n");
            if (!System.IO.File.Exists(System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), ScenePath)))
            { Debug.LogError("[Stage3] CommunityOne scene not found."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (scene.GetRootGameObjects().Any(g => g.name == "World" || g.name == "Buildings"))
            { Debug.LogWarning("[Stage3] Environment roots already exist (World/Buildings). Delete the Stage 3 roots first to rebuild."); return; }

            MeshCache.Clear(); MatCache.Clear(); TexCache.Clear(); KeepOut.Clear(); Planted.Clear(); Roads.Clear(); createdPrefabs.Clear();
            rng = new System.Random(2026);
            EditorUtility.DisplayProgressBar("Stage 3", "Generating textures, materials and prefabs...", 0.1f);
            try
            {
                EnsureDirs();
                InitMaterials();
                BuildPrefabs();
                EditorUtility.DisplayProgressBar("Stage 3", "Building the subdivision...", 0.5f);
                BuildHierarchyAndWorld();
                EditorUtility.DisplayProgressBar("Stage 3", "Lighting and finishing...", 0.9f);
                SetupLightingAndAudio();
                MarkStatic();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                log.AppendLine($"DONE  Prefabs created this run: {createdPrefabs.Count}; materials: {MatCache.Count}; meshes: {MeshCache.Count}.");
                log.AppendLine("NOT TESTED  Play Mode, collisions, performance, Windows/Android builds.");
            }
            catch (System.Exception e) { log.AppendLine("ERROR  " + e.Message); Debug.LogException(e); }
            finally { EditorUtility.ClearProgressBar(); }
            Debug.Log(log.ToString());
        }

        // ---------------- Hierarchy / orchestration ----------------

        private static Transform Top(string name) => Group(name).transform;

        private static void BuildHierarchyAndWorld()
        {
            Transform world = Top("World"), buildings = Top("Buildings"), areas = Top("CommunityAreas"), env = Top("Environment");
            Transform lighting = Top("Lighting"), audio = Top("Audio"), spawnGroup = Top("PlayerSpawn"), existing = Top("ExistingPlayerSystems");
            tTerrain = Group("Terrain", world).transform; tRoads = Group("Roads", world).transform;
            tSidewalks = Group("Sidewalks", world).transform; tBounds = Group("Boundaries", world).transform;
            tEntrance = Group("MainEntrance", buildings).transform; tHouses = Group("Houses", buildings).transform;
            tClub = Group("Clubhouse", buildings).transform; tStore = Group("SariSariStore", buildings).transform;
            tPlaza = Group("Plaza", areas).transform; tPark = Group("Park", areas).transform; tCourt = Group("BasketballCourt", areas).transform;
            tTrees = Group("Trees", env).transform; tPlants = Group("Plants", env).transform;
            tLights = Group("StreetLights", env).transform; tDecor = Group("Decorations", env).transform;

            AdoptExisting(lighting, spawnGroup, existing);

            // Ground: large collider box so the player can never fall through.
            Part(tTerrain, "Ground", new(0, -0.5f, 0), new(260, 1, 260), mGrass, true, null, 5f);

            BuildRoadNetwork();
            BuildBoundaryWalls();
            BuildEntrance();
            BuildPlaza();
            BuildClubhouse();
            BuildPark();
            BuildCourt();
            BuildStore();
            BuildHouses();
            BuildStreetLights();
            BuildTrees();
            log.AppendLine("PASS  World geometry built. Existing Graybox was hidden (not deleted).");
        }

        /// <summary>Keeps every existing object; only regroups them and re-sizes the invisible boundary to the new world.</summary>
        private static void AdoptExisting(Transform lighting, Transform spawnGroup, Transform existing)
        {
            foreach (GameObject g in UObj.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(o => o.transform.parent == null).ToArray())
            {
                switch (g.name)
                {
                    case "Graybox": g.SetActive(false); log.AppendLine("INFO  Stage 1 'Graybox' deactivated (kept in the scene)."); break;
                    case "Directional Light": g.transform.SetParent(lighting, true); break;
                    case "Player Camera": case "PlayerSpawnManager": case "PlayAreaBoundary": case "EventSystem":
                    case "MobileControlsCanvas": case "PauseCanvas": g.transform.SetParent(existing, true); break;
                }
            }
            var spawn = UObj.FindFirstObjectByType<SpawnPoint>();
            if (spawn != null)
            {
                spawn.transform.SetParent(spawnGroup, true);
                spawn.transform.position = new Vector3(0, 0.05f, -90f);
                spawn.transform.rotation = Quaternion.identity;
                log.AppendLine("INFO  Existing SpawnPoint moved just inside the main entrance (0, 0, -90), facing north.");
            }
            else log.AppendLine("WARN  No SpawnPoint found in the scene.");

            Transform b = existing.Find("PlayAreaBoundary");
            if (b != null)
            {
                void Wall(string n, Vector3 p, Vector3 s) { Transform w = b.Find(n); if (w == null) return; w.position = p; var bc = w.GetComponent<BoxCollider>(); if (bc != null) bc.size = s; }
                Wall("North", new(0, 10, 101), new(206, 20, 1)); Wall("South", new(0, 10, -101), new(206, 20, 1));
                Wall("East", new(101, 10, 0), new(1, 20, 206)); Wall("West", new(-101, 10, 0), new(1, 20, 206));
                log.AppendLine("INFO  PlayAreaBoundary invisible walls moved to +/-101 m.");
            }
            Camera cam = existing.GetComponentInChildren<Camera>(true);
            if (cam != null) cam.clearFlags = CameraClearFlags.Skybox;
        }

        // ---------------- Roads ----------------

        private static void BuildRoadNetwork()
        {
            Roads.Add(new RoadDef { name = "MainAvenue_South", alongZ = true, fixedC = 0, start = -100, end = -10, cross = new[] { -50f } });
            Roads.Add(new RoadDef { name = "MainAvenue_North", alongZ = true, fixedC = 0, start = 30, end = 70, eEnd = End.T });
            Roads.Add(new RoadDef { name = "SouthLoop", alongZ = false, fixedC = -50, start = -60, end = 60, cross = new[] { 0f }, sEnd = End.Corner, sOuter = -1, eEnd = End.Corner, eOuter = -1 });
            Roads.Add(new RoadDef { name = "NorthLoop", alongZ = false, fixedC = 70, start = -60, end = 60, cross = new[] { 0f }, sEnd = End.Corner, sOuter = 1, eEnd = End.Corner, eOuter = 1 });
            Roads.Add(new RoadDef { name = "EastRoad", alongZ = true, fixedC = 60, start = -50, end = 70, sEnd = End.Corner, sOuter = 1, eEnd = End.Corner, eOuter = 1 });
            Roads.Add(new RoadDef { name = "WestRoad", alongZ = true, fixedC = -60, start = -50, end = 70, sEnd = End.Corner, sOuter = -1, eEnd = End.Corner, eOuter = -1 });
            foreach (RoadDef r in Roads) BuildRoad(r);

            // Crosswalks near the plaza and the entrance, plus a few curb drain inlets.
            foreach (float z in new[] { -14f, 34f, -86f })
                for (int i = -3; i <= 3; i++) Part(tRoads, "Crosswalk", new(i * 1.0f, 0.045f, z), new(0.5f, 0.01f, 3f), mLineWhite);
            foreach (float z in new[] { -30f, -70f })
                foreach (float x in new[] { -3.6f, 3.6f }) Part(tRoads, "DrainInlet", new(x, 0.045f, z), new(0.35f, 0.012f, 0.9f), mRubber);
        }

        private static Vector3 P(RoadDef r, float along, float lateral, float y) =>
            r.alongZ ? new Vector3(r.fixedC + lateral, y, along) : new Vector3(along, y, r.fixedC + lateral);
        private static Vector3 Sz(RoadDef r, float len, float width, float h) => r.alongZ ? new Vector3(width, h, len) : new Vector3(len, h, width);

        private static List<Vector2> Split(float a, float b, float[] cross, float half)
        {
            var list = new List<Vector2> { new Vector2(a, b) };
            foreach (float c in cross)
            {
                var next = new List<Vector2>();
                foreach (Vector2 s in list)
                {
                    if (c + half <= s.x || c - half >= s.y) { next.Add(s); continue; }
                    if (c - half > s.x) next.Add(new Vector2(s.x, c - half));
                    if (c + half < s.y) next.Add(new Vector2(c + half, s.y));
                }
                list = next;
            }
            return list;
        }

        private static void BuildRoad(RoadDef r)
        {
            Transform road = Group(r.name, tRoads).transform, walk = Group(r.name, tSidewalks).transform;
            float a0 = r.start - (r.sEnd == End.Corner ? RW / 2 : 0), b0 = r.end + (r.eEnd == End.Corner ? RW / 2 : 0);
            Part(road, "Asphalt", P(r, (a0 + b0) / 2, 0, 0.02f), Sz(r, b0 - a0, RW, 0.04f), mAsphalt, true, null, 4f);
            Vector3 c = P(r, (r.start + r.end) / 2, 0, 0);
            KeepRect(c.x, c.z, r.alongZ ? RW + 2 * SW : r.end - r.start + RW + 2 * SW, r.alongZ ? r.end - r.start + RW + 2 * SW : RW + 2 * SW, 1.5f);

            // Markings
            float ma = r.start + (r.sEnd != End.Free ? RW / 2 + 0.5f : 0), mb = r.end - (r.eEnd != End.Free ? RW / 2 + 0.5f : 0);
            foreach (Vector2 seg in Split(ma, mb, r.cross, RW / 2 + 0.5f))
            {
                for (float t = seg.x + 1.5f; t + 1.5f <= seg.y; t += 6f)
                    Part(road, "CenterDash", P(r, t, 0, 0.046f), Sz(r, 3f, 0.15f, 0.01f), mLineYellow);
                foreach (int side in new[] { -1, 1 })
                    Part(road, "EdgeLine", P(r, (seg.x + seg.y) / 2, side * (RW / 2 - 0.3f), 0.046f), Sz(r, seg.y - seg.x, 0.12f, 0.01f), mLineWhite);
            }

            // Sidewalks + curbs, trimmed at junctions so nothing blocks a crossing road.
            foreach (int side in new[] { -1, 1 })
            {
                float a = r.start, b = r.end;
                if (r.sEnd == End.Corner) a = side == r.sOuter ? r.start - (RW / 2 + SW) : r.start + RW / 2; else if (r.sEnd == End.T) a = r.start + RW / 2;
                if (r.eEnd == End.Corner) b = side == r.eOuter ? r.end + (RW / 2 + SW) : r.end - RW / 2; else if (r.eEnd == End.T) b = r.end - RW / 2;
                foreach (Vector2 seg in Split(a, b, r.cross, RW / 2))
                {
                    float mid = (seg.x + seg.y) / 2, len = seg.y - seg.x;
                    Part(walk, "Curb", P(r, mid, side * (RW / 2 + 0.1f), 0.08f), Sz(r, len, 0.2f, 0.16f), mCurb, true);
                    Part(walk, "Sidewalk", P(r, mid, side * (RW / 2 + 0.2f + (SW - 0.2f) / 2), 0.075f), Sz(r, len, SW - 0.2f, 0.15f), mSidewalk, true, null, 2f);
                }
            }
        }

        private static void KeepRect(float cx, float cz, float sx, float sz, float pad)
            => KeepOut.Add(new Rect(cx - sx / 2 - pad, cz - sz / 2 - pad, sx + 2 * pad, sz + 2 * pad));

        private static void KeepRotated(Vector3 center, float yaw, float x0, float x1, float z0, float z1)
        {
            Quaternion q = Quaternion.Euler(0, yaw, 0);
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (Vector3 c in new[] { new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), new Vector3(x0, 0, z1) })
            {
                Vector3 w = center + q * c;
                minX = Mathf.Min(minX, w.x); maxX = Mathf.Max(maxX, w.x); minZ = Mathf.Min(minZ, w.z); maxZ = Mathf.Max(maxZ, w.z);
            }
            KeepOut.Add(new Rect(minX - 1f, minZ - 1f, maxX - minX + 2f, maxZ - minZ + 2f));
        }

        // ---------------- Boundary & entrance ----------------

        private static void BuildBoundaryWalls()
        {
            void Wall(string n, Vector3 center, Vector3 size)
            {
                Part(tBounds, n, center, size, mWall, true, null, 2f);
                Part(tBounds, n + "_Cap", center + Vector3.up * (size.y / 2 + 0.08f), new Vector3(size.x > size.z ? size.x : 0.6f, 0.16f, size.z > size.x ? size.z : 0.6f), mStone);
            }
            Wall("Wall_North", new(0, 1.2f, 98), new(196, 2.4f, 0.4f));
            Wall("Wall_East", new(98, 1.2f, 0), new(0.4f, 2.4f, 196));
            Wall("Wall_West", new(-98, 1.2f, 0), new(0.4f, 2.4f, 196));
            Wall("Wall_SouthWest", new(-52.9f, 1.2f, -98), new(90.2f, 2.4f, 0.4f));
            Wall("Wall_SouthEast", new(52.9f, 1.2f, -98), new(90.2f, 2.4f, 0.4f));
        }

        private static void BuildEntrance()
        {
            Transform e = Group("Gate", tEntrance, new Vector3(0, 0, -98)).transform;
            foreach (float x in new[] { -7.2f, 7.2f })
            {
                Part(e, "Pillar", new(x, 2.3f, 0), new(1.2f, 4.6f, 1.2f), mStone, true, null, 1.5f);
                Part(e, "PillarCap", new(x, 4.72f, 0), new(1.55f, 0.25f, 1.55f), mWhite);
                Part(e, "PillarBase", new(x, 0.3f, 0), new(1.5f, 0.6f, 1.5f), mStone, false, null, 1.5f);
            }
            Part(e, "Beam", new(0, 5.1f, 0), new(16.6f, 0.9f, 1.0f), mDarkGray, true);
            Part(e, "BeamTrim", new(0, 5.62f, 0), new(17f, 0.14f, 1.2f), mWhite);
            Label(e, "VIRTUAL LIFE", new(0, 5.3f, -0.52f), Vector3.zero, 0.5f, Color.white);
            Label(e, "COMMUNITY ONE", new(0, 4.82f, -0.52f), Vector3.zero, 0.34f, new Color(0.95f, 0.8f, 0.4f));
            Label(e, "VIRTUAL LIFE", new(0, 5.3f, 0.52f), new Vector3(0, 180, 0), 0.5f, Color.white);
            Label(e, "COMMUNITY ONE", new(0, 4.82f, 0.52f), new Vector3(0, 180, 0), 0.34f, new Color(0.95f, 0.8f, 0.4f));
            Label(e, "WELCOME HOME", new(0, 4.4f, 0.52f), new Vector3(0, 180, 0), 0.2f, Color.white);

            // Guardhouse (west of the road, facing the road)
            Transform gh = Group("Guardhouse", tEntrance, new Vector3(-11.5f, 0, -93.5f)).transform;
            gh.localRotation = Quaternion.Euler(0, 90, 0);
            Part(gh, "Base", new(0, 0.1f, 0), new(3.8f, 0.2f, 3.8f), mSidewalk);
            Part(gh, "Body", new(0, 1.7f, 0), new(3.4f, 3f, 3.4f), mCream);
            Part(gh, "Roof", new(0, 3.3f, 0), new(4.3f, 0.25f, 4.3f), mDarkGray);
            Win(gh, new(0.8f, 1.8f, 1.72f), 1.5f, 1.2f, 0);
            Door(gh, new(-0.9f, 1.3f, 1.72f), 0.9f, 2.1f, 0, mWoodDark);
            Part(gh, "SignPlate", new(0, 2.8f, 1.72f), new(1.8f, 0.32f, 0.05f), mSignGreen);
            Label(gh, "SECURITY", new(0, 2.8f, 1.69f), Vector3.zero, 0.2f, Color.white);
            Win(gh, new(1.72f, 1.8f, 0), 1.4f, 1.2f, 90);
            Block(gh, "Collider", new(0, 1.8f, 0), new(3.4f, 3.6f, 3.4f));

            // Barrier posts with the arms raised (open).
            foreach (float x in new[] { -4.7f, 4.7f })
            {
                Part(e, "BarrierBase", new(x, 0.55f, 3.2f), new(0.4f, 1.1f, 0.4f), mRed, true);
                Part(e, "BarrierArm", new(x, 2.5f, 3.2f), new(0.12f, 2.8f, 0.12f), mLineWhite);
            }
            // Landscaping
            foreach (float x in new[] { -10.5f, 10.5f })
            {
                Spawn(pFlowerBed, tPlants, new(x, 0.1f, -94f), 0);
                Spawn(pBush, tPlants, new(x + (x < 0 ? -1.5f : 1.5f), 0, -94f));
                Spawn(pBush, tPlants, new(x, 0, -91.5f));
            }
            PlaceTree(pPalm, -12f, -88f); PlaceTree(pPalm, 12f, -88f); PlaceTree(pPalm, -16f, -94f); PlaceTree(pPalm, 16f, -94f);
            KeepRect(0, -94, 36, 12, 0.5f);
            // Entrance streetlights
            foreach (float x in new[] { -6.5f, 6.5f }) Spawn(pLight, tLights, new(x, 0, -88f), x < 0 ? 90f : -90f);
            Spawn(pSign, tDecor, new(7.2f, 0, -80f), 90f);
        }

        // ---------------- Plaza ----------------

        private static void BuildPlaza()
        {
            Transform p = Group("PlazaLayout", tPlaza, new Vector3(0, 0, 10)).transform;
            Part(p, "Paving", new(0, 0.05f, 0), new(40, 0.1f, 40), mPaving, true, null, 4f);
            Part(p, "InnerPaving", new(0, 0.11f, 0), new(16, 0.04f, 16), mStone, true, null, 3f);
            Part(p, "Pedestal", new(0, 0.5f, 0), new(3.4f, 0.8f, 3.4f), mStone, true, null, 1.5f);
            Part(p, "MonumentSlab", new(0, 1.9f, 0), new(2.8f, 1.8f, 0.3f), mSignGreen, true);
            Label(p, "COMMUNITY ONE", new(0, 2.2f, -0.17f), Vector3.zero, 0.3f, Color.white);
            Label(p, "Est. 2026", new(0, 1.6f, -0.17f), Vector3.zero, 0.18f, new Color(0.95f, 0.8f, 0.4f));
            Label(p, "COMMUNITY ONE", new(0, 2.2f, 0.17f), new Vector3(0, 180, 0), 0.3f, Color.white);
            Label(p, "Est. 2026", new(0, 1.6f, 0.17f), new Vector3(0, 180, 0), 0.18f, new Color(0.95f, 0.8f, 0.4f));

            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f + 0.39f; Vector3 pos = new(Mathf.Sin(a) * 9.5f, 0.1f, Mathf.Cos(a) * 9.5f);
                Spawn(pBench, p, pos, Mathf.Atan2(-pos.x, -pos.z) * Mathf.Rad2Deg);
                Spawn(pBollard, p, new(Mathf.Sin(a + 0.39f) * 12f, 0.1f, Mathf.Cos(a + 0.39f) * 12f));
            }
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    Spawn(pFlowerBed, p, new(sx * 14f, 0.1f, sz * 14f), sx * sz > 0 ? 0 : 90);
                    Spawn(pBush, p, new(sx * 14f, 0.1f, sz * 15.8f));
                    Part(p, "TreePlanter", new(sx * 16.5f, 0.2f, sz * 16.5f), new(2.4f, 0.3f, 2.4f), mStone, true);
                    Vector3 w = new(sx * 16.5f, 0.35f, 10 + sz * 16.5f);
                    PlaceTree(sx * sz > 0 ? pPalm : pRain, w.x, w.z, 0.35f);
                    Spawn(pLight, tLights, new(sx * 18.5f, 0.1f, 10 + sz * 18.5f), Mathf.Atan2(-sx, -sz) * Mathf.Rad2Deg);
                }
            Spawn(pBin, tDecor, new(-18f, 0.1f, 10 - 2f)); Spawn(pBin, tDecor, new(18f, 0.1f, 10 + 2f));
            KeepRect(0, 10, 40, 40, 2f);
        }

        // ---------------- Clubhouse ----------------

        private static void BuildClubhouse()
        {
            Transform c = Group("Clubhouse", tClub, new Vector3(38, 0, 10)).transform;
            c.localRotation = Quaternion.Euler(0, -90, 0); // front faces the plaza
            Part(c, "Plinth", new(0, 0.15f, 0), new(22.8f, 0.3f, 14.8f), mSidewalk, false, null, 2f);
            Part(c, "WingStone", new(-7.5f, 2.95f, -0.25f), new(7f, 5.3f, 13.5f), mStone, false, null, 1.5f);
            Part(c, "WingWood", new(9f, 2.55f, 0), new(4f, 4.5f, 13f), mWood, false, null, 1.5f);
            Part(c, "CentralVolume", new(1.5f, 2.95f, -0.2f), new(11f, 5.3f, 12.9f), mWhite);
            Part(c, "GlassWall", new(1.5f, 2.9f, 6.3f), new(10.6f, 4.8f, 0.1f), mGlass);
            for (int i = 0; i < 6; i++) Part(c, "Mullion", new(-3.5f + i * 2.0f, 2.9f, 6.38f), new(0.12f, 4.8f, 0.15f), mFrame);
            Part(c, "Transom", new(1.5f, 3.5f, 6.38f), new(10.6f, 0.12f, 0.15f), mFrame);
            Door(c, new(1.5f, 1.35f, 6.4f), 2.2f, 2.4f, 0, mGlass);
            Part(c, "RoofSlab", new(0, 5.78f, 0.8f), new(23.6f, 0.35f, 15.6f), mDarkGray);
            Part(c, "RoofTrim", new(0, 5.98f, 0.8f), new(23.8f, 0.1f, 15.8f), mWhite);
            foreach (float x in new[] { -3.5f, -0.5f, 3.5f, 6.5f }) Cyl(c, "Column", new(x, 2.9f, 8.2f), 0.35f, 5.6f, mWhite, true);
            Part(c, "Terrace", new(1.5f, 0.06f, 10.2f), new(15, 0.12f, 5), mPaving, true, null, 3f);
            Part(c, "SignPlate", new(-7.5f, 3.6f, 6.54f), new(5.6f, 0.9f, 0.06f), mSignGreen);
            Label(c, "COMMUNITY", new(-7.5f, 3.82f, 6.5f), Vector3.zero, 0.3f, Color.white);
            Label(c, "CLUBHOUSE", new(-7.5f, 3.4f, 6.5f), Vector3.zero, 0.3f, Color.white);
            WallLamp(c, new(-4.0f, 2.6f, 6.56f), 0); WallLamp(c, new(7.0f, 2.6f, 6.56f), 0);
            for (int i = 0; i < 3; i++) Spawn(pBench, c, new(-3f + i * 4.2f, 0.12f, 11.8f), 180f);
            foreach (float x in new[] { -1.5f, 5f })
            {
                Cyl(c, "Table", new(x, 0.52f, 9.4f), 1.0f, 0.08f, mWood, true);
                Cyl(c, "TableLeg", new(x, 0.3f, 9.4f), 0.1f, 0.5f, mFrame);
                foreach (float dx in new[] { -0.9f, 0.9f }) Part(c, "Stool", new(x + dx, 0.32f, 9.4f), new(0.4f, 0.4f, 0.4f), mWoodDark, true);
            }
            foreach (float x in new[] { -10f, 12f }) { Spawn(pFlowerBed, c, new(x, 0.3f, 9f), 0); Spawn(pBush, c, new(x, 0.3f, 7.8f)); }
            Block(c, "Collider", new(0, 3f, 0), new(22, 6f, 13.5f));
            KeepRotated(new Vector3(38, 0, 10), -90, -12f, 12f, -7.5f, 13f);
        }

        // ---------------- Park ----------------

        private static void PathStrip(Transform p, float x0, float z0, float x1, float z1)
        {
            Vector3 mid = new((x0 + x1) / 2, 0.025f, (z0 + z1) / 2);
            Vector3 size = new(Mathf.Max(2.4f, Mathf.Abs(x1 - x0)), 0.05f, Mathf.Max(2.4f, Mathf.Abs(z1 - z0)));
            Part(p, "Path", mid, size, mSidewalk, true, null, 2f);
            KeepRect(mid.x, mid.z, size.x, size.z, 1.5f);
        }

        private static void BuildPark()
        {
            Transform p = Group("ParkLayout", tPark).transform;
            foreach (float cx in new[] { -18f, 18f })
            {
                float x0 = cx - 10f, x1 = cx + 10f;
                PathStrip(p, x0, 40, x1, 40); PathStrip(p, x0, 62, x1, 62); PathStrip(p, x0, 40, x0, 62); PathStrip(p, x1, 40, x1, 62);
                float inner = cx < 0 ? x1 : x0;
                PathStrip(p, Mathf.Min(inner, cx < 0 ? -6f : 6f), 51, Mathf.Max(inner, cx < 0 ? -6f : 6f), 51);
                Spawn(pBench, p, new(cx - 4f, 0, 42.2f), 180f); Spawn(pBench, p, new(cx + 4f, 0, 59.8f), 0f);
                Spawn(pBench, p, new(cx, 0, 59.8f), 0f);
                Spawn(pBin, p, new(cx - 7f, 0, 42f)); Spawn(pBin, p, new(cx + 7f, 0, 60f));
                Spawn(pFlowerBed, p, new(cx, 0, 51f), 0f); Spawn(pBush, p, new(cx - 3f, 0, 49f)); Spawn(pBush, p, new(cx + 3f, 0, 53f));
                for (float t = -8f; t <= 8f; t += 8f) { Spawn(pBollard, p, new(cx + t, 0, 38.2f)); Spawn(pBollard, p, new(cx + t, 0, 63.8f)); }
            }
            KeepRect(0, 51, 70, 32, 0f);
            // Trees (natural spread) are planted inside the park by the general tree pass.
            for (int i = 0; i < 16; i++)
            {
                float x = Mathf.Lerp(-32f, 32f, (float)rng.NextDouble()), z = Mathf.Lerp(36f, 66f, (float)rng.NextDouble());
                if (Mathf.Abs(x) < 8f) continue;
                if (!TreeOk(x, z, 6.5f, true)) continue;
                PlaceTree(RandomTree(), x, z);
            }
        }

        // ---------------- Basketball court ----------------

        private static void FenceRun(Transform p, Vector3 a, Vector3 b, float h)
        {
            Vector3 d = b - a; float len = d.magnitude; if (len < 0.1f) return;
            Vector3 dir = d / len; float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            for (float t = 0; t <= len + 0.01f; t += 3f)
                Part(p, "FencePost", a + dir * t + Vector3.up * (h / 2), new(0.1f, h, 0.1f), mMetal, false);
            Part(p, "FenceRailTop", (a + b) / 2 + Vector3.up * h, new(0.06f, 0.06f, len), mMetal, false, new Vector3(0, yaw, 0), 1f);
            Part(p, "FenceRailMid", (a + b) / 2 + Vector3.up * (h * 0.5f), new(0.04f, 0.04f, len), mMetal, false, new Vector3(0, yaw, 0), 1f);
            GameObject col = Block(p, "FenceCollider", (a + b) / 2 + Vector3.up * (h / 2), new(0.12f, h, len));
            col.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        private static void BuildCourt()
        {
            Transform c = Group("Court", tCourt, new Vector3(24, 0, -28)).transform;
            Part(c, "Apron", new(0, 0.04f, 0), new(19, 0.08f, 32), mSidewalk, true, null, 2f);
            Part(c, "CourtSurface", new(0, 0.05f, 0), new(15, 0.1f, 28), mCourt, true, null, 3f);
            float ly = 0.106f;
            foreach (float x in new[] { -7.45f, 7.45f }) Part(c, "Line", new(x, ly, 0), new(0.1f, 0.006f, 28), mLineWhite);
            foreach (float z in new[] { -13.95f, 0f, 13.95f }) Part(c, "Line", new(0, ly, z), new(15, 0.006f, 0.1f), mLineWhite);
            Cyl(c, "CenterCircleOuter", new(0, 0.104f, 0), 3.7f, 0.004f, mLineWhite);
            Cyl(c, "CenterCircleInner", new(0, 0.107f, 0), 3.5f, 0.004f, mCourt);
            foreach (float s in new[] { -1f, 1f })
            {
                Part(c, "Key", new(0, 0.104f, s * 11.1f), new(4.9f, 0.004f, 5.8f), mCourtKey);
                Part(c, "FreeThrow", new(0, ly + 0.002f, s * 8.2f), new(4.9f, 0.006f, 0.1f), mLineWhite);
                Spawn(pHoop, c, new(0, 0.1f, s * 12.8f), s < 0 ? 0f : 180f);
            }
            foreach (float x in new[] { -10f, 10f })
            {
                FenceRun(c, new(x, 0, -17), new(x, 0, x > 0 ? -1.8f : 17), 3.5f);
                if (x > 0) FenceRun(c, new(x, 0, 1.8f), new(x, 0, 17), 3.5f);
            }
            FenceRun(c, new(-10, 0, -17), new(10, 0, -17), 3.5f); FenceRun(c, new(-10, 0, 17), new(10, 0, 17), 3.5f);
            for (int i = 0; i < 3; i++) Part(c, "Bleacher", new(-12.6f - i * 0.7f, 0.2f * (i + 1) + 0.05f, 0), new(0.7f, 0.4f * (i + 1), 8f), mSidewalk, true, null, 1f);
            Spawn(pBench, c, new(12.2f, 0, -6f), 90f); Spawn(pBench, c, new(12.2f, 0, 6f), 90f);
            Spawn(pBin, c, new(12f, 0, 0f));
            Part(c, "CourtSign", new(0, 3.9f, -17.1f), new(6.6f, 0.9f, 0.06f), mSignGreen);
            Label(c, "COMMUNITY COURT", new(0, 3.9f, -17.16f), Vector3.zero, 0.4f, Color.white);
            KeepRect(24, -28, 24, 38, 1.5f);
        }

        // ---------------- Sari-sari store ----------------

        private static void BuildStore()
        {
            Transform s = Group("Store", tStore, new Vector3(14, 0, -80)).transform;
            s.localRotation = Quaternion.Euler(0, -90, 0);
            Material sign = Mat("StoreSign", new Color(0.1f, 0.35f, 0.65f), 0.3f);
            Part(s, "Base", new(0, 0.1f, 0), new(6.4f, 0.2f, 5.4f), mSidewalk);
            Part(s, "Body", new(0, 1.9f, 0), new(6, 3.4f, 5), mCream);
            Part(s, "Roof", new(0, 3.7f, 0), new(6.5f, 0.2f, 5.5f), mDarkGray);
            Win(s, new(-1.6f, 1.7f, 2.52f), 2.2f, 1.5f, 0);
            Part(s, "Counter", new(-1.6f, 1.0f, 2.75f), new(2.6f, 0.1f, 0.45f), mWood, true);
            Door(s, new(1.9f, 1.3f, 2.52f), 1.0f, 2.1f, 0, mWoodDark);
            Part(s, "Awning", new(0, 3.05f, 3.3f), new(6.4f, 0.1f, 1.9f), mRed, false, new Vector3(18, 0, 0));
            for (int i = 0; i < 4; i++) Part(s, "AwningStripe", new(-2.4f + i * 1.6f, 3.1f, 3.3f), new(0.5f, 0.02f, 1.92f), mLineWhite, false, new Vector3(18, 0, 0));
            Part(s, "SignBoard", new(0, 3.95f, 2.56f), new(5.2f, 0.75f, 0.1f), sign);
            Label(s, "SARI-SARI STORE", new(0, 3.95f, 2.5f), Vector3.zero, 0.42f, Color.white);
            for (int i = 0; i < 3; i++) Part(s, "HangingLamp", new(-2f + i * 2f, 2.7f, 2.9f), new(0.18f, 0.18f, 0.18f), mLamp);
            Part(s, "Crate_A", new(2.6f, 0.45f, 3.3f), new(0.6f, 0.5f, 0.45f), mWoodDark, true);
            Part(s, "Crate_B", new(3.0f, 0.2f, 3.5f), new(0.5f, 0.4f, 0.4f), mWood, true);
            Cyl(s, "WaterJug", new(-2.7f, 0.55f, 3.3f), 0.4f, 0.7f, Mat("JugBlue", new Color(0.2f, 0.5f, 0.85f), 0.5f), true);
            Part(s, "ChipRack", new(-2.9f, 1.2f, 2.65f), new(0.5f, 1.4f, 0.2f), mRed, true);
            Spawn(pBench, s, new(0.5f, 0.2f, 3.9f), 180f);
            Block(s, "Collider", new(0, 1.9f, 0), new(6, 3.8f, 5));
            Spawn(pLight, tLights, new(8f, 0, -84f), -90f);
            KeepRect(14, -80, 10, 12, 1f);
        }

        // ---------------- Houses ----------------

        private static void BuildHouses()
        {
            // style, x, z, yaw (front faces the road), fenceDist (house front -> fence line)
            BuildPlot(0, -44, -28, -90, 5f, "House_W1"); BuildPlot(1, -44, -2, -90, 5f, "House_W2");
            BuildPlot(2, -44, 24, -90, 5f, "House_W3"); BuildPlot(3, -44, 48, -90, 5f, "House_W4");
            BuildPlot(4, 44, -28, 90, 5f, "House_E1"); BuildPlot(0, 44, 48, 90, 5f, "House_E2");
            BuildPlot(1, -30, -65, 0, 3.5f, "House_S1"); BuildPlot(2, 30, -65, 0, 3.5f, "House_S2");
        }

        private static void BuildPlot(int style, float cx, float cz, float yaw, float fenceDist, string name)
        {
            GameObject[] hp = { pHouse0, pHouse1, pHouse2, pHouse3, pHouse4 };
            float[] W = { 12, 10, 11, 8, 14 }, D = { 9, 9, 8, 8, 10 }, doorX = { -1.8f, 2.5f, -1f, 1.6f, 1.8f };
            float driveX = style == 0 ? 4f : style == 4 ? 5.9f : float.NaN;
            bool drive = !float.IsNaN(driveX);
            float w = W[style], d = D[style], front = d / 2, pw = w + 8f;

            Transform plot = Group(name, tHouses, new Vector3(cx, 0, cz)).transform;
            plot.localRotation = Quaternion.Euler(0, yaw, 0);
            var house = (GameObject)PrefabUtility.InstantiatePrefab(hp[style], plot);
            house.transform.localPosition = Vector3.zero;

            if (drive) Part(plot, "Driveway", new(driveX, 0.03f, front + fenceDist / 2f), new(3.4f, 0.06f, fenceDist + 0.2f), mSidewalk, true, null, 2f);
            Part(plot, "Walkway", new(doorX[style], 0.02f, front + fenceDist / 2f), new(1.3f, 0.04f, fenceDist + 0.2f), mPaving, true, null, 2f);

            float fz = front + fenceDist;
            for (float x = -pw / 2f + 1f; x <= pw / 2f - 1f; x += 2f)
            {
                if (Mathf.Abs(x - doorX[style]) < 1.5f) continue;
                if (drive && Mathf.Abs(x - driveX) < 2.4f) continue;
                Spawn(pFence, plot, new(x, 0, fz), 0f);
            }
            foreach (float sx in new[] { -pw / 2f, pw / 2f })
                for (int k = 1; k <= 3; k++) Spawn(pFence, plot, new(sx, 0, fz - k * 2f), 90f);

            for (int i = 0; i < 4; i++)
            {
                float x = -w / 2f + 1.2f + i * (w - 2.4f) / 3f;
                if (Mathf.Abs(x - doorX[style]) < 1.5f || (drive && Mathf.Abs(x - driveX) < 2.4f)) continue;
                Spawn(pBush, plot, new(x, 0, front + 0.9f), 0f);
            }
            Spawn(pFlowerBed, tPlants, plot.TransformPoint(new Vector3(doorX[style] + (doorX[style] > 0 ? -3.2f : 3.2f), 0, front + 1.8f)), yaw);
            KeepRotated(new Vector3(cx, 0, cz), yaw, -pw / 2f - 0.5f, pw / 2f + 0.5f, -front - 3f, fz + 1.5f);
        }

        // ---------------- Street lights & trees ----------------

        private static void BuildStreetLights()
        {
            foreach (RoadDef r in Roads)
                foreach (int side in new[] { -1, 1 })
                {
                    float start = r.start + 12f + (side > 0 ? 14f : 0f);
                    for (float t = start; t < r.end - 8f; t += 28f)
                    {
                        if (r.cross.Any(cc => Mathf.Abs(cc - t) < RW / 2 + 3f)) continue;
                        if (r.eEnd == End.T && r.end - t < RW + 4f) continue;
                        float lat = side * (RW / 2 + SW - 0.45f);
                        Vector3 pos = P(r, t, lat, 0.1f);
                        if (Mathf.Abs(pos.x) < 20f && pos.z > -12f && pos.z < 32f) continue; // plaza has its own lights
                        float yaw = r.alongZ ? -90f * side : (side > 0 ? 180f : 0f);
                        Spawn(pLight, tLights, pos, yaw);
                    }
                }
            // A couple of street signs at the main intersections.
            Spawn(pSign, tDecor, new(7.4f, 0.1f, -53.5f), 90f);
            Spawn(pSign, tDecor, new(-7.4f, 0.1f, 66.5f), -90f);
        }

        private static GameObject RandomTree()
        {
            double v = rng.NextDouble();
            return v < 0.4 ? pMango : v < 0.7 ? pRain : pPalm;
        }

        private static bool Blocked(Vector2 p, float r)
        {
            foreach (Rect k in KeepOut)
                if (p.x > k.xMin - r && p.x < k.xMax + r && p.y > k.yMin - r && p.y < k.yMax + r) return true;
            return false;
        }

        private static bool TreeOk(float x, float z, float minDist, bool ignoreParkKeep = false)
        {
            if (Mathf.Abs(x) > 94f || z > 94f || z < -94f) return false;
            var p = new Vector2(x, z);
            foreach (Rect k in KeepOut)
            {
                if (ignoreParkKeep && Mathf.Approximately(k.center.y, 51f) && Mathf.Approximately(k.width, 70f)) continue;
                if (p.x > k.xMin - 1.5f && p.x < k.xMax + 1.5f && p.y > k.yMin - 1.5f && p.y < k.yMax + 1.5f) return false;
            }
            foreach (Vector2 q in Planted) if ((q - p).sqrMagnitude < minDist * minDist) return false;
            return true;
        }

        private static void PlaceTree(GameObject prefab, float x, float z, float y = 0f)
        {
            GameObject g = Spawn(prefab, tTrees, new(x, y, z), (float)rng.NextDouble() * 360f);
            g.transform.localScale = Vector3.one * (0.85f + (float)rng.NextDouble() * 0.4f);
            Planted.Add(new Vector2(x, z));
        }

        private static void BuildTrees()
        {
            // Perimeter screening just inside the wall, with natural jitter.
            for (float t = -90f; t <= 90f; t += 11f)
                foreach (Vector2 b in new[] { new Vector2(t, 94f), new Vector2(t, -94f), new Vector2(94f, t), new Vector2(-94f, t) })
                {
                    float x = b.x + ((float)rng.NextDouble() - 0.5f) * 3f, z = b.y + ((float)rng.NextDouble() - 0.5f) * 3f;
                    if (TreeOk(x, z, 7f)) PlaceTree(RandomTree(), x, z);
                }
            // Along the roads (outer side of the sidewalks), where no plot or building is in the way.
            foreach (RoadDef r in Roads)
                foreach (int side in new[] { -1, 1 })
                    for (float t = r.start + 6f; t < r.end - 6f; t += 15f)
                    {
                        Vector3 pos = P(r, t + ((float)rng.NextDouble() - 0.5f) * 4f, side * (RW / 2 + SW + 2.2f), 0);
                        if (TreeOk(pos.x, pos.z, 9f)) PlaceTree(RandomTree(), pos.x, pos.z);
                    }
            // Random infill in open areas.
            for (int i = 0; i < 90; i++)
            {
                float x = Mathf.Lerp(-90f, 90f, (float)rng.NextDouble()), z = Mathf.Lerp(-90f, 90f, (float)rng.NextDouble());
                if (TreeOk(x, z, 9f)) PlaceTree(RandomTree(), x, z);
            }
            // Low plants along the open interior.
            for (int i = 0; i < 40; i++)
            {
                float x = Mathf.Lerp(-90f, 90f, (float)rng.NextDouble()), z = Mathf.Lerp(-90f, 90f, (float)rng.NextDouble());
                if (!Blocked(new Vector2(x, z), 0.5f) && Mathf.Abs(x) < 94 && Mathf.Abs(z) < 94)
                    Spawn(pBush, tPlants, new(x, 0, z), (float)rng.NextDouble() * 360f);
            }
            log.AppendLine($"INFO  Trees planted: {Planted.Count} (LOD0/LOD1 + culling).");
        }

        // ---------------- Lighting, skybox, audio ----------------

        private static void SetupLightingAndAudio()
        {
            Light sun = UObj.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(48f, -38f, 0f);
                sun.intensity = 1.25f; sun.color = new Color(1f, 0.96f, 0.88f);
                sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f;
                RenderSettings.sun = sun;
                log.AppendLine("INFO  Sun: soft shadows enabled (was off in Stage 1). Shadow distance/cascades come from your URP asset.");
            }
            else log.AppendLine("WARN  No directional light found.");

            Shader sky = Shader.Find("Skybox/Procedural");
            if (sky != null)
            {
                string path = MatDir + "/VL_Skybox.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(sky);
                    m.SetFloat("_SunSize", 0.045f); m.SetFloat("_AtmosphereThickness", 1.0f); m.SetFloat("_Exposure", 1.25f);
                    m.SetColor("_SkyTint", new Color(0.5f, 0.62f, 0.8f)); m.SetColor("_GroundColor", new Color(0.4f, 0.42f, 0.38f));
                    AssetDatabase.CreateAsset(m, path);
                }
                RenderSettings.skybox = m;
            }
            else log.AppendLine("WARN  'Skybox/Procedural' shader not found; skybox not assigned.");
            RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.ambientIntensity = 1f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0032f; RenderSettings.fogColor = new Color(0.72f, 0.8f, 0.88f);
            DynamicGI.UpdateEnvironment();

            Transform audio = GameObject.Find("Audio").transform;
            AudioSource Src(string n, float blend, float vol, Vector3 pos)
            {
                var g = Group(n, audio, pos); var a = g.AddComponent<AudioSource>();
                a.clip = null; a.loop = true; a.playOnAwake = true; a.spatialBlend = blend; a.volume = vol;
                a.minDistance = 8f; a.maxDistance = 70f; a.rolloffMode = AudioRolloffMode.Linear;
                return a;
            }
            Src("Ambience_Birds", 0f, 0.35f, Vector3.zero); Src("Ambience_Wind", 0f, 0.2f, Vector3.zero);
            Src("Ambience_Neighborhood_Plaza", 1f, 0.4f, new Vector3(0, 2, 10));
            log.AppendLine("INFO  Audio: 3 AudioSources prepared with NO clips (no audio files were invented). Assign royalty-free loops in the Inspector.");
        }

        private static void MarkStatic()
        {
            const StaticEditorFlags f = StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic
                                      | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
            foreach (string root in new[] { "World", "Buildings", "CommunityAreas", "Environment" })
            {
                GameObject g = GameObject.Find(root);
                if (g == null) continue;
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(t.gameObject, f);
            }
        }
    }
}
#endif
