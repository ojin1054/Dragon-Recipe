using DragonRecipe.Nests;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 세 종족 경계석 (R-334). 세 종족이 호숫가를 나눠 사는 거울 호수 한가운데에 선다.
    /// 이끼 낀 바위 받침 위에 선돌 하나, 그 둘레에 세 종족 표식이 각자 자기 마을 쪽을 바라보고,
    /// 꼭대기 불빛은 지금 드래곤을 가장 좋게 보는 종족의 호감도 색으로 천천히 맥동한다.
    /// </summary>
    public partial class TribeWorld
    {
        /// <summary>경계석이 서는 둥지 (세 종족이 모두 마을을 둔 곳)</summary>
        public const string BoundaryStoneNest = "mirror_lake";

        Transform _boundaryStone;
        Renderer _boundaryLight;

        static readonly Color StoneColor = new Color(0.46f, 0.47f, 0.5f);
        static readonly Color MossColor = new Color(0.32f, 0.45f, 0.26f);

        void BuildBoundaryStone(NestSite site)
        {
            if (site == null) return;
            var root = new GameObject("BoundaryStone").transform;
            root.SetParent(transform, false);
            var c = site.areaCenter;
            float groundY = 0f;
            if (Physics.Raycast(new Vector3(c.x, 200f, c.z), Vector3.down, out var hit, 400f, ~0, QueryTriggerInteraction.Ignore))
                groundY = hit.point.y;
            root.position = new Vector3(c.x, groundY, c.z);
            _boundaryStone = root;

            var rock = DragonRecipe.Core.TintCache.Get(Mat, StoneColor);
            var moss = DragonRecipe.Core.TintCache.Get(Mat, MossColor);
            // 물 위면 수면 위로 섬처럼 넉넉히 솟게
            bool wet = InWater(root.position);
            float baseH = wet ? 5f : 3.5f;
            Piece(root, "Base", new Vector3(0f, wet ? 0.6f : 0.2f, 0f), Quaternion.Euler(0f, 17f, 0f),
                new Vector3(16f, baseH, 16f), RockMesh.Blob(611, 0.22f, 14, 8), true, rock, moss);
            Piece(root, "BaseStep", new Vector3(4.5f, 0.6f, -3.5f), Quaternion.Euler(0f, 63f, 0f),
                new Vector3(7f, baseH * 0.7f, 6f), RockMesh.Blob(617, 0.3f, 11, 7), true, rock, moss);
            float top = baseH * 0.45f;
            // 선돌: 살짝 기울어진 키 큰 돌
            Piece(root, "Menhir", new Vector3(0f, top + 8f, 0f), Quaternion.Euler(3f, 31f, -2f),
                new Vector3(3.4f, 18f, 3f), RockMesh.Blob(631, 0.12f, 12, 10), true, rock, moss);
            DragonRecipe.Food.PreyObstacles.AddCircle(root.gameObject, root.position, 8f);

            // 세 종족 표식: 120도 간격, 각자 바깥(자기 마을 쪽)을 본다
            for (int i = 0; i < 3; i++)
            {
                var tribe = (Tribe)i;
                var dir = DirectionTo(site.id, tribe, i);
                var at = new Vector3(dir.x, 0f, dir.y) * 5.2f + Vector3.up * top;
                LandscapeArt.Place(tribe + "Landmark", root, at, Quaternion.LookRotation(new Vector3(dir.x, 0f, dir.y)), Vector3.one * 0.9f);
            }

            // 꼭대기 불빛
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            glow.name = "Glow";
            DestroyImmediate(glow.GetComponent<Collider>());
            glow.transform.SetParent(root, false);
            glow.transform.localPosition = new Vector3(0f, top + 17.6f, 0f);
            glow.transform.localScale = Vector3.one * 1.3f;
            _boundaryLight = glow.GetComponent<Renderer>();
            _boundaryLight.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Tint(_boundaryLight, TribeLook.NeutralColor);
        }

        /// <summary>그 종족 마을 쪽 방향 (그 둥지에 마을이 없으면 120도 간격 기본 방향)</summary>
        static Vector2 DirectionTo(string nestId, Tribe tribe, int index)
        {
            foreach (var vs in TribeLands.In(nestId))
                if (vs.tribe == tribe && vs.offset.sqrMagnitude > 1f) return vs.offset.normalized;
            float a = (90f + index * 120f) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        static void Piece(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 scale, Mesh mesh, bool collider, params Material[] mats)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mesh.subMeshCount >= mats.Length ? mats : new[] { mats[0] };
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>꼭대기 불빛: 가장 호감도 높은 종족의 단계 색으로 천천히 맥동</summary>
        void UpdateBoundaryStone(TribeState st)
        {
            if (!_boundaryLight) return;
            float best = float.MinValue;
            var bestTribe = Tribe.Human;
            for (int i = 0; i < 3; i++)
            {
                float rep = TribeLogic.Reputation(st, (Tribe)i);
                if (rep > best)
                {
                    best = rep;
                    bestTribe = (Tribe)i;
                }
            }
            var c = TribeLook.Of(TribeLogic.StandingOf(st, bestTribe, Settings));
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 1.2f);
            Tint(_boundaryLight, Color.Lerp(Color.black, c, pulse));
            _boundaryLight.transform.localScale = Vector3.one * (1.2f + 0.15f * pulse);
        }
    }
}
