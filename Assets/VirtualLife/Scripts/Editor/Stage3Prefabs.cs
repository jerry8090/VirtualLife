#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using VirtualLife.World;

namespace VirtualLife.EditorTools
{
    public static partial class VirtualLifeStage3Builder
    {
        private static Material mAsphalt, mSidewalk, mCurb, mGrass, mPaving, mRoofTerra, mRoofDark, mWood, mWoodDark, mStone,
            mWhite, mCream, mBeige, mGray, mDarkGray, mYellow, mWall, mGlass, mFrame, mMetal, mLineWhite, mLineYellow,
            mFoliA, mFoliB, mFoliC, mTrunk, mSoil, mFlowerR, mFlowerY, mFlowerP, mLamp, mSignGreen, mCourt, mCourtKey,
            mRed, mOrange, mRubber;

        private static GameObject pHouse0, pHouse1, pHouse2, pHouse3, pHouse4, pLight, pBench, pBin, pSign, pFence, pBush,
            pFlowerBed, pMango, pPalm, pRain, pHoop, pBollard, pRoadSection, pSidewalkSection;

        private static float Frac(float x) => x - Mathf.Floor(x);

        // ---------------- Textures & materials ----------------

        private static void InitMaterials()
        {
            TexPair("Asphalt", (u, v) => Fbm(u, v, 11, 16), new Color(0.12f, 0.12f, 0.13f), new Color(0.3f, 0.3f, 0.31f), 3f);
            TexPair("Concrete", (u, v) => Fbm(u, v, 3, 6), new Color(0.6f, 0.6f, 0.58f), new Color(0.84f, 0.84f, 0.82f), 2f);
            TexPair("Grass", (u, v) => Fbm(u, v, 5, 16), new Color(0.16f, 0.32f, 0.09f), new Color(0.38f, 0.55f, 0.2f), 2f);
            TexPair("Paving", (u, v) =>
            {
                float fu = Frac(u * 4f), fv = Frac(v * 4f);
                bool line = fu < 0.03f || fv < 0.03f;
                return line ? 0.02f : 0.4f + 0.6f * Fbm(u, v, 7, 8);
            }, new Color(0.45f, 0.4f, 0.36f), new Color(0.78f, 0.72f, 0.66f), 2.5f);
            TexPair("Roof", (u, v) => Mathf.Lerp(Frac(v * 10f), Fbm(u, v, 9, 16), 0.25f), new Color(0.5f, 0.5f, 0.5f), Color.white, 3f);
            TexPair("Wood", (u, v) => 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 2f * 10f + 6f * Fbm(u, v, 13, 4)), new Color(0.6f, 0.6f, 0.6f), Color.white, 2f);
            TexPair("Stone", (u, v) => Fbm(u, v, 17, 4), new Color(0.5f, 0.5f, 0.5f), new Color(0.95f, 0.95f, 0.95f), 3f);
            TexPair("Stucco", (u, v) => Fbm(u, v, 19, 32), new Color(0.84f, 0.84f, 0.84f), Color.white, 1.2f);

            mAsphalt = Mat("Asphalt", Color.white, 0.2f, 0f, "Asphalt");
            mSidewalk = Mat("Sidewalk", new Color(0.95f, 0.95f, 0.93f), 0.1f, 0f, "Concrete");
            mCurb = Mat("Curb", new Color(0.78f, 0.78f, 0.76f), 0.1f, 0f, "Concrete");
            mGrass = Mat("Grass", Color.white, 0.05f, 0f, "Grass");
            mPaving = Mat("Paving", new Color(0.95f, 0.88f, 0.8f), 0.12f, 0f, "Paving");
            mRoofTerra = Mat("RoofTerracotta", new Color(0.66f, 0.28f, 0.17f), 0.25f, 0f, "Roof");
            mRoofDark = Mat("RoofSlate", new Color(0.24f, 0.25f, 0.28f), 0.3f, 0f, "Roof");
            mWood = Mat("Wood", new Color(0.8f, 0.55f, 0.32f), 0.25f, 0f, "Wood");
            mWoodDark = Mat("WoodDark", new Color(0.4f, 0.25f, 0.15f), 0.25f, 0f, "Wood");
            mStone = Mat("Stone", new Color(0.72f, 0.7f, 0.66f), 0.15f, 0f, "Stone");
            mWhite = Mat("PaintWhite", new Color(0.93f, 0.93f, 0.91f), 0.15f, 0f, "Stucco");
            mCream = Mat("PaintCream", new Color(0.93f, 0.86f, 0.7f), 0.15f, 0f, "Stucco");
            mBeige = Mat("PaintBeige", new Color(0.82f, 0.72f, 0.58f), 0.15f, 0f, "Stucco");
            mGray = Mat("PaintGray", new Color(0.56f, 0.58f, 0.61f), 0.15f, 0f, "Stucco");
            mDarkGray = Mat("PaintDarkGray", new Color(0.26f, 0.27f, 0.29f), 0.2f, 0f, "Stucco");
            mYellow = Mat("PaintYellow", new Color(0.95f, 0.8f, 0.47f), 0.15f, 0f, "Stucco");
            mWall = Mat("BoundaryWall", new Color(0.86f, 0.83f, 0.77f), 0.1f, 0f, "Stucco");
            mGlass = Mat("Glass", new Color(0.26f, 0.38f, 0.48f), 0.92f, 0.3f);
            mFrame = Mat("MetalFrame", new Color(0.12f, 0.12f, 0.13f), 0.4f, 0.6f);
            mMetal = Mat("Metal", new Color(0.5f, 0.5f, 0.52f), 0.5f, 0.8f);
            mLineWhite = Mat("LineWhite", new Color(0.95f, 0.95f, 0.95f), 0.2f);
            mLineYellow = Mat("LineYellow", new Color(0.95f, 0.75f, 0.1f), 0.2f);
            mFoliA = Mat("FoliageA", new Color(0.2f, 0.46f, 0.15f), 0.05f, 0f, "Stucco");
            mFoliB = Mat("FoliageB", new Color(0.3f, 0.53f, 0.18f), 0.05f, 0f, "Stucco");
            mFoliC = Mat("FoliageC", new Color(0.14f, 0.38f, 0.2f), 0.05f, 0f, "Stucco");
            mTrunk = Mat("Trunk", new Color(0.42f, 0.3f, 0.2f), 0.1f, 0f, "Wood");
            mSoil = Mat("Soil", new Color(0.25f, 0.17f, 0.1f), 0.05f, 0f, "Stucco");
            mFlowerR = Mat("FlowerRed", new Color(0.85f, 0.15f, 0.2f), 0.2f);
            mFlowerY = Mat("FlowerYellow", new Color(0.95f, 0.8f, 0.1f), 0.2f);
            mFlowerP = Mat("FlowerPink", new Color(0.9f, 0.4f, 0.6f), 0.2f);
            mLamp = Mat("LampEmissive", new Color(0.95f, 0.92f, 0.8f), 0.5f, 0f, null, 0.6f, true);
            mSignGreen = Mat("SignGreen", new Color(0.05f, 0.4f, 0.25f), 0.3f);
            mCourt = Mat("CourtBlue", new Color(0.12f, 0.32f, 0.55f), 0.25f, 0f, "Concrete");
            mCourtKey = Mat("CourtKey", new Color(0.72f, 0.3f, 0.16f), 0.25f, 0f, "Concrete");
            mRed = Mat("AwningRed", new Color(0.75f, 0.12f, 0.1f), 0.2f);
            mOrange = Mat("RimOrange", new Color(0.95f, 0.45f, 0.1f), 0.3f);
            mRubber = Mat("Rubber", new Color(0.08f, 0.08f, 0.08f), 0.2f);
        }

        // ---------------- House helpers ----------------

        private static void Win(Transform p, Vector3 pos, float w, float h, float yaw)
        {
            GameObject g = Group("Window", p, pos);
            g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            Part(g.transform, "Frame", Vector3.zero, new Vector3(w + 0.16f, h + 0.16f, 0.1f), mFrame);
            Part(g.transform, "Glass", new Vector3(0, 0, 0.03f), new Vector3(w, h, 0.08f), mGlass);
        }

        private static void Door(Transform p, Vector3 pos, float w, float h, float yaw, Material m)
        {
            GameObject g = Group("Door", p, pos);
            g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            Part(g.transform, "Frame", Vector3.zero, new Vector3(w + 0.2f, h + 0.1f, 0.08f), mFrame);
            Part(g.transform, "Panel", new Vector3(0, 0, 0.03f), new Vector3(w, h, 0.1f), m);
        }

        private static void WallLamp(Transform p, Vector3 pos, float yaw)
        {
            GameObject g = Part(p, "WallLamp", pos, new Vector3(0.25f, 0.18f, 0.12f), mLamp);
            g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
        }

        private static void PrismPart(Transform p, string name, Vector3 pos, float baseW, float rise, float thick, Material m, float yaw)
        {
            var g = new GameObject(name);
            g.transform.SetParent(p, false);
            g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            g.AddComponent<MeshFilter>().sharedMesh = PrismMesh(baseW, rise, thick, 2f);
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
        }

        /// <summary>Gable roof with overhang. Ridge runs along X, or along Z if ridgeAlongZ (then w/d are the house's real w/d).</summary>
        private static void GableRoof(Transform p, float eaveY, float w, float d, float rise, float ohSide, float ohEnd,
                                      Material roof, Material wall, bool ridgeAlongZ)
        {
            GameObject c = Group("Roof", p, new Vector3(0, eaveY, 0));
            if (ridgeAlongZ) { (w, d) = (d, w); c.transform.localRotation = Quaternion.Euler(0, 90, 0); }
            float a = Mathf.Atan2(rise, d * 0.5f), tan = Mathf.Tan(a);
            float len = (d * 0.5f + ohSide) / Mathf.Cos(a);
            float midZ = (d * 0.5f + ohSide) * 0.5f, midY = (rise - ohSide * tan) * 0.5f + 0.09f;
            float deg = a * Mathf.Rad2Deg;
            Part(c.transform, "RoofSlab_A", new Vector3(0, midY, midZ), new Vector3(w + 2 * ohEnd, 0.18f, len), roof, false, new Vector3(deg, 0, 0), 1.5f);
            Part(c.transform, "RoofSlab_B", new Vector3(0, midY, -midZ), new Vector3(w + 2 * ohEnd, 0.18f, len), roof, false, new Vector3(-deg, 0, 0), 1.5f);
            Part(c.transform, "Ridge", new Vector3(0, rise + 0.1f, 0), new Vector3(w + 2 * ohEnd, 0.14f, 0.45f), roof, false, null, 1.5f);
            PrismPart(c.transform, "GableEnd_A", new Vector3(w * 0.5f - 0.15f, 0, 0), d, rise, 0.3f, wall, 90);
            PrismPart(c.transform, "GableEnd_B", new Vector3(-w * 0.5f + 0.15f, 0, 0), d, rise, 0.3f, wall, 90);
        }

        // style: 0 modern minimalist, 1 contemporary 2-storey, 2 modern tropical, 3 compact family, 4 premium
        private static GameObject BuildHouse(int style)
        {
            var r = new GameObject("house");
            Transform t = r.transform;
            switch (style)
            {
                case 0:
                    Part(t, "Plinth", new(0, 0.1f, 0), new(12.4f, 0.2f, 9.4f), mSidewalk);
                    Part(t, "GroundFloor", new(0, 1.75f, 0), new(12, 3.1f, 9), mWhite);
                    Part(t, "RoofSlabLower", new(0, 3.4f, 0), new(12.6f, 0.2f, 9.6f), mDarkGray);
                    Part(t, "UpperFloor", new(-1.2f, 5f, -0.5f), new(8, 3, 7.5f), mGray);
                    Part(t, "RoofSlabUpper", new(-1.2f, 6.62f, -0.5f), new(8.8f, 0.24f, 8.3f), mDarkGray);
                    Part(t, "WoodAccent", new(-4.2f, 1.75f, 4.55f), new(2.6f, 3f, 0.12f), mWood);
                    Door(t, new(-1.8f, 1.3f, 4.53f), 1.1f, 2.2f, 0, mWoodDark);
                    Win(t, new(0.9f, 1.8f, 4.52f), 2.2f, 1.7f, 0);
                    Part(t, "GarageDoor", new(4, 1.4f, 4.53f), new(3.6f, 2.4f, 0.08f), mDarkGray);
                    Win(t, new(-3.4f, 5f, 3.27f), 2.2f, 1.8f, 0); Win(t, new(0.6f, 5f, 3.27f), 2.2f, 1.8f, 0);
                    Win(t, new(6.02f, 2f, 0), 1.8f, 1.5f, 90); Win(t, new(-6.02f, 2f, 0), 1.8f, 1.5f, -90);
                    Win(t, new(0, 2f, -4.52f), 2.4f, 1.5f, 180);
                    WallLamp(t, new(-0.4f, 2.3f, 4.55f), 0);
                    Block(t, "Collider", new(0, 3.4f, 0), new(12, 6.8f, 9));
                    break;
                case 1:
                    Part(t, "Plinth", new(0, 0.1f, 0), new(10.4f, 0.2f, 9.4f), mSidewalk);
                    Part(t, "Walls", new(0, 3.3f, 0), new(10, 6.2f, 9), mCream);
                    Part(t, "AccentBand", new(0, 3.4f, 4.53f), new(10.05f, 0.25f, 0.08f), mWhite);
                    GableRoof(t, 6.4f, 10, 9, 2.4f, 0.7f, 0.6f, mRoofTerra, mCream, false);
                    Part(t, "BalconySlab", new(-2.5f, 3.4f, 5.2f), new(4, 0.18f, 1.4f), mWhite);
                    Part(t, "BalconyGlass", new(-2.5f, 4.0f, 5.85f), new(4, 0.9f, 0.05f), mGlass);
                    Part(t, "PorchCanopy", new(2.5f, 2.9f, 5.3f), new(3, 0.15f, 1.6f), mDarkGray);
                    Part(t, "PorchPostL", new(1.1f, 1.45f, 5.95f), new(0.1f, 2.9f, 0.1f), mFrame);
                    Part(t, "PorchPostR", new(3.9f, 1.45f, 5.95f), new(0.1f, 2.9f, 0.1f), mFrame);
                    Door(t, new(2.5f, 1.3f, 4.53f), 1.1f, 2.2f, 0, mWoodDark);
                    Win(t, new(-3.2f, 1.8f, 4.52f), 1.8f, 1.4f, 0); Win(t, new(-0.4f, 1.8f, 4.52f), 1.4f, 1.4f, 0);
                    Win(t, new(0.8f, 5.2f, 4.52f), 1.4f, 1.4f, 0); Win(t, new(3.4f, 5.2f, 4.52f), 1.4f, 1.4f, 0);
                    Door(t, new(-2.5f, 5.0f, 4.53f), 1.8f, 2.1f, 0, mGlass);
                    Win(t, new(5.02f, 2f, 0), 1.4f, 1.4f, 90); Win(t, new(5.02f, 5f, 0), 1.4f, 1.4f, 90);
                    Win(t, new(-5.02f, 2f, 0), 1.4f, 1.4f, -90); Win(t, new(-5.02f, 5f, 0), 1.4f, 1.4f, -90);
                    Win(t, new(0, 2f, -4.52f), 1.6f, 1.4f, 180); Win(t, new(0, 5f, -4.52f), 1.6f, 1.4f, 180);
                    WallLamp(t, new(1.3f, 2.2f, 4.55f), 0);
                    Block(t, "Collider", new(0, 3.4f, 0.3f), new(10, 6.8f, 9.6f));
                    break;
                case 2:
                    Part(t, "Plinth", new(0, 0.1f, 0), new(11.4f, 0.2f, 8.4f), mSidewalk);
                    Part(t, "Walls", new(0, 1.8f, 0), new(11, 3.2f, 8), mYellow);
                    Part(t, "PorchDeck", new(-1f, 0.1f, 5.2f), new(6.5f, 0.2f, 2.4f), mSidewalk);
                    GableRoof(t, 3.4f, 11, 8, 1.9f, 1.5f, 0.8f, mRoofTerra, mYellow, false);
                    foreach (float cx in new[] { -3.8f, -1f, 1.8f })
                        Cyl(t, "Column", new(cx, 1.7f, 6.1f), 0.25f, 3.2f, mWood, true);
                    Part(t, "LouverPanel", new(3.6f, 1.8f, 4.04f), new(2.6f, 2f, 0.1f), mWood);
                    Door(t, new(-1f, 1.3f, 4.03f), 1.2f, 2.2f, 0, mWoodDark);
                    Win(t, new(-3.6f, 1.9f, 4.02f), 1.8f, 1.5f, 0);
                    Win(t, new(5.52f, 1.9f, 0), 1.6f, 1.4f, 90); Win(t, new(-5.52f, 1.9f, 0), 1.6f, 1.4f, -90);
                    Win(t, new(0, 1.9f, -4.02f), 2.4f, 1.4f, 180);
                    WallLamp(t, new(1.0f, 2.3f, 4.05f), 0);
                    Block(t, "Collider", new(0, 2.2f, 0.4f), new(11, 4.4f, 8.8f));
                    break;
                case 3:
                    Part(t, "Plinth", new(0, 0.1f, 0), new(8.4f, 0.2f, 8.4f), mSidewalk);
                    Part(t, "Walls", new(0, 1.8f, 0), new(8, 3.2f, 8), mBeige);
                    GableRoof(t, 3.4f, 8, 8, 2.0f, 0.6f, 0.6f, mRoofTerra, mBeige, true);
                    Part(t, "PorchCanopy", new(1.6f, 2.8f, 4.9f), new(3, 0.12f, 1.6f), mWhite);
                    Part(t, "PostL", new(0.3f, 1.4f, 5.6f), new(0.14f, 2.8f, 0.14f), mWhite);
                    Part(t, "PostR", new(2.9f, 1.4f, 5.6f), new(0.14f, 2.8f, 0.14f), mWhite);
                    Door(t, new(1.6f, 1.3f, 4.03f), 1.0f, 2.2f, 0, mWoodDark);
                    Win(t, new(-2.2f, 1.9f, 4.02f), 1.6f, 1.4f, 0);
                    Win(t, new(4.02f, 1.9f, 0), 1.4f, 1.3f, 90); Win(t, new(-4.02f, 1.9f, 0), 1.4f, 1.3f, -90);
                    Win(t, new(0, 1.9f, -4.02f), 1.6f, 1.3f, 180);
                    WallLamp(t, new(0.4f, 2.2f, 4.05f), 0);
                    Block(t, "Collider", new(0, 3.2f, 0.2f), new(8.2f, 6.4f, 8.4f));
                    break;
                default:
                    Part(t, "Plinth", new(0, 0.1f, 0), new(14.4f, 0.2f, 10.4f), mSidewalk);
                    Part(t, "GroundFloor", new(0, 1.85f, 0), new(14, 3.3f, 10), mWhite);
                    Part(t, "RoofSlabLower", new(0, 3.62f, 0), new(14.6f, 0.24f, 10.6f), mRoofDark);
                    Part(t, "UpperVolume", new(1.2f, 5.25f, -0.5f), new(10, 3f, 8), mDarkGray);
                    Part(t, "RoofSlabUpper", new(1.2f, 6.9f, -0.5f), new(11.4f, 0.3f, 9.4f), mRoofDark);
                    Part(t, "StoneColumn", new(-5.2f, 3.4f, 5.12f), new(1.6f, 6.8f, 0.4f), mStone);
                    Part(t, "GlassFacade", new(-1.5f, 1.8f, 5.03f), new(4, 2.6f, 0.08f), mGlass);
                    Door(t, new(1.8f, 1.3f, 5.03f), 1.3f, 2.3f, 0, mWoodDark);
                    Part(t, "GarageDoorA", new(4.8f, 1.45f, 5.03f), new(2.2f, 2.5f, 0.08f), mGray);
                    Part(t, "GarageDoorB", new(7f, 1.45f, 5.03f), new(2f, 2.5f, 0.08f), mGray);
                    Part(t, "BalconyGlass", new(1.2f, 4.3f, 4.5f), new(7, 0.9f, 0.05f), mGlass);
                    Part(t, "BalconySlab", new(1.2f, 3.8f, 4.2f), new(7, 0.2f, 1.6f), mWhite);
                    Win(t, new(-0.5f, 5.3f, 3.52f), 2.6f, 1.8f, 0); Win(t, new(3.6f, 5.3f, 3.52f), 2.6f, 1.8f, 0);
                    Win(t, new(7.02f, 1.9f, 0), 2f, 1.5f, 90); Win(t, new(-7.02f, 1.9f, 0), 2f, 1.5f, -90);
                    Win(t, new(0, 2f, -5.02f), 3f, 1.6f, 180); Win(t, new(0, 5.2f, -4.52f), 3f, 1.6f, 180);
                    WallLamp(t, new(0.3f, 2.4f, 5.05f), 0);
                    Block(t, "Collider", new(0.4f, 3.5f, 0), new(14, 7f, 10.4f));
                    break;
            }
            return r;
        }

        // ---------------- Props ----------------

        private static GameObject BuildStreetLight()
        {
            var r = new GameObject("streetlight");
            Cyl(r.transform, "Pole", new(0, 3f, 0), 0.16f, 6f, mDarkGray, true);
            Part(r.transform, "Arm", new(0, 5.95f, 0.7f), new(0.1f, 0.1f, 1.5f), mDarkGray);
            GameObject head = Part(r.transform, "Head", new(0, 5.88f, 1.35f), new(0.35f, 0.12f, 0.7f), mLamp);
            var lg = new GameObject("Spot");
            lg.transform.SetParent(r.transform, false);
            lg.transform.localPosition = new Vector3(0, 5.8f, 1.35f);
            lg.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var l = lg.AddComponent<Light>();
            l.type = LightType.Spot; l.range = 14f; l.spotAngle = 110f; l.intensity = 3f; l.color = new Color(1f, 0.86f, 0.6f);
            l.shadows = LightShadows.None; l.enabled = false; // OFF until a future night cycle
            var sl = r.AddComponent<StreetLight>();
            VirtualLifeStage1Setup.SetRef(sl, "lamp", l);
            VirtualLifeStage1Setup.SetRef(sl, "lampHead", head.GetComponent<Renderer>());
            return r;
        }

        private static GameObject BuildBench()
        {
            var r = new GameObject("bench"); Transform t = r.transform;
            Part(t, "Seat", new(0, 0.45f, 0), new(1.8f, 0.06f, 0.45f), mWood);
            Part(t, "Back", new(0, 0.75f, -0.2f), new(1.8f, 0.4f, 0.05f), mWood, false, new Vector3(-12, 0, 0));
            Part(t, "LegL", new(-0.8f, 0.22f, 0), new(0.06f, 0.44f, 0.4f), mFrame);
            Part(t, "LegR", new(0.8f, 0.22f, 0), new(0.06f, 0.44f, 0.4f), mFrame);
            Block(t, "Collider", new(0, 0.45f, -0.05f), new(1.8f, 0.9f, 0.55f));
            return r;
        }

        private static GameObject BuildBin()
        {
            var r = new GameObject("bin");
            Cyl(r.transform, "Body", new(0, 0.4f, 0), 0.5f, 0.8f, Mat("BinGreen", new Color(0.1f, 0.4f, 0.2f), 0.3f), true);
            Cyl(r.transform, "Lid", new(0, 0.83f, 0), 0.56f, 0.06f, mDarkGray);
            return r;
        }

        private static GameObject BuildSign()
        {
            var r = new GameObject("sign");
            Cyl(r.transform, "Pole", new(0, 1.3f, 0), 0.08f, 2.6f, mMetal, true);
            Part(r.transform, "Plate", new(0, 2.4f, 0), new(1.0f, 0.22f, 0.03f), mSignGreen);
            Label(r.transform, "COMMUNITY RD", new(0, 2.4f, -0.025f), Vector3.zero, 0.12f, Color.white);
            Label(r.transform, "COMMUNITY RD", new(0, 2.4f, 0.025f), new Vector3(0, 180, 0), 0.12f, Color.white);
            return r;
        }

        private static GameObject BuildFence()
        {
            var r = new GameObject("fence"); Transform t = r.transform;
            Part(t, "Post", new(-0.95f, 0.55f, 0), new(0.1f, 1.1f, 0.1f), mWhite);
            Part(t, "Rail_Top", new(0, 0.95f, 0), new(2f, 0.1f, 0.04f), mWhite);
            Part(t, "Rail_Mid", new(0, 0.6f, 0), new(2f, 0.1f, 0.04f), mWhite);
            Part(t, "Rail_Low", new(0, 0.25f, 0), new(2f, 0.1f, 0.04f), mWhite);
            Block(t, "Collider", new(0, 0.55f, 0), new(2f, 1.1f, 0.1f));
            return r;
        }

        private static GameObject BuildBush()
        {
            var r = new GameObject("bush");
            Ball(r.transform, "A", new(0, 0.45f, 0), new(1.2f, 0.9f, 1.2f), mFoliA);
            Ball(r.transform, "B", new(0.5f, 0.38f, 0.2f), new(0.9f, 0.75f, 0.9f), mFoliB);
            Ball(r.transform, "C", new(-0.45f, 0.35f, -0.2f), new(0.85f, 0.7f, 0.85f), mFoliC);
            return r;
        }

        private static GameObject BuildFlowerBed()
        {
            var r = new GameObject("flowerbed"); Transform t = r.transform;
            Part(t, "Soil", new(0, 0.15f, 0), new(2f, 0.3f, 1f), mSoil, true);
            Part(t, "Edge", new(0, 0.2f, 0), new(2.2f, 0.18f, 1.2f), mStone, false);
            Material[] fm = { mFlowerR, mFlowerY, mFlowerP };
            for (int i = 0; i < 7; i++)
                Ball(t, "Flower", new(-0.8f + i * 0.27f, 0.42f, (i % 2 == 0 ? 0.2f : -0.2f)), new(0.28f, 0.22f, 0.28f), fm[i % 3]);
            Ball(t, "Leaf", new(0, 0.36f, 0), new(1.7f, 0.2f, 0.7f), mFoliA);
            return r;
        }

        private static GameObject BuildBollard()
        {
            var r = new GameObject("gardenlight");
            Cyl(r.transform, "Post", new(0, 0.45f, 0), 0.12f, 0.9f, mDarkGray, true);
            GameObject head = Ball(r.transform, "Head", new(0, 0.95f, 0), new(0.28f, 0.28f, 0.28f), mLamp);
            VirtualLifeStage1Setup.SetRef(r.AddComponent<StreetLight>(), "lampHead", head.GetComponent<Renderer>());
            return r;
        }

        private static GameObject BuildHoop()
        {
            var r = new GameObject("hoop"); Transform t = r.transform;
            Cyl(t, "Pole", new(0, 1.7f, -1.3f), 0.2f, 3.4f, mDarkGray, true);
            Part(t, "Arm", new(0, 3.3f, -0.65f), new(0.1f, 0.1f, 1.3f), mDarkGray);
            Part(t, "Backboard", new(0, 3.3f, 0), new(1.8f, 1.05f, 0.06f), mGlass);
            Part(t, "BackboardFrame", new(0, 3.3f, -0.04f), new(1.86f, 1.11f, 0.03f), mWhite);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                Part(t, "Rim", new(Mathf.Cos(a) * 0.23f, 3.05f, 0.45f + Mathf.Sin(a) * 0.23f), new(0.12f, 0.03f, 0.05f), mOrange, false, new Vector3(0, -a * Mathf.Rad2Deg + 90f, 0));
            }
            return r;
        }

        private static GameObject BuildTree(string kind)
        {
            var r = new GameObject("tree");
            Transform l0 = Group("LOD0", r.transform).transform, l1 = Group("LOD1", r.transform).transform;
            var cc = r.AddComponent<CapsuleCollider>();
            cc.radius = 0.3f; cc.center = new Vector3(0, 1.6f, 0); cc.height = 3.2f;
            if (kind == "Mango")
            {
                Cyl(l0, "Trunk", new(0, 1.6f, 0), 0.5f, 3.2f, mTrunk);
                Ball(l0, "C1", new(0, 4.4f, 0), new(5f, 3.6f, 5f), mFoliA);
                Ball(l0, "C2", new(1.2f, 3.9f, 0.6f), new(3.6f, 3f, 3.6f), mFoliB);
                Ball(l0, "C3", new(-1.1f, 4.0f, -0.8f), new(3.8f, 3f, 3.8f), mFoliC);
                Cyl(l1, "Trunk", new(0, 1.6f, 0), 0.5f, 3.2f, mTrunk);
                Ball(l1, "Canopy", new(0, 4.2f, 0), new(5.8f, 4f, 5.8f), mFoliA);
            }
            else if (kind == "Palm")
            {
                cc.height = 7f; cc.center = new Vector3(0, 3.5f, 0); cc.radius = 0.22f;
                Cyl(l0, "Trunk", new(0, 3.5f, 0), 0.38f, 7f, mTrunk);
                for (int i = 0; i < 9; i++)
                {
                    float yaw = i * 40f, rad = yaw * Mathf.Deg2Rad;
                    Vector3 dir = new(Mathf.Sin(rad), 0, Mathf.Cos(rad));
                    Part(l0, "Frond", new Vector3(0, 7.1f, 0) + dir * 1.45f + Vector3.down * 0.35f, new(0.55f, 0.05f, 3.2f), mFoliC, false, new Vector3(25f, yaw, 0), 1f);
                }
                for (int i = 0; i < 3; i++) Ball(l0, "Coconut", new(0.25f * Mathf.Cos(i * 2.1f), 6.8f, 0.25f * Mathf.Sin(i * 2.1f)), new(0.3f, 0.3f, 0.3f), mTrunk);
                Cyl(l1, "Trunk", new(0, 3.5f, 0), 0.38f, 7f, mTrunk);
                Ball(l1, "Crown", new(0, 7.1f, 0), new(4.5f, 0.9f, 4.5f), mFoliC);
            }
            else
            {
                cc.height = 3.6f; cc.center = new Vector3(0, 1.8f, 0);
                Cyl(l0, "Trunk", new(0, 1.8f, 0), 0.6f, 3.6f, mTrunk);
                Ball(l0, "C1", new(0, 5.8f, 0), new(8f, 3f, 8f), mFoliA);
                Ball(l0, "C2", new(1f, 6.9f, 0.5f), new(5.5f, 2.4f, 5.5f), mFoliB);
                Cyl(l1, "Trunk", new(0, 1.8f, 0), 0.6f, 3.6f, mTrunk);
                Ball(l1, "Canopy", new(0, 6f, 0), new(8f, 3.6f, 8f), mFoliA);
            }
            var lod = r.AddComponent<LODGroup>();
            lod.SetLODs(new[] { new LOD(0.15f, l0.GetComponentsInChildren<Renderer>()), new LOD(0.035f, l1.GetComponentsInChildren<Renderer>()) });
            lod.RecalculateBounds();
            return r;
        }

        private static void BuildPrefabs()
        {
            pHouse0 = Prefab(BuildingPrefabDir, "House_ModernMinimalist", () => BuildHouse(0));
            pHouse1 = Prefab(BuildingPrefabDir, "House_Contemporary2Story", () => BuildHouse(1));
            pHouse2 = Prefab(BuildingPrefabDir, "House_ModernTropical", () => BuildHouse(2));
            pHouse3 = Prefab(BuildingPrefabDir, "House_CompactFamily", () => BuildHouse(3));
            pHouse4 = Prefab(BuildingPrefabDir, "House_PremiumResidential", () => BuildHouse(4));
            pLight = Prefab(EnvPrefabDir, "StreetLight", BuildStreetLight);
            pBench = Prefab(EnvPrefabDir, "Bench", BuildBench);
            pBin = Prefab(EnvPrefabDir, "TrashBin", BuildBin);
            pSign = Prefab(EnvPrefabDir, "StreetSign", BuildSign);
            pFence = Prefab(EnvPrefabDir, "Fence_2m", BuildFence);
            pBush = Prefab(EnvPrefabDir, "Bush", BuildBush);
            pFlowerBed = Prefab(EnvPrefabDir, "FlowerBed", BuildFlowerBed);
            pBollard = Prefab(EnvPrefabDir, "GardenLight", BuildBollard);
            pHoop = Prefab(EnvPrefabDir, "BasketballHoop", BuildHoop);
            pMango = Prefab(EnvPrefabDir, "Tree_Mango", () => BuildTree("Mango"));
            pPalm = Prefab(EnvPrefabDir, "Tree_Palm", () => BuildTree("Palm"));
            pRain = Prefab(EnvPrefabDir, "Tree_RainTree", () => BuildTree("Rain"));
            pRoadSection = Prefab(EnvPrefabDir, "RoadSection_10m", () =>
            {
                var r = new GameObject("road");
                Part(r.transform, "Asphalt", new(0, 0.02f, 0), new(8, 0.04f, 10), mAsphalt, true, null, 4f);
                Part(r.transform, "CenterLine", new(0, 0.045f, 0), new(0.15f, 0.01f, 3f), mLineYellow);
                return r;
            });
            pSidewalkSection = Prefab(EnvPrefabDir, "SidewalkSection_10m", () =>
            {
                var r = new GameObject("sidewalk");
                Part(r.transform, "Curb", new(0, 0.08f, 0), new(0.2f, 0.16f, 10), mCurb, true);
                Part(r.transform, "Walk", new(1.1f, 0.075f, 0), new(1.8f, 0.15f, 10), mSidewalk, true, null, 2f);
                return r;
            });
        }
    }
}
#endif
