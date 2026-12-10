using DragonRecipe.Care;
using UnityEngine;

namespace DragonRecipe.Hostile
{
    /// <summary>
    /// 네임드마다 생김새에 맞는 거처 (R-402, 시안 Docs/NamedLairs에서 사용자가 고른 것). 모두 거처 가운데(땅) 기준, +z가 앞(둥지 쪽).
    /// 한 거처는 메시 한 덩어리(LairMesh, 재질별 서브메시) + 빛나는 수정·점광원 몇 개.
    /// </summary>
    public static partial class NamedLair
    {
        static Material M(Color c) => DragonRecipe.Core.TintCache.Get(NamedLook.Mat, c);

        static Material _water;

        /// <summary>매끈하게 하늘을 비추는 웅덩이 물</summary>
        static Material Water
        {
            get
            {
                if (_water) return _water;
                _water = new Material(NamedLook.Mat) { name = "LairWater", color = new Color(0.16f, 0.34f, 0.44f) };
                if (_water.HasProperty("_Smoothness")) _water.SetFloat("_Smoothness", 0.92f);
                if (_water.HasProperty("_Metallic")) _water.SetFloat("_Metallic", 0.1f);
                return _water;
            }
        }

        static System.Random Rng(NamedSpecies sp) => new System.Random(sp.id.GetHashCode() & 0x7fffffff);

        static Vector3 Ring(float angleDeg, float r, float y = 0f)
        {
            float a = angleDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
        }

        /// <summary>둘레에 흩어진 바위</summary>
        static void Boulders(LairMesh b, System.Random rng, float ring, int count, int seed, Material side, Material top, float min = 0.8f, float max = 2.2f)
        {
            for (int i = 0; i < count; i++)
            {
                float s = min + (float)rng.NextDouble() * (max - min);
                var at = Ring((float)rng.NextDouble() * 360f, ring * (0.75f + (float)rng.NextDouble() * 0.5f), s * 0.2f);
                b.Lump(at, new Vector3(s, s * 0.65f, s * 0.85f), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), seed + i, 0.3f, side, top, 0.5f, -0.3f);
            }
        }

        /// <summary>빛나는 수정 무더기 (가운데 큰 것 + 둘레 기운 것)</summary>
        static void Crystals(Transform root, Vector3 at, int count, float size, Color c, System.Random rng)
        {
            var glow = NamedLook.Glow(c);
            var mesh = CrystalMesh();
            for (int i = 0; i < count; i++)
            {
                float a = (float)rng.NextDouble() * 360f;
                var off = i == 0 ? Vector3.zero : Ring(a, size * (0.4f + (float)rng.NextDouble() * 0.6f));
                float h = size * (i == 0 ? 3.2f : 1.4f + (float)rng.NextDouble() * 1.6f);
                float w = size * (i == 0 ? 0.75f : 0.4f + (float)rng.NextDouble() * 0.3f);
                var rot = Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(i == 0 ? 0f : 15f + (float)rng.NextDouble() * 30f, 0f, 0f);
                Piece(root, "Crystal", mesh, at + off + Vector3.down * 0.2f, rot, new Vector3(w, h, w), glow, null, shadows: false);
            }
        }

        static void Lamp(Transform root, Vector3 at, Color c, float range, float intensity)
        {
            var light = new GameObject("LairLight").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.transform.localPosition = at;
            light.type = LightType.Point;
            light.color = c;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
        }

        /// <summary>바닥·몸돌·주두가 있는 돌기둥 단면</summary>
        static Vector2[] ColumnProfile(float h, float r)
        {
            return new[]
            {
                new Vector2(r * 1.45f, 0f), new Vector2(r * 1.45f, r * 0.5f), new Vector2(r * 1.15f, r * 0.75f), new Vector2(r, r * 1.1f),
                new Vector2(r * 0.94f, h * 0.5f), new Vector2(r * 0.92f, h - r * 1.2f), new Vector2(r * 1.2f, h - r * 0.8f),
                new Vector2(r * 1.55f, h - r * 0.35f), new Vector2(r * 1.55f, h), new Vector2(r * 0.3f, h + 0.02f)
            };
        }

        // ───────── ① 돌깃 코카트리스: 돌이 된 숲 가운데 바위 단 위 큰 둥지 ─────────

        static void PetrifiedNest(NamedSpecies sp, Transform root)
        {
            var rng = Rng(sp);
            var b = new LairMesh();
            var stone = M(new Color(0.56f, 0.53f, 0.48f));
            var grass = M(new Color(0.42f, 0.56f, 0.26f));
            var petrified = M(new Color(0.62f, 0.6f, 0.57f));
            var lichen = M(new Color(0.55f, 0.6f, 0.45f));
            var feather = M(sp.color);
            // 바위 단 + 큰 둥지 (돌빛 알 셋)
            b.Lump(Vector3.zero, new Vector3(7.5f, 3.0f, 7f), Quaternion.identity, 31, 0.18f, stone, grass, 0.5f, -1f);
            b.TwigNest(new Vector3(0f, 2.2f, 0f), 5f, 1.8f, 6, M(new Color(0.52f, 0.4f, 0.27f)), M(new Color(0.4f, 0.3f, 0.2f)),
                M(Color.Lerp(sp.color, Color.white, 0.15f)), 90, 0.14f);
            for (int k = 0; k < 3; k++)
            {
                var at = Ring(k * 120f + 20f, 1.5f, 3.6f);
                b.Lump(at, new Vector3(0.75f, 1.0f, 0.75f), Quaternion.Euler(0f, k * 70f, 20f + k * 30f), 60 + k, 0.02f, M(new Color(0.62f, 0.6f, 0.56f)));
            }
            // 돌이 된 나무: 둘레에 여섯 그루
            for (int k = 0; k < 6; k++)
                b.DeadTree(Ring(k * 60f + 17f, 13f + (k % 2) * 3f), 9f + (k % 3) * 2f, 0.9f, 1.6f + (k % 2), 40 + k, petrified, lichen);
            // 돌이 된 짐승 (웅크린 몸 + 머리)
            float[,] beasts = { { -7f, 9f }, { 8f, 8f }, { 11f, -4f } };
            for (int k = 0; k < 3; k++)
            {
                var at = new Vector3(beasts[k, 0], 1.0f, beasts[k, 1]);
                var turn = Quaternion.Euler(0f, k * 50f, 0f);
                b.Lump(at, new Vector3(1.8f, 1.3f, 1.0f), turn, 60 + k, 0.15f, petrified, lichen, 0.6f, -0.2f);
                b.Lump(at + turn * new Vector3(1.5f, 0.9f, 0.3f), new Vector3(0.7f, 0.6f, 0.6f), turn, 70 + k, 0.1f, petrified);
            }
            // 흩어진 깃털
            for (int k = 0; k < 12; k++)
            {
                var at = Ring((float)rng.NextDouble() * 360f, 4f + (float)rng.NextDouble() * 6f, 0.1f);
                var dir = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * Vector3.forward;
                b.Curve(at, at + dir * 1.3f, Vector3.up * 0.25f, 0.14f, 0.03f, 6, feather, null, 8);
            }
            Boulders(b, rng, 19f, 7, 80, stone, grass);
            b.Finish("PetrifiedNest", root);
        }

        // ───────── ② 이끼뿔 페리톤: 30m 고목 꼭대기 갈래에 얹힌 넓은 둥지 ─────────

        static void CrownNest(NamedSpecies sp, Transform root)
        {
            var rng = Rng(sp);
            var b = new LairMesh();
            var bark = M(new Color(0.3f, 0.24f, 0.18f));
            var moss = M(new Color(0.3f, 0.48f, 0.22f));
            var leaf = M(new Color(0.18f, 0.32f, 0.16f));
            var leafLit = M(new Color(0.26f, 0.42f, 0.2f));
            const float H = 30f;
            const int steps = 22;
            var path = new Vector3[steps + 1];
            var rad = new float[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float u = i / (float)steps;
                path[i] = new Vector3(Mathf.Sin(u * 2.2f) * 1.5f, u * H, Mathf.Sin(u * 1.7f) * 0.75f);
                rad[i] = 2.6f * (1f - 0.62f * u) * (1f + 0.6f * Mathf.Exp(-u * 14f));
            }
            b.Sweep(path, rad, 22, bark, moss, 0.55f, 0.14f, 1, 0.35f);
            var top = path[steps];
            // 뿌리
            for (int k = 0; k < 7; k++)
            {
                var d = Ring(k * 51f + 10f, 1f);
                b.Curve(Vector3.up * 2f, d * 7.5f + Vector3.down * 0.4f, d * 1.2f + Vector3.up * 1.2f, 1.3f, 0.15f, 12, bark, moss, 14, 0.12f, 10 + k);
            }
            // 줄기 중간의 가지와 잎 덩이
            for (int k = 0; k < 6; k++)
            {
                float h0 = 0.38f + 0.07f * k;
                var o = path[Mathf.RoundToInt(h0 * steps)];
                var d = (Ring(k * 137f + 30f, 1f) + Vector3.up * (0.5f + 0.1f * k)).normalized;
                float len = 7f + (k % 3) * 1.5f;
                var tip = o + d * len;
                b.Curve(o, tip, Vector3.down * 0.6f, 0.75f, 0.12f, 9, bark, moss, 12);
                float s = 3.2f + (k % 2) * 0.8f;
                b.Lump(tip + Vector3.up * s * 0.2f, new Vector3(s * 1.2f, s * 0.8f, s * 1.1f), Quaternion.Euler(0f, k * 40f, 0f), 30 + k, 0.32f, leaf, leafLit, 0.5f, null, 2.2f);
            }
            // 꼭대기 갈래 가지가 둥지를 받친다
            for (int k = 0; k < 5; k++)
            {
                var d = (Ring(k * 72f + 20f, 1f) + Vector3.up * 0.35f).normalized;
                b.Curve(top + Vector3.down * 3f, top + Vector3.down * 3f + d * 7f, Vector3.up * 0.8f, 0.8f, 0.15f, 10, bark, moss, 12);
                // 갈래 끝에서 드리우는 이끼 줄
                var hang = top + Vector3.down * 3f + d * 5.5f + Vector3.up * 1.5f;
                b.Curve(hang, hang + Vector3.down * (4f + k % 3 * 1.5f), Ring(k * 72f, 0.4f), 0.12f, 0.04f, 5, moss, null, 8);
            }
            b.TwigNest(top + Vector3.down * 1.5f, 6f, 2f, 2, M(new Color(0.36f, 0.3f, 0.2f)), M(new Color(0.28f, 0.22f, 0.15f)), moss, 110, 0.17f);
            Boulders(b, rng, 12f, 6, 90, M(new Color(0.42f, 0.42f, 0.38f)), moss);
            b.Finish("CrownNest", root);

            // 발치의 빛 버섯
            var shroom = NamedLook.Glow(new Color(0.55f, 0.9f, 0.65f));
            for (int k = 0; k < 10; k++)
            {
                var at = Ring(k * 36f + (float)rng.NextDouble() * 20f, 4f + (float)rng.NextDouble() * 4f, 0.2f);
                float s = 0.35f + (float)rng.NextDouble() * 0.3f;
                Piece(root, "Shroom", BeastMesh.Egg(), at, Quaternion.Euler(-90f, 0f, 0f), new Vector3(s * 1.4f, s * 1.4f, s * 0.6f), shroom, null, shadows: false);
            }
            Lamp(root, new Vector3(0f, 2f, 0f), new Color(0.6f, 0.9f, 0.6f), 16f, 1.2f);
        }

        // ───────── ③ 물날개 서펜트: 빛나는 웅덩이에서 솟은 바위 기둥 셋을 감아 오르는 돌 고리 ─────────

        static void CoilPillars(NamedSpecies sp, Transform root)
        {
            var rng = Rng(sp);
            var b = new LairMesh();
            var rock = M(new Color(0.45f, 0.48f, 0.5f));
            var moss = M(new Color(0.35f, 0.5f, 0.35f));
            var coil = M(new Color(0.52f, 0.58f, 0.6f));
            // 웅덩이와 둘레 물가 돌
            b.Lump(new Vector3(0f, 0.02f, 0f), new Vector3(13f, 0.3f, 13f), Quaternion.identity, 5, 0.06f, Water, null, 1f, -0.1f, 1.6f, 56, 12);
            for (int k = 0; k < 16; k++)
            {
                var at = Ring(k * 22.5f + (float)rng.NextDouble() * 10f, 13.2f, 0.2f);
                float s = 1.2f + (float)rng.NextDouble() * 1.2f;
                b.Lump(at, new Vector3(s * 1.4f, s * 0.6f, s), Quaternion.Euler(0f, k * 22.5f, 0f), 20 + k, 0.25f, rock, moss, 0.5f, -0.3f);
            }
            // 바위 기둥 셋
            const int steps = 24;
            for (int k = 0; k < 3; k++)
            {
                var c = Ring(k * 120f, 7f, -1f);
                float h = 15f + k * 3f;
                var path = new Vector3[steps + 1];
                var rad = new float[steps + 1];
                for (int i = 0; i <= steps; i++)
                {
                    float u = i / (float)steps;
                    path[i] = c + new Vector3(Mathf.Sin(u * 2f + k) * 1.2f, u * h, Mathf.Cos(u * 1.5f + k) * 1.0f);
                    rad[i] = 2.6f * (1f - 0.45f * u) * (1f + 0.5f * Mathf.Exp(-u * 8f));
                }
                b.Sweep(path, rad, 20, rock, moss, 0.6f, 0.32f, 10 + k, 0.5f);
            }
            // 세 기둥을 감아 오르는 돌 고리 (네임드가 몸을 감고 쉬는 자리)
            const int coilSteps = 160;
            var cp = new Vector3[coilSteps];
            var cr = new float[coilSteps];
            for (int i = 0; i < coilSteps; i++)
            {
                float t = i / (float)(coilSteps - 1);
                float a = t * 1.7f * Mathf.PI * 2f;
                float r = 9f - 2.5f * t + Mathf.Sin(t * 17f) * 0.6f;
                cp[i] = new Vector3(Mathf.Cos(a) * r, 0.5f + t * 12f + Mathf.Sin(t * 11f) * 0.8f, Mathf.Sin(a) * r);
                cr[i] = 1.7f - 1.0f * t;
            }
            b.Sweep(cp, cr, 16, coil, null, 1f, 0.3f, 7, 0.7f);
            b.Finish("CoilPillars", root);

            var glow = Color.Lerp(sp.color, Color.white, 0.3f);
            Crystals(root, Vector3.zero, 7, 1.4f, glow, rng);
            for (int k = 0; k < 6; k++)
                Crystals(root, Ring(k * 60f + 30f, 11f), 3, 0.6f, glow, rng);
            Lamp(root, new Vector3(0f, 3f, 0f), sp.color, 30f, 2.2f);
        }

        // ───────── ④ 잿불 키메라: 바위 처마 아래 굴, 앞에 갈비뼈·해골·뿔이 쌓인 사냥터 ─────────

        static void BoneDen(NamedSpecies sp, Transform root)
        {
            var rng = Rng(sp);
            var b = new LairMesh();
            var basalt = M(new Color(0.2f, 0.18f, 0.17f));
            var ash = M(new Color(0.32f, 0.24f, 0.2f));
            var bone = M(new Color(0.86f, 0.82f, 0.72f));
            var boneDark = M(new Color(0.74f, 0.69f, 0.58f));
            var horn = M(new Color(0.36f, 0.3f, 0.26f));
            var dark = M(new Color(0.03f, 0.025f, 0.02f));
            // 뒤 바위·처마·양옆 바위
            b.Lump(new Vector3(0f, 0f, -6f), new Vector3(15f, 12f, 8f), Quaternion.identity, 71, 0.3f, basalt, ash, 0.55f, -1f);
            b.Lump(new Vector3(0f, 9.5f, -1f), new Vector3(13f, 3.6f, 8.5f), Quaternion.Euler(-14f, 0f, 0f), 72, 0.38f, basalt, ash, 0.5f, null, 2.1f);
            b.Lump(new Vector3(-11f, 0f, 1f), new Vector3(3f, 7f, 3f), Quaternion.identity, 73, 0.3f, basalt, ash, 0.6f, -1f);
            b.Lump(new Vector3(11f, 0f, 0f), new Vector3(3f, 6f, 3f), Quaternion.identity, 74, 0.3f, basalt, ash, 0.6f, -1f);
            // 굴 입구: 처마 밑 어두운 구멍
            b.Lump(new Vector3(0f, 3.2f, 1.6f), new Vector3(8f, 4.5f, 1f), Quaternion.identity, 11, 0.06f, dark, null, 1f, 0f);
            // 흩어진 뼈
            for (int k = 0; k < 22; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, d = 2f + (float)rng.NextDouble() * 7f;
                var p = new Vector3(Mathf.Cos(a) * d, 0.2f, 6f + Mathf.Sin(a) * d * 0.6f);
                var dir = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * Vector3.forward;
                float r = 0.13f + (float)rng.NextDouble() * 0.08f;
                b.Curve(p, p + dir * (1.2f + (float)rng.NextDouble() * 1.6f), Vector3.up * 0.1f, r, r, 8, k % 3 == 0 ? boneDark : bone, null, 10, 0f, 0, 0.7f);
            }
            // 갈비뼈 우리 + 등뼈
            for (int k = 0; k < 5; k++)
            {
                float z = 7f + k * 0.9f, top = 2.6f - Mathf.Abs(k - 2f) * 0.3f;
                foreach (int s in new[] { -1, 1 })
                    b.Curve(new Vector3(4f + s * 0.2f, top, z), new Vector3(4f + s * 1.7f, -0.2f, z + 0.5f), new Vector3(s * 1.1f, 0.6f, 0f),
                        0.14f, 0.06f, 8, bone, null, 14);
            }
            b.Curve(new Vector3(4f, 2.6f, 6.5f), new Vector3(4f, 2.2f, 11.5f), Vector3.up * 0.2f, 0.16f, 0.16f, 8, bone, null, 14, 0f, 0, 0.7f);
            // 뿔 달린 해골 둘
            float[,] skulls = { { -5f, 8f }, { -2.5f, 10f } };
            for (int k = 0; k < 2; k++)
            {
                var at = new Vector3(skulls[k, 0], 0.7f, skulls[k, 1]);
                b.Lump(at, new Vector3(0.9f, 0.75f, 1.1f), Quaternion.Euler(0f, k * 40f, 0f), 80 + k, 0.08f, bone);
                foreach (int s in new[] { -1, 1 })
                    b.Curve(at + new Vector3(s * 0.5f, 0.5f, 0f), at + new Vector3(s * 1.4f, 1.6f, -0.6f), new Vector3(s * 0.2f, 0f, -0.6f), 0.22f, 0.02f, 8, horn, null, 12);
            }
            Boulders(b, rng, 17f, 7, 90, basalt, ash);
            b.Finish("BoneDen", root);

            // 바닥의 용암 틈 (은은하게)
            var lava = new LairMesh();
            var lavaGlow = NamedLook.Glow(new Color(0.55f, 0.16f, 0.03f));
            for (int k = 0; k < 4; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                var p = new Vector3(Mathf.Cos(a) * 3f, 0.05f, 10f + Mathf.Sin(a) * 3f);
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var path = new Vector3[9];
                var rad = new float[9];
                for (int i = 0; i < path.Length; i++)
                {
                    path[i] = p;
                    rad[i] = 0.14f * (1f - i / 9f) + 0.04f;
                    dir = Quaternion.Euler(0f, ((float)rng.NextDouble() - 0.5f) * 50f, 0f) * dir;
                    p += dir * 1.7f;
                }
                lava.Sweep(path, rad, 6, lavaGlow);
            }
            lava.Finish("LavaCracks", root, shadows: false);
            Lamp(root, new Vector3(0f, 2.5f, 3.5f), new Color(1f, 0.45f, 0.15f), 18f, 2.6f);
        }

        // ───────── ⑤ 달그림자 만티코어: 32m 바위 첨탑 꼭대기, 가시 테두리 둥지 ─────────

        static void SpireEyrie(NamedSpecies sp, Transform root)
        {
            var rng = Rng(sp);
            var b = new LairMesh();
            var stone = M(new Color(0.42f, 0.44f, 0.52f));
            var grass = M(new Color(0.36f, 0.42f, 0.5f));
            var chitin = M(new Color(0.32f, 0.28f, 0.4f));
            var prof = new[]
            {
                new Vector2(11f, -1f), new Vector2(9f, 3f), new Vector2(6.5f, 8f), new Vector2(4.8f, 14f), new Vector2(3.9f, 20f),
                new Vector2(3.5f, 25f), new Vector2(4.6f, 28f), new Vector2(5.6f, 30f), new Vector2(5.0f, 31.5f), new Vector2(0.5f, 32f)
            };
            int from = b.VertexCount;
            b.Lathe(prof, Vector3.zero, Quaternion.identity, 64, stone, grass, 0.55f, 0.34f, 4, 0.22f);
            b.Bend(from, p => p + Vector3.right * (Mathf.Sin(p.y * 0.12f) * 1.5f));
            var nest = new Vector3(Mathf.Sin(31.2f * 0.12f) * 1.5f + 0.4f, 31.2f, 0f);
            b.TwigNest(nest, 5.2f, 1.4f, 3, M(new Color(0.3f, 0.27f, 0.3f)), M(new Color(0.22f, 0.2f, 0.24f)), M(sp.color), 80, 0.15f);
            // 둥지 둘레 가시 (전갈 꼬리처럼 휜다)
            for (int k = 0; k < 7; k++)
            {
                var at = nest + Ring(k * 51.4f, 4.8f, 0.3f);
                var outDir = Ring(k * 51.4f, 1f);
                var side = Ring(k * 51.4f + 90f, 1f);
                b.Curve(at, at + Vector3.up * 2.4f + outDir * 1.0f + side * 1.2f, side * 0.4f, 0.28f, 0.02f, 8, chitin, null, 12);
            }
            Boulders(b, rng, 13f, 8, 60, stone, grass);
            b.Finish("SpireEyrie", root);

            var glow = new Color(0.7f, 0.62f, 1f);
            Crystals(root, new Vector3(9f, 0f, 9f), 6, 1.3f, glow, rng);
            Crystals(root, new Vector3(-3f, 0f, 12f), 4, 1.0f, glow, rng);
            Crystals(root, new Vector3(-8f, 0f, -6f), 4, 1.0f, glow, rng);
            Lamp(root, new Vector3(4f, 3f, 9f), glow, 24f, 2f);
            Lamp(root, nest + Vector3.up * 2f, sp.color, 12f, 1.2f);
        }

        // ───────── ⑥ 바위껍질 가고일: 절벽을 깎은 둥근 아치 굴, 양옆 기둥과 웅크린 돌상 자리 ─────────

        static void CarvedCave(NamedSpecies sp, Transform root)
        {
            var rng = Rng(sp);
            var b = new LairMesh();
            var cliff = M(new Color(0.42f, 0.41f, 0.4f));
            var cliffTop = M(new Color(0.38f, 0.44f, 0.32f));
            var carved = M(new Color(0.56f, 0.55f, 0.52f));
            var statue = M(Color.Lerp(new Color(0.52f, 0.52f, 0.52f), sp.color, 0.3f));
            var dark = M(new Color(0.035f, 0.035f, 0.045f));
            b.Lump(new Vector3(0f, 0f, -8f), new Vector3(22f, 16f, 9f), Quaternion.identity, 601, 0.25f, cliff, cliffTop, 0.55f, -1f);
            // 둥근 아치 + 양옆 기둥
            const int arcSteps = 40;
            var arc = new Vector3[arcSteps];
            var ar = new float[arcSteps];
            for (int i = 0; i < arcSteps; i++)
            {
                float a = Mathf.PI * i / (arcSteps - 1);
                arc[i] = new Vector3(Mathf.Cos(a) * 5.2f, 7f + Mathf.Sin(a) * 5.2f, 1f);
                ar[i] = 0.9f;
            }
            b.Sweep(arc, ar, 14, carved, null, 1f, 0.04f, 3);
            foreach (int s in new[] { -1, 1 })
            {
                b.Lathe(ColumnProfile(7f, 0.85f), new Vector3(s * 5.2f, 0f, 1f), Quaternion.identity, 24, carved, null, 1f, 0.03f, 610 + s, 0.8f);
                // 기둥 옆 좌대와 웅크린 돌상 (가고일이 앉아 쉬는 자리)
                b.Lump(new Vector3(s * 8.5f, 0f, 2f), new Vector3(1.8f, 2.2f, 1.6f), Quaternion.identity, 620 + s, 0.15f, carved, null, 1f, -0.5f);
                b.Lump(new Vector3(s * 8.5f, 3.0f, 2.2f), new Vector3(1.1f, 1.0f, 1.2f), Quaternion.identity, 630 + s, 0.08f, statue);
                b.Curve(new Vector3(s * 8.5f, 3.4f, 1.8f), new Vector3(s * 9.8f, 4.6f, 1.2f), new Vector3(s * 0.2f, 0.3f, -0.2f), 0.45f, 0.05f, 8, statue, null, 10);
            }
            // 어두운 굴 입구
            b.Opening(new Vector3(0f, 0f, 0.7f), Quaternion.identity, 8.6f, 11.3f, false, 2.2f, dark);
            // 돌계단
            for (int k = 0; k < 4; k++)
                b.Lump(new Vector3(0f, 0.1f, 3f + k * 1.4f), new Vector3(6f - k * 0.3f, 0.35f * (1f - k * 0.2f), 0.8f), Quaternion.identity, 640 + k, 0.04f, carved, null, 1f, 0f);
            Boulders(b, rng, 13f, 8, 650, cliff, cliffTop);
            b.Finish("CarvedCave", root);
            Lamp(root, new Vector3(0f, 4f, -0.5f), Color.Lerp(sp.color, new Color(0.5f, 0.6f, 0.9f), 0.6f), 12f, 1.6f);
        }
    }
}
