using DragonRecipe.Care;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 드래곤이 어느 종족의 수호신인지 둥지에 세워 보여 주는 깃발 (둥지 화면, 씬에 스스로 붙음).
    /// 수호신은 한 종족만 모실 수 있다(<see cref="TribeLogic.Guardian"/>): 그 종족 색 천과 문장이 걸린 깃대가
    /// 둥지 가장자리 돌무더기 위에 서고, 깃대 끝에는 금빛 드래곤 머리가 앉는다.
    /// 동맹이 맺어지면 땅에서 솟아오르고, 풀리면 가라앉아 사라진다. 다른 종족으로 바뀌면 바꿔 세운다.
    /// 모델은 <c>ArtSource/build_guardian_standards.py</c>의 <c>GuardianStandard_{종족}</c>.
    /// </summary>
    public class NestGuardianStandard : MonoBehaviour
    {
        const float RiseTime = 1.1f;
        const float SinkTime = 0.7f;
        /// <summary>둥지 덩어리 바깥 둘레에서 깃발까지 더 떨어지는 거리 (m)</summary>
        const float RimGap = 0.35f;

        Transform _ring, _nestArt, _standard;
        Tribe? _shown;
        Tribe? _target;
        float _t;
        bool _sinking;
        float _height = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach();

        static void Attach()
        {
            if (FindAnyObjectByType<NestGuardianStandard>() || !FindAnyObjectByType<NestDragonView>()) return;
            new GameObject("NestGuardianStandard").AddComponent<NestGuardianStandard>();
        }

        void OnEnable() => DragonCare.TribesChanged += Refresh;
        void OnDisable() => DragonCare.TribesChanged -= Refresh;

        void Start()
        {
            var ring = GameObject.Find("World/NestRing");
            _ring = ring ? ring.transform : null;
            Refresh();
            // 처음 둥지에 들어왔을 때는 이미 서 있는 모습으로
            if (_standard && !_sinking) _t = RiseTime;
            Pose();
        }

        void Refresh()
        {
            if (!DragonCare.IsLoaded || !_ring) return;
            _target = TribeLogic.Guardian(DragonCare.Tribes, out var t) ? t : (Tribe?)null;
            if (_target == _shown) { if (_sinking && _standard) { _sinking = false; _t = RiseTime * Mathf.Clamp01(_height); } return; }
            if (_standard) { _sinking = true; _t = SinkTime * (1f - Mathf.Clamp01(_height)); } // 지금 깃발을 거두고 나서 새로 세운다
            else Raise();
        }

        void Raise()
        {
            _shown = _target;
            _sinking = false;
            _t = 0f;
            if (_target == null) return;
            var tribe = _target.Value;
            Vector3 spot = PickSpot(out var facing);
            _standard = DragonRecipe.Nests.LandscapeArt.Place("GuardianStandard_" + tribe, transform, spot, facing, Vector3.one);
            if (_standard) _standard.name = "GuardianStandard_" + tribe;
        }

        void Update()
        {
            // 둥지가 자라면(드래곤이 크면) 깃발도 둥지 가장자리를 따라 바깥으로
            if (_standard && !_sinking && _t >= RiseTime && Time.frameCount % 30 == 0)
                _standard.SetPositionAndRotation(PickSpot(out var face), face);
            if (!_standard) return;
            _t += Time.deltaTime;
            if (_sinking && _t >= SinkTime)
            {
                Destroy(_standard.gameObject);
                _standard = null;
                _shown = null;
                Raise();
            }
            Pose();
        }

        /// <summary>솟아오를 때는 땅에서 뻗어 올라 살짝 넘쳤다 자리 잡고, 가라앉을 때는 줄어들며 땅속으로</summary>
        void Pose()
        {
            if (!_standard) return;
            float k;
            if (_sinking) k = 1f - Mathf.Clamp01(_t / SinkTime);
            else
            {
                float u = Mathf.Clamp01(_t / RiseTime);
                k = u < 1f ? 1f + Mathf.Sin(u * Mathf.PI * 1.3f) * 0.08f * (1f - u) - Mathf.Pow(1f - u, 3f) : 1f;
                k = Mathf.Max(0f, k);
            }
            _height = k;
            _standard.localScale = new Vector3(Mathf.Lerp(0.6f, 1f, Mathf.Min(1f, k)), Mathf.Max(0.001f, k), Mathf.Lerp(0.6f, 1f, Mathf.Min(1f, k)));
        }

        /// <summary>
        /// 둥지 덩어리 바깥 둘레를 돌며 바닥이 둥지 높이와 비슷하고, 화면 오른쪽 위(뷰포트 0.68, 0.52)에 가장 가깝게
        /// 보이는 자리: 왼쪽은 사절이 서는 바위 턱, 아래는 단추 줄이다. 둥지 바로 앞(달려 나가는 길)은 비운다.
        /// 천은 카메라 쪽을 본다
        /// </summary>
        Vector3 PickSpot(out Quaternion facing)
        {
            var cam = Camera.main;
            Vector3 nest = _ring.position;
            float reach = NestReach() + RimGap;
            Vector3 best = nest + (cam ? Flat(cam.transform.right) : Vector3.right) * reach;
            float bestScore = float.MaxValue;
            Vector3 runway = Flat(_ring.forward);
            for (int i = 0; i < 72; i++)
            {
                float a = i * 5f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                if (Vector3.Dot(dir, runway) > 0.7f) continue;
                var p = nest + dir * reach;
                Vector3 ground = p;
                if (Physics.Raycast(p + Vector3.up * 20f, Vector3.down, out var hit, 40f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (Mathf.Abs(hit.point.y - nest.y) > 1.2f) continue;
                    ground = hit.point;
                }
                if (!cam) { best = ground; break; }
                var vp = cam.WorldToViewportPoint(ground + Vector3.up * 1.8f);
                if (vp.z <= 0f || vp.x < 0.45f || vp.x > 0.9f || vp.y < 0.3f || vp.y > 0.85f) continue;
                float score = Mathf.Abs(vp.x - 0.68f) + Mathf.Abs(vp.y - 0.52f) * 0.7f;
                if (score < bestScore) { bestScore = score; best = ground; }
            }
            var look = cam ? Flat(cam.transform.position - best) : -runway;
            facing = Quaternion.LookRotation(look);
            return best;
        }

        /// <summary>둥지 덩어리(자라는 둥지 아트)의 바닥 반지름: 둥지가 커지면 깃발도 바깥으로 물러난다</summary>
        float NestReach()
        {
            if (!_nestArt)
            {
                var growth = _ring.parent ? _ring.parent.GetComponentInChildren<DragonRecipe.Nests.NestBedGrowth>() : null;
                _nestArt = growth ? growth.transform : _ring;
            }
            float r = 0f;
            foreach (var rend in _nestArt.GetComponentsInChildren<Renderer>())
            {
                if (!rend.enabled) continue;
                var b = rend.bounds;
                r = Mathf.Max(r, Vector2.Distance(new Vector2(b.min.x, b.min.z), new Vector2(_ring.position.x, _ring.position.z)) * 0.7071f,
                                 Vector2.Distance(new Vector2(b.max.x, b.max.z), new Vector2(_ring.position.x, _ring.position.z)) * 0.7071f);
            }
            return Mathf.Clamp(r, DragonRecipe.Nests.NestBed.BedRadius, 9f);
        }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.sqrMagnitude < 1e-6f ? Vector3.forward : v.normalized;
        }
    }
}
