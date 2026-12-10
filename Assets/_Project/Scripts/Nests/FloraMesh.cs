using System.Collections.Generic;
using UnityEngine;

namespace DragonRecipe.Nests
{
    /// <summary>
    /// 풍토별 나무·바위·덤불·땅 얼룩의 메시. 원기둥·공·상자 같은 기본 도형 대신,
    /// 다듬은 바위 메시(<see cref="RockMesh"/>)를 여럿 이어 붙여 풍토마다 다른 모양을 만든다:
    /// 들판 = 뭉게뭉게한 활엽수, 안개 숲·동굴 둘레 = 층층이 뾰족한 침엽수, 거울 호수 = 길쭉한 버드나무,
    /// 불꽃 봉우리 = 잎 없이 타 버린 가지, 달빛 고원 = 수정이 돋은 나무.
    /// 메시는 한 번 만들어 나눠 쓴다 (색 묶음 하나: 재질 하나로 칠한다).
    /// </summary>
    public static class FloraMesh
    {
        static readonly Dictionary<int, Mesh> Cache = new Dictionary<int, Mesh>();

        static Mesh Cached(int key, System.Func<Mesh> make)
        {
            if (Cache.TryGetValue(key, out var m) && m) return m;
            m = make();
            Cache[key] = m;
            return m;
        }

        struct Part
        {
            public Mesh mesh;
            public Vector3 pos, euler, scale;
        }

        static Part P(Mesh mesh, Vector3 pos, Vector3 scale, Vector3 euler = default) => new Part { mesh = mesh, pos = pos, scale = scale, euler = euler };

        /// <summary>여러 메시를 하나로 이어 붙인다 (색 묶음도 하나로)</summary>
        static Mesh Merge(string name, params Part[] parts)
        {
            var combine = new CombineInstance[parts.Length];
            for (int i = 0; i < parts.Length; i++)
                combine[i] = new CombineInstance { mesh = parts[i].mesh, transform = Matrix4x4.TRS(parts[i].pos, Quaternion.Euler(parts[i].euler), parts[i].scale) };
            var merged = new Mesh { name = name };
            // 색 묶음이 여럿인 메시도 통째로 하나로: 묶음마다 따로 넣는다
            var all = new List<CombineInstance>();
            foreach (var c in combine)
                for (int s = 0; s < c.mesh.subMeshCount; s++)
                    all.Add(new CombineInstance { mesh = c.mesh, subMeshIndex = s, transform = c.transform });
            merged.CombineMeshes(all.ToArray(), true, true);
            merged.RecalculateBounds();
            return merged;
        }

        /// <summary>
        /// 나무 줄기: 밑동이 원점, +y로 높이 1, 밑동 지름 1. 뿌리 날개가 퍼지고 위로 가늘어지지만 꼭대기도 밑동의 60%쯤 굵다.
        /// 예전에는 끝이 뾰족한 종유석 메시를 늘려 써서 키 큰 나무가 이쑤시개처럼 보였다 (R-395).
        /// </summary>
        public static Mesh Trunk => Cached(1, () => RockMesh.Bark(7));
        /// <summary>바위 뿔: 밑이 원점, 높이 1. 끝(위 30%)은 둘째 재질 (달아오른 끝)</summary>
        public static Mesh Spire => Cached(2, () => RockMesh.Spike(19, 9, 7));
        /// <summary>큰 수정 기둥: 밑이 원점, 높이 1</summary>
        public static Mesh CrystalSpire => Cached(3, () => RockMesh.Crystal());

        /// <summary>줄기 밑동 지름 (m) = 줄기 가로 배율. 키와 잎 덩어리가 클수록 굵다</summary>
        public static float TrunkGirth(float height, float crown) => Mathf.Clamp(height * 0.09f + crown * 0.1f, 0.8f, 5.5f);

        /// <summary>이 풍토의 나무 잎이 줄기 꼭대기에 얹는 덩어리(true)인지, 줄기 중간부터 감싸는 모양(false: 침엽수)인지</summary>
        public static bool CrownOnTop(NestBiome biome) => biome != NestBiome.MistForest && biome != NestBiome.RockCave;

        /// <summary>
        /// 나무 잎(수관). 얹는 덩어리는 가운데가 원점이고 지름 1쯤, 침엽수는 밑이 원점이고 높이 1·밑 반지름 0.5쯤.
        /// variant = 같은 풍토 안의 모양 번호 (0, 1).
        /// </summary>
        public static Mesh Crown(NestBiome biome, int variant)
        {
            variant &= 1;
            return Cached(100 + (int)biome * 2 + variant, () =>
            {
                int s = 31 + (int)biome * 17 + variant * 5;
                switch (biome)
                {
                    case NestBiome.MistForest:
                    case NestBiome.RockCave:
                    {
                        // 침엽수: 아래가 넓은 뿔을 층층이
                        var cone = RockMesh.Spike(s, 9, 4);
                        float w = variant == 0 ? 4.4f : 3.6f;
                        return Merge("Crown_Conifer",
                            P(cone, new Vector3(0f, 0f, 0f), new Vector3(w, 0.5f, w)),
                            P(cone, new Vector3(0.02f, 0.26f, 0f), new Vector3(w * 0.78f, 0.46f, w * 0.78f), new Vector3(0f, 40f, 0f)),
                            P(cone, new Vector3(0f, 0.5f, 0.02f), new Vector3(w * 0.55f, 0.5f, w * 0.55f), new Vector3(0f, 80f, 0f)));
                    }
                    case NestBiome.MirrorLake:
                    {
                        // 버드나무처럼 길쭉하고 매끈한 잎 덩어리, 아래로 늘어진 자락
                        var blob = RockMesh.Blob(s, 0.14f, 12, 8);
                        return Merge("Crown_Willow",
                            P(blob, new Vector3(0f, 0.15f, 0f), new Vector3(0.82f, 1.35f, 0.82f)),
                            P(blob, new Vector3(0.26f, -0.3f, 0.05f), new Vector3(0.42f, 0.8f, 0.42f), new Vector3(0f, 70f, 8f)),
                            P(blob, new Vector3(-0.22f, -0.26f, -0.16f), new Vector3(0.4f, 0.7f, 0.4f), new Vector3(6f, 160f, 0f)));
                    }
                    case NestBiome.EmberPeak:
                    {
                        // 타 버린 나무: 잎 없이 뻗은 가지 몇 가닥
                        var twig = RockMesh.Spike(s, 5, 3);
                        return Merge("Crown_Burnt",
                            P(twig, new Vector3(0f, -0.35f, 0f), new Vector3(0.5f, 0.9f, 0.5f), new Vector3(0f, 0f, 8f)),
                            P(twig, new Vector3(0f, -0.45f, 0f), new Vector3(0.42f, 0.8f, 0.42f), new Vector3(48f, 20f, 0f)),
                            P(twig, new Vector3(0f, -0.5f, 0f), new Vector3(0.4f, 0.75f, 0.4f), new Vector3(-52f, 140f, 0f)),
                            P(twig, new Vector3(0f, -0.6f, 0f), new Vector3(0.36f, 0.6f, 0.36f), new Vector3(60f, 250f, 0f)),
                            P(twig, new Vector3(0f, -0.3f, 0f), new Vector3(0.3f, 0.55f, 0.3f), new Vector3(-36f, 300f, 20f)));
                    }
                    case NestBiome.MoonHighland:
                    {
                        // 수정 나무: 가지 끝마다 돋은 수정
                        var c = RockMesh.Crystal();
                        return Merge("Crown_Crystal",
                            P(c, new Vector3(0f, -0.35f, 0f), new Vector3(0.75f, 1.25f, 0.75f)),
                            P(c, new Vector3(0.1f, -0.3f, 0f), new Vector3(0.55f, 0.85f, 0.55f), new Vector3(0f, 0f, -38f)),
                            P(c, new Vector3(-0.1f, -0.3f, 0.05f), new Vector3(0.5f, 0.8f, 0.5f), new Vector3(20f, 0f, 40f)),
                            P(c, new Vector3(0f, -0.3f, -0.1f), new Vector3(0.45f, 0.7f, 0.45f), new Vector3(-42f, 30f, 0f)));
                    }
                    default:
                    {
                        // 활엽수: 뭉게뭉게한 잎 덩어리 여럿
                        var blob = RockMesh.Blob(s, 0.26f, 11, 7);
                        var small = RockMesh.Blob(s + 3, 0.3f, 9, 6);
                        return Merge("Crown_Broadleaf",
                            P(blob, Vector3.zero, new Vector3(1f, 0.82f, 1f)),
                            P(small, new Vector3(0.36f, 0.16f, 0.12f), Vector3.one * (variant == 0 ? 0.62f : 0.5f), new Vector3(0f, 50f, 0f)),
                            P(small, new Vector3(-0.32f, 0.1f, -0.2f), Vector3.one * 0.56f, new Vector3(0f, 170f, 10f)),
                            P(small, new Vector3(0.02f, 0.3f, -0.1f), Vector3.one * (variant == 0 ? 0.5f : 0.66f), new Vector3(10f, 260f, 0f)));
                    }
                }
            });
        }

        /// <summary>
        /// 바위 (지름 1쯤, 가운데가 원점). 불꽃 봉우리 = 삐죽삐죽 깨진 현무암, 달빛 고원 = 수정 무더기(밑이 원점 아래 0.4), 그 밖 = 둥글게 닳은 바위.
        /// </summary>
        public static Mesh Rock(NestBiome biome, int variant)
        {
            variant &= 3;
            return Cached(200 + (int)biome * 4 + variant, () =>
            {
                int s = 53 + (int)biome * 11 + variant * 7;
                switch (biome)
                {
                    case NestBiome.EmberPeak:
                        return Merge("Rock_Basalt",
                            P(RockMesh.Blob(s, 0.46f, 8, 6), Vector3.zero, new Vector3(1f, 0.8f, 1f)),
                            P(RockMesh.Spike(s, 5, 3), new Vector3(0.1f, 0f, 0.05f), new Vector3(1.5f, 0.75f, 1.5f), new Vector3(14f, variant * 80f, 10f)));
                    case NestBiome.MoonHighland:
                    {
                        var c = RockMesh.Crystal();
                        return Merge("Rock_Crystals",
                            P(c, new Vector3(0f, -0.4f, 0f), new Vector3(1f, 1.1f, 1f), new Vector3(6f, variant * 40f, -8f)),
                            P(c, new Vector3(0.22f, -0.4f, 0.1f), new Vector3(0.7f, 0.7f, 0.7f), new Vector3(0f, 0f, -34f)),
                            P(c, new Vector3(-0.2f, -0.4f, -0.05f), new Vector3(0.6f, 0.6f, 0.6f), new Vector3(24f, 0f, 30f)));
                    }
                    default:
                        return Merge("Rock_Boulder", P(RockMesh.Blob(s, 0.24f + 0.05f * variant, 10, 7), Vector3.zero, Vector3.one));
                }
            });
        }

        /// <summary>덤불: 낮고 뭉툭한 잎 덩어리 (지름 1쯤, 가운데가 원점)</summary>
        public static Mesh Bush(int variant)
        {
            variant &= 1;
            return Cached(300 + variant, () =>
            {
                var blob = RockMesh.Blob(71 + variant * 9, 0.3f, 9, 6);
                return Merge("Bush",
                    P(blob, Vector3.zero, new Vector3(1f, 0.9f, 1f)),
                    P(blob, new Vector3(0.35f, -0.05f, 0.1f), Vector3.one * 0.6f, new Vector3(0f, 110f, 0f)),
                    P(blob, new Vector3(-0.3f, -0.08f, -0.12f), Vector3.one * 0.55f, new Vector3(0f, 230f, 0f)));
            });
        }

        /// <summary>땅 얼룩: 가장자리가 들쭉날쭉한 납작한 판 (지름 1쯤, y = 0). 동그란 원판이 아니다</summary>
        public static Mesh Patch(int variant)
        {
            variant &= 3;
            return Cached(400 + variant, () => Merge("GroundBlot", P(RockMesh.Patch(0.42f, 90 + variant * 13, 28), Vector3.zero, Vector3.one)));
        }
    }
}
