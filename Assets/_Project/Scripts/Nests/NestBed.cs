using System;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 드래곤이 서는 둥지 바닥. 둥지는 두 가지다.
    ///  · 새둥지식: 나뭇가지·갈대를 엮은 큰 둥지. 앞쪽이 트여 있고 트인 곳으로 갈수록 테두리가 낮아진다.
    ///  · 동굴식: 굴(고향 절벽 굴, 바위굴) 안에 깐 짚 깔개와 낮게 둘러친 짚, 뒤쪽에 놓인 돌.
    /// 깔개는 길과 같은 높이(둥지 바닥)에 납작하게 깐다: 드래곤은 처음부터 끝까지 같은 높이로 달린다 (둥지 턱에서 내려서지 않는다).
    /// 보기만 하는 것이라 콜라이더가 없다.
    /// </summary>
    public static class NestBed
    {
        /// <summary>바위굴 둥지의 굴 입구가 둥지 가운데에서 떨어진 거리 (m, 달려 나가는 쪽)</summary>
        public const float GrottoMouth = 7f;
        /// <summary>
        /// 바위굴 안쪽 반폭·천장 높이·뒤벽까지 거리 (m). 다 자란 드래곤(몸 2.2배)을 따라가는 카메라는 20 m 뒤, 8 m 위에 있다:
        /// 카메라가 굴 밖으로 나가 바깥 바위만 보이지 않게 굴을 깊고 높게 판다
        /// </summary>
        public const float GrottoHalfWidth = 8f, GrottoHeight = 12f, GrottoBack = 26f;
        /// <summary>바위굴 오브젝트 이름 (둥지 'NestRing' 아래)</summary>
        public const string GrottoName = "NestGrotto";
        /// <summary>깔개 반지름 (m): 출발 길은 이 언저리에서 시작한다</summary>
        public const float BedRadius = 2.6f;

        public enum Style { BirdNest, Cave }

        public struct Colors
        {
            public Color bed, bedEdge, twigA, twigB, twigC, lining, stone, stoneTop;
        }

        static Mesh[] _pebbles;

        /// <summary>nest(둥지 바닥 가운데, +z = 달려 나가는 쪽) 아래에 둥지를 세운다</summary>
        public static void Build(Transform nest, Style style, Colors c, Func<Color, Material> mat, int seed)
        {
            var rng = new System.Random(seed);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            _pebbles ??= new[] { RockMesh.Blob(211, 0.22f, 10, 7), RockMesh.Blob(223, 0.3f, 10, 7), RockMesh.Blob(239, 0.18f, 10, 7) };

            // 깔개: 가장자리가 들쭉날쭉한 납작한 판 (바닥에서 2 cm)
            Piece(nest, "NestBed", new Vector3(0f, 0.02f, 0f), Quaternion.identity, Vector3.one,
                RockMesh.Patch(style == Style.BirdNest ? BedRadius + 0.5f : BedRadius, seed & 0xfff, 32), shadows: false, mat(c.bed), mat(c.bedEdge));

            if (style == Style.BirdNest)
            {
                Piece(nest, "NestWeave", Vector3.zero, Quaternion.Euler(0f, R(-6f, 6f), 0f), Vector3.one,
                    NestCraftMesh.WovenNest(2.5f, 4.6f, 1.8f, 34f, seed), shadows: true, mat(c.twigA), mat(c.twigB), mat(c.twigC));
                // 둥지 안쪽 벽에 깔린 깃털·이끼 뭉치
                for (int i = 0; i < 9; i++)
                {
                    float a = Mathf.Deg2Rad * (55f + (i + R(-0.3f, 0.3f)) * 250f / 8f);
                    var p = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * R(2.35f, 2.75f) + Vector3.up * R(0.15f, 0.35f);
                    float s = R(0.7f, 1.1f);
                    Piece(nest, "NestLining", p, Quaternion.Euler(R(-15f, 15f), R(0f, 360f), R(-15f, 15f)), new Vector3(s * 1.4f, s * 0.5f, s),
                        _pebbles[i % _pebbles.Length], shadows: false, mat(c.lining), mat(Color.Lerp(c.lining, Color.white, 0.25f)));
                }
            }
            else
            {
                // 낮게 둘러친 짚 (앞은 트여 있다)
                Piece(nest, "NestStraw", Vector3.zero, Quaternion.Euler(0f, R(-8f, 8f), 0f), Vector3.one,
                    NestCraftMesh.WovenNest(2.1f, 3.1f, 0.42f, 55f, seed, strands: 64, sticks: 12), shadows: false, mat(c.twigA), mat(c.twigB), mat(c.twigC));
                // 뒤쪽에 놓인 돌
                for (int i = 0; i < 6; i++)
                {
                    float a = Mathf.Deg2Rad * (120f + (i + R(-0.3f, 0.3f)) * 120f / 5f);
                    var p = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * R(3.3f, 4.1f);
                    float s = R(0.6f, 1.3f);
                    Piece(nest, "NestStone", p + Vector3.up * (s * 0.25f), Quaternion.Euler(R(-10f, 10f), R(0f, 360f), R(-10f, 10f)), new Vector3(s * 1.3f, s, s * 1.1f),
                        _pebbles[i % _pebbles.Length], shadows: true, mat(c.stone), mat(c.stoneTop));
                }
            }
        }

        public static GameObject Piece(Transform parent, string name, Vector3 local, Quaternion localRot, Vector3 scale, Mesh mesh, bool shadows, params Material[] mats)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            go.transform.localRotation = localRot;
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }
    }
}
