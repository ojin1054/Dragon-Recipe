using DragonRecipe.Care;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 드래곤이 어느 종족의 수호신인지 둥지에 세워 보여 주는 깃발 (둥지 화면, 씬에 스스로 붙음).
    /// 수호신은 한 종족만 모실 수 있다(<see cref="TribeLogic.Guardian"/>): 그 종족 색 천과 문장이 걸린 깃대가
    /// 둥지 둘레 돌 기둥 꼭대기에 서고(카메라에서 가리지 않는 곳, R-360), 깃대 끝에는 금빛 드래곤 머리가 앉는다.
    /// 동맹이 맺어지면 땅에서 솟아오르고, 풀리면 가라앉아 사라진다. 다른 종족으로 바뀌면 바꿔 세운다.
    /// 모델은 <c>ArtSource/build_guardian_standards.py</c>의 <c>GuardianStandard_{종족}</c>.
    /// </summary>
    public class NestGuardianStandard : MonoBehaviour
    {
        const float RiseTime = 1.1f;
        const float SinkTime = 0.7f;
        /// <summary>둥지 덩어리 바깥 둘레에서 깃발까지 더 떨어지는 거리 (m)</summary>
        const float RimGap = 0.35f;
        /// <summary>
        /// 깃발이 서는 돌 기둥 꼭대기 (<c>NurseryLedge</c> 모델 좌표, m). 사용자가 둥지 화면에서 깃발을 옮겨 맞춘 자리(R-360 후속 3)가
        /// 바로 이 꼭대기(둥지 오른쪽, 둥지보다 2.4m 위)라서, 드래곤 크기·둥지 크기와 상관없이 늘 여기 세운다 (후속 4: 드레이크일 때 다른 데로 가던 것)
        /// </summary>
        static readonly Vector3 FlagTop = new Vector3(-4.53f, 2.53f, 0.29f);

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
            // 둥지가 자라면(드래곤이 크면) 깃발도 둥지 가장자리를 따라 바깥으로: 둥지 크기가 바뀔 때만 다시 고른다
            if (_standard && !_sinking && _t >= RiseTime && Time.frameCount % 60 == 0 && Mathf.Abs(NestReach() - _pickedReach) > 0.1f)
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
        /// 둥지 덩어리 바깥 둘레(조금 더 바깥까지)를 돌며, 둘레 돌 기둥의 평평한 꼭대기(둥지보다 7m 안쪽으로 높은 곳)나
        /// 둥지 높이와 비슷한 바닥 가운데 카메라에서 깃발이 가리지 않고 화면 오른쪽 위(뷰포트 0.68, 0.52)에 가장 가깝게
        /// 보이는 자리. 돌 꼭대기를 반긴다: 왼쪽은 사절이 서는 바위 턱, 아래는 단추 줄이다. 둥지 바로 앞(달려 나가는 길)은 비운다.
        /// 천은 카메라 쪽을 본다
        /// </summary>
        Vector3 PickSpot(out Quaternion facing)
        {
            var cam = Camera.main;
            Vector3 nest = _ring.position;
            _pickedReach = NestReach();
            float reach = _pickedReach + RimGap;
            _probe ??= new SceneryProbe();
            _probe.Collect(nest, 26f, transform);
            if (FindLedge())
            {
                var top = _ledge.TransformPoint(FlagTop) - Vector3.up * 0.04f;
                facing = FaceCamera(cam, top, Flat(_ring.forward));
                return top;
            }
            if (PickPerch(cam, nest, out var perch)) { facing = FaceCamera(cam, perch, runwayDir: Flat(_ring.forward)); return perch; }
            Vector3 best = nest + (cam ? Flat(cam.transform.right) : Vector3.right) * reach;
            float bestScore = float.MaxValue;
            Vector3 runway = Flat(_ring.forward);
            // 둥지 둘레 돌 기둥 꼭대기에 올라서게 (R-360): 가장자리에서 조금 더 바깥까지 훑고,
            // 둥지보다 높은 평평한 돌 윗면을 반기며, 카메라에서 깃발이 돌에 가리는 자리는 뺀다
            for (int ring = 0; ring < RingSteps.Length; ring++)
            for (int i = 0; i < 72; i++)
            {
                float a = i * 5f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                if (Vector3.Dot(dir, runway) > 0.7f) continue;
                var p = nest + dir * (reach + RingSteps[ring]);
                Vector3 ground = p;
                bool onRock = false;
                if (Surface(p, out var hit))
                {
                    float dy = hit.point.y - nest.y;
                    if (dy < -1.2f || dy > MaxRockRise) continue;
                    if (dy > 0.6f)
                    {
                        // 돌 윗면: 기울어진 옆면이나 모서리에는 세우지 않는다
                        if (hit.normal.y < 0.8f || !Level(hit.point, dir)) continue;
                        onRock = true;
                    }
                    ground = hit.point;
                }
                if (!cam) { best = ground; break; }
                var vp = cam.WorldToViewportPoint(ground + Vector3.up * 1.8f);
                if (vp.z <= 0f || vp.x < 0.45f || vp.x > 0.9f || vp.y < 0.3f || vp.y > 0.85f) continue;
                // 깃발 천(위)이 돌·둥지에 가리면 안 된다. 깃대 밑동이 가리면 덜 좋다
                if (Hidden(cam.transform.position, ground + Vector3.up * 2.2f)) continue;
                float score = Mathf.Abs(vp.x - 0.68f) + Mathf.Abs(vp.y - 0.52f) * 0.7f;
                if (Hidden(cam.transform.position, ground + Vector3.up * 0.4f)) score += 0.25f;
                if (onRock) score -= 0.3f;
                score += RingSteps[ring] * 0.02f;
                if (score < bestScore) { bestScore = score; best = ground; }
            }
            var look = cam ? Flat(cam.transform.position - best) : -runway;
            facing = Quaternion.LookRotation(look);
            return best;
        }

        static Quaternion FaceCamera(Camera cam, Vector3 at, Vector3 runwayDir)
            => Quaternion.LookRotation(cam ? Flat(cam.transform.position - at) : -runwayDir);

        /// <summary>
        /// 둥지 화면 둘레 돌 기둥(<c>NurseryLedge</c> 모델)의 평평한 꼭대기 가운데 (모델 좌표, m)와 넓이 (m²).
        /// 이 모델은 메시를 GPU에만 올려 코드에서 모양을 읽을 수 없어서(R-360 후속 2) 모델 파일을 분석해 적어 둔다.
        /// 모델을 다시 만들면 <c>Resources/Landscape/NurseryLedge.landform</c>에서 위를 보는 면을 묶어 다시 구한다
        /// </summary>
        static readonly Vector4[] LedgeTops =
        {
            new Vector4(4.81f, 1.98f, -0.48f, 4.87f),
            new Vector4(-4.03f, 3.46f, -1.75f, 4.39f),
            new Vector4(-1.73f, 2.60f, -3.49f, 4.33f),
            new Vector4(1.49f, 3.61f, -3.73f, 3.42f),
            new Vector4(-4.53f, 2.53f, 0.29f, 2.22f),
            new Vector4(3.49f, 3.65f, -2.92f, 2.17f),
        };

        Transform _ledge;

        bool FindLedge()
        {
            if (!_ledge && _ring && _ring.parent)
                foreach (Transform t in _ring.parent)
                    if (t.name.StartsWith("NurseryLedge")) { _ledge = t; break; }
            return _ledge;
        }

        /// <summary>
        /// 돌 기둥 꼭대기 가운데 둥지에 덮이지 않고, 화면 오른쪽(드래곤 몸 밖)에 보이며 카메라에서 가리지 않는 곳. 넓은 꼭대기를 반긴다
        /// </summary>
        bool PickPerch(Camera cam, Vector3 nest, out Vector3 perch)
        {
            perch = default;
            if (!FindLedge() || !cam) return false;
            float reach = NestReach();
            float bestScore = float.MaxValue;
            foreach (var top in LedgeTops)
            {
                var p = _ledge.TransformPoint(new Vector3(top.x, top.y, top.z)) - Vector3.up * 0.04f;
                var flat = p - nest;
                flat.y = 0f;
                if (flat.magnitude < reach - 0.2f) continue; // 자란 둥지에 덮였다
                var vp = cam.WorldToViewportPoint(p + Vector3.up * 1.8f);
                if (vp.z <= 0f || vp.x < 0.62f || vp.x > 0.92f || vp.y < 0.3f || vp.y > 0.88f) continue;
                if (Hidden(cam.transform.position, p + Vector3.up * 2.2f)) continue;
                float score = Mathf.Abs(vp.x - 0.76f) + Mathf.Abs(vp.y - 0.58f) * 0.7f - top.w * 0.02f;
                if (score < bestScore) { bestScore = score; perch = p; }
            }
            return bestScore < float.MaxValue;
        }

        /// <summary>둥지 가장자리에서 더 바깥으로 훑는 거리 (m): 둘레 돌 기둥 꼭대기까지 닿게</summary>
        static readonly float[] RingSteps = { 0f, 0.8f, 1.6f, 2.6f, 3.8f };
        /// <summary>둥지보다 이만큼 높은 돌 윗면까지 올라선다 (m)</summary>
        const float MaxRockRise = 7f;

        float _pickedReach = -1f;
        SceneryProbe _probe;

        /// <summary>
        /// 위에서 내려다본 첫 표면 (깃발 자신은 건너뛴다). 둥지 둘레 돌 기둥은 충돌체 없이 그려지기만 하는 메시가 많아서(R-360 후속)
        /// 물리 광선과 둘레 메시 삼각형 광선 가운데 가까운 쪽을 쓴다
        /// </summary>
        bool Surface(Vector3 p, out RaycastHit surface)
        {
            surface = default;
            float nearest = float.MaxValue;
            // 돌 꼭대기 바로 위에서 쏜다 (나무 잎·굴 천장 같은 더 높은 것에 먼저 맞지 않게)
            var from = p + Vector3.up * (MaxRockRise + 1.5f);
            foreach (var h in Physics.RaycastAll(from, Vector3.down, 40f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Ignored(h)) continue;
                if (h.distance < nearest) { nearest = h.distance; surface = h; }
            }
            if (_probe != null && _probe.Cast(from, Vector3.down, Mathf.Min(40f, nearest), out float d, out var n) && d < nearest)
            {
                nearest = d;
                surface.point = from + Vector3.down * d;
                surface.normal = n;
            }
            return nearest < float.MaxValue;
        }

        /// <summary>돌 윗면이 깃발 받침(반지름 0.45m)만큼 고른지: 둘레 네 점이 거의 같은 높이</summary>
        bool Level(Vector3 top, Vector3 dir)
        {
            var side = new Vector3(-dir.z, 0f, dir.x);
            foreach (var o in new[] { dir, -dir, side, -side })
            {
                if (!Surface(top + o * 0.45f, out var h) || Mathf.Abs(h.point.y - top.y) > 0.35f) return false;
            }
            return true;
        }

        /// <summary>
        /// 판정에서 빼는 충돌체: 깃발 자신, 그리고 보이지 않는 것(렌더러가 없거나 꺼진 것).
        /// 둥지 화면 씬에는 모습을 끈 옛 동굴의 벽·천장 상자 충돌체가 남아 있어서(R-360 후속 2) 그 위에 서거나 그것에 가렸다고 보면 안 된다
        /// </summary>
        bool Ignored(RaycastHit h)
        {
            if (_standard && h.transform.IsChildOf(_standard)) return true;
            var rend = h.collider.GetComponent<Renderer>();
            return !rend || !rend.enabled;
        }

        /// <summary>카메라에서 그 점 사이를 무언가(돌·둥지·드래곤)가 막는지 (깃발 자신은 빼고)</summary>
        bool Hidden(Vector3 eye, Vector3 point)
        {
            var to = point - eye;
            float dist = to.magnitude - 0.3f;
            if (dist <= 0f) return false;
            foreach (var h in Physics.RaycastAll(eye, to.normalized, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (Ignored(h)) continue;
                return true;
            }
            return _probe != null && _probe.Cast(eye, to.normalized, dist, out _, out _);
        }

        /// <summary>
        /// 둥지 둘레 경치 메시(충돌체가 없어도)에 광선을 쏘는 도우미. 둥지 가운데에서 radius 안에 걸친 메시의 삼각형을
        /// 월드 좌표로 한 번 모아 두고, 광선마다 메시 상자 → 삼각형 순으로 맞춰 본다. 드래곤·둥지 깔개·깃발·펫말·사절·화면 글자는 뺀다
        /// </summary>
        sealed class SceneryProbe
        {
            sealed class Part { public Bounds box; public Vector3[] tri; }
            readonly System.Collections.Generic.List<Part> _parts = new System.Collections.Generic.List<Part>();
            Vector3 _center;
            float _radius;
            bool _ready;

            public void Collect(Vector3 center, float radius, Transform own)
            {
                if (_ready && (center - _center).sqrMagnitude < 0.01f && Mathf.Abs(radius - _radius) < 0.01f) return;
                _ready = true;
                _center = center;
                _radius = radius;
                _parts.Clear();
                var dragon = FindAnyObjectByType<NestDragonView>();
                var area = new Bounds(center, new Vector3(radius * 2f, 200f, radius * 2f));
                foreach (var mf in FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                {
                    var mesh = mf.sharedMesh;
                    var rend = mf.GetComponent<MeshRenderer>();
                    if (!mesh || !rend || !rend.enabled || !mesh.isReadable) continue;
                    var t = mf.transform;
                    if (own && t.IsChildOf(own)) continue;
                    if (dragon && t.IsChildOf(dragon.transform)) continue;
                    if (Skip(t)) continue;
                    var b = rend.bounds;
                    if (!b.Intersects(area)) continue;
                    var v = mesh.vertices;
                    var idx = mesh.triangles;
                    if (idx.Length > 60000 * 3) continue;
                    var m = t.localToWorldMatrix;
                    var keep = new System.Collections.Generic.List<Vector3>();
                    float r2 = (radius + 4f) * (radius + 4f);
                    for (int i = 0; i + 2 < idx.Length; i += 3)
                    {
                        var a = m.MultiplyPoint3x4(v[idx[i]]);
                        var c = m.MultiplyPoint3x4(v[idx[i + 1]]);
                        var d = m.MultiplyPoint3x4(v[idx[i + 2]]);
                        var mid = (a + c + d) / 3f - center;
                        if (mid.x * mid.x + mid.z * mid.z > r2) continue;
                        keep.Add(a); keep.Add(c); keep.Add(d);
                    }
                    if (keep.Count == 0) continue;
                    var box = new Bounds(keep[0], Vector3.zero);
                    foreach (var p in keep) box.Encapsulate(p);
                    box.Expand(0.05f);
                    _parts.Add(new Part { box = box, tri = keep.ToArray() });
                }
            }

            /// <summary>둥지 깔개·펫말·사절·말풍선처럼 깃발 자리와 상관없는 것</summary>
            static bool Skip(Transform t)
            {
                for (var p = t; p; p = p.parent)
                {
                    string n = p.name;
                    if (n == DragonRecipe.Nests.NestBed.ArtName || n == "WatchSigns" || n.StartsWith("WatchSign_") || n == "NestEnvoys" || n == "NestGuardianStandard")
                        return true;
                    if (p.GetComponent<Canvas>()) return true;
                }
                return false;
            }

            /// <summary>광선이 처음 닿는 거리와 그 면의 법선 (위를 보게 맞춘다)</summary>
            public bool Cast(Vector3 from, Vector3 dir, float max, out float dist, out Vector3 normal)
            {
                dist = max;
                normal = Vector3.up;
                bool any = false;
                var ray = new Ray(from, dir);
                foreach (var part in _parts)
                {
                    if (!part.box.IntersectRay(ray, out float enter) || enter > dist) continue;
                    var tri = part.tri;
                    for (int i = 0; i < tri.Length; i += 3)
                    {
                        if (!Hit(from, dir, tri[i], tri[i + 1], tri[i + 2], out float d) || d >= dist) continue;
                        dist = d;
                        normal = Vector3.Cross(tri[i + 1] - tri[i], tri[i + 2] - tri[i]).normalized;
                        if (Vector3.Dot(normal, dir) > 0f) normal = -normal;
                        any = true;
                    }
                }
                return any;
            }

            /// <summary>Möller–Trumbore 광선-삼각형 (양면)</summary>
            static bool Hit(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
            {
                t = 0f;
                var e1 = b - a;
                var e2 = c - a;
                var p = Vector3.Cross(d, e2);
                float det = Vector3.Dot(e1, p);
                if (det > -1e-7f && det < 1e-7f) return false;
                float inv = 1f / det;
                var s = o - a;
                float u = Vector3.Dot(s, p) * inv;
                if (u < 0f || u > 1f) return false;
                var q = Vector3.Cross(s, e1);
                float v = Vector3.Dot(d, q) * inv;
                if (v < 0f || u + v > 1f) return false;
                t = Vector3.Dot(e2, q) * inv;
                return t > 1e-4f;
            }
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
