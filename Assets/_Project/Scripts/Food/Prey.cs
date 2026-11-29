using UnityEngine;

namespace DragonRecipe.Food
{
    /// <summary>
    /// 지상에서 배회하다가 드래곤을 알아채면 도망가는 먹이.
    /// 무리 중 하나가 잡히면 나머지가 흩어진다. 가끔 황금빛 희귀 개체로 나온다.
    /// </summary>
    public class Prey : MonoBehaviour
    {
        public FoodData Data { get; private set; }
        public bool IsAvailable { get; private set; }
        /// <summary>황금빛 희귀 개체 (포만도 2배, 도감에 별)</summary>
        public bool IsRare { get; private set; }
        /// <summary>같은 무리 번호 (-1 = 혼자 다님)</summary>
        public int HerdId { get; set; } = -1;
        /// <summary>지금 흩어져 달아나는 중</summary>
        public bool IsScattering => Time.time < _scatterUntil;
        /// <summary>스킬에 맞아 그 자리에 멈춰 있음 (기절·속박·잠)</summary>
        public bool IsHeld => Time.time < _heldUntil;
        /// <summary>불 스킬에 익음: 잡으면 포만도가 더 크다</summary>
        public bool IsCooked { get; private set; }
        /// <summary>이 동물을 기르는 종족 (없으면 야생). 낚아채면 그 종족이 싫어한다</summary>
        public DragonRecipe.Tribes.Tribe? Owner { get; private set; }
        /// <summary>가축: 무리가 지금 모여 있는 자리. 무리가 옮겨 다니면 따라 바뀐다</summary>
        public Vector3 Home { get; private set; }
        public float HomeRadius { get; private set; }
        public bool HasHome => HomeRadius > 0f;
        /// <summary>익힌 먹이 포만도 배율</summary>
        public const float CookedSatietyMultiplier = 1.5f;

        static readonly Color RareColor = new Color(1f, 0.82f, 0.2f);
        static readonly Color CookedColor = new Color(0.5f, 0.26f, 0.12f);
        public const float RareScale = 1.25f;

        Transform _threat;
        PreySpawner _spawner;
        Renderer[] _parts;
        GameObject _sparkle;
        Renderer _ownerMark;
        Vector3 _wanderDir;
        float _nextTurn;
        float _groundY;
        float _scale = 1f;
        Vector3 _scatterFrom;
        float _scatterUntil = -1f;
        System.Func<Vector3, bool> _inHabitat;
        Vector3 _habitatAnchor;
        bool _habitatHard;
        /// <summary>몸 높이 중 물에 잠기는 비율 (물고기)</summary>
        float _submerge;
        float _bobPhase;
        float _heldUntil = -1f;
        /// <summary>물속을 헤엄치는 먹이: 그 자리 물 깊이 (없으면 수면에 떠 있음)</summary>
        System.Func<Vector3, float> _waterDepth;
        float _swimFraction; // 물 깊이의 어느 만큼에서 헤엄칠지 (0 = 수면, 1 = 바닥)
        float _swimY;

        public void Init(FoodData data, PreySpawner spawner, Transform threat, Renderer[] parts = null, GameObject sparkle = null)
        {
            Data = data;
            _spawner = spawner;
            _threat = threat;
            _parts = parts;
            _sparkle = sparkle;
        }

        /// <summary>
        /// 종족이 기르는 가축으로 만든다: 무리 자리(home) 둘레에 머물고, 몸에 종족 색 띠를 두른다.
        /// </summary>
        public void SetOwner(DragonRecipe.Tribes.Tribe owner, Vector3 home, float radius, Renderer mark, Color markColor)
        {
            Owner = owner;
            Home = home;
            HomeRadius = Mathf.Max(0.1f, radius);
            _ownerMark = mark;
            if (!mark) return;
            DragonRecipe.Core.TintCache.Apply(mark, markColor);
            mark.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 몸통 그림자에 묻힌다
            mark.gameObject.SetActive(true);
        }

        /// <summary>
        /// 서식지를 정한다 (Place 뒤에 부른다). 돌아다니다 벗어나면 anchor 쪽으로 돌아오고,
        /// hard면 (물고기) 도망칠 때도 밖으로 나가지 못한다.
        /// </summary>
        /// <param name="waterDepth">물속을 헤엄치는 먹이(물고기)면 그 자리 물 깊이. 수면 아래 여러 깊이를 오르내린다</param>
        public void SetHabitat(Vector3 anchor, System.Func<Vector3, bool> inHabitat, bool hard,
            System.Func<Vector3, float> waterDepth = null)
        {
            _habitatAnchor = anchor;
            _inHabitat = inHabitat;
            _habitatHard = hard;
            // 물에 사는 먹이는 몸이 대부분 잠기고 등과 머리만 물 위로 나온다
            _submerge = hard ? SubmergeFraction : 0f;
            _bobPhase = Random.Range(0f, Mathf.PI * 2f);
            _waterDepth = waterDepth;
            _swimFraction = Random.Range(0.25f, 0.7f);
            var pos = transform.position;
            _swimY = _waterDepth != null ? SwimTargetY(pos) : RestY;
            pos.y = _swimY;
            transform.position = pos;
        }

        /// <summary>물속에서 헤엄칠 높이: 수면 아래, 바닥 위 (몸이 바닥에 박히지 않게)</summary>
        float SwimTargetY(Vector3 at)
        {
            float depth = Mathf.Max(0f, _waterDepth(at));
            float half = HalfHeight;
            float below = Mathf.Clamp(depth * _swimFraction, half + 0.3f, Mathf.Max(half + 0.3f, depth - half - 0.3f));
            return _groundY - below + Mathf.Sin(Time.time * 1.3f + _bobPhase) * 0.25f;
        }

        /// <summary>무리가 옮겨 감: 모이는 자리를 바꾼다</summary>
        public void MoveHome(Vector3 home) => Home = home;

        public void Place(Vector3 groundPoint, bool rare = false)
        {
            _inHabitat = null;
            _waterDepth = null;
            IsRare = rare;
            _scale = rare ? RareScale : 1f;
            transform.localScale = Vector3.one * _scale;
            IsCooked = false;
            ApplyLook();

            _groundY = groundPoint.y;
            _submerge = 0f;
            transform.position = new Vector3(groundPoint.x, RestY, groundPoint.z);
            transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);
            _wanderDir = transform.forward;
            _nextTurn = 0f;
            _scatterUntil = -1f;
            _heldUntil = -1f;
            IsAvailable = true;
            gameObject.SetActive(true);
        }

        float HalfHeight => Data.bodySize.y * 0.5f * _scale;

        /// <summary>물고기가 잠기는 비율: 몸 높이의 이만큼이 수면 아래</summary>
        public const float SubmergeFraction = 0.62f;

        /// <summary>서 있는 높이. 물에 잠긴 먹이는 가라앉은 채 살짝 출렁인다</summary>
        float RestY
        {
            get
            {
                float y = _groundY + HalfHeight;
                if (_submerge <= 0f) return y;
                float body = Data.bodySize.y * _scale;
                return y - body * _submerge + Mathf.Sin(Time.time * 2.2f + _bobPhase) * body * 0.08f;
            }
        }

        void ApplyLook()
        {
            if (_sparkle) _sparkle.SetActive(IsRare);
            if (_parts == null || Data == null) return;
            var c = IsRare ? Color.Lerp(Data.color, RareColor, 0.7f) : Data.color;
            if (IsCooked) c = Color.Lerp(c, CookedColor, 0.6f);
            // 색별 공유 머티리얼 (PropertyBlock은 SRP Batcher를 끊는다)
            foreach (var r in _parts)
                DragonRecipe.Core.TintCache.Apply(r, c);
        }

        public void MarkCaught()
        {
            IsAvailable = false;
            gameObject.SetActive(false);
        }

        /// <summary>from에서 멀어지는 쪽으로 duration 동안 달아난다 (무리 중 하나가 잡혔을 때)</summary>
        public void Scatter(Vector3 from, float duration)
        {
            if (!IsAvailable || Data.IsStationary) return; // 버섯·멜론은 달아나지 않는다
            _scatterFrom = from;
            _scatterUntil = Time.time + duration;
        }

        /// <summary>duration 동안 그 자리에 멈춘다 (스킬 기절·속박·잠). 이미 멈춰 있으면 더 긴 쪽</summary>
        public void Hold(float duration)
        {
            if (!IsAvailable || duration <= 0f) return;
            _heldUntil = Mathf.Max(_heldUntil, Time.time + duration);
        }

        /// <summary>불 스킬에 익는다 (색이 갈색으로)</summary>
        public void Cook()
        {
            if (!IsAvailable || IsCooked) return;
            IsCooked = true;
            ApplyLook();
        }

        /// <summary>드래곤을 알아채는 거리 (성장 단계 배율 반영)</summary>
        public float AwarenessRadius => Data ? Data.fleeRadius * (_spawner ? _spawner.awarenessScale : 1f) : 0f;

        void Update()
        {
            if (!IsAvailable || Data == null) return;
            if (_sparkle && _sparkle.activeSelf) _sparkle.transform.Rotate(0f, 180f * Time.deltaTime, 0f, Space.World);
            if (IsHeld) return;

            Vector3 move;
            float speed;
            Vector3 toThreat = _threat ? _threat.position - transform.position : Vector3.positiveInfinity;
            Vector3 flatToThreat = new Vector3(toThreat.x, 0, toThreat.z);
            float aware = AwarenessRadius;

            if (IsScattering)
            {
                Vector3 away = transform.position - _scatterFrom;
                away.y = 0f;
                move = away.sqrMagnitude > 0.01f ? away.normalized : transform.forward;
                speed = Mathf.Max(Data.scatterSpeed, Data.fleeSpeed);
            }
            else if (Data.flees && _threat && flatToThreat.magnitude < aware && toThreat.y < aware)
            {
                move = -flatToThreat.normalized;
                speed = Data.fleeSpeed;
            }
            else
            {
                if (Time.time >= _nextTurn)
                {
                    float a = Random.Range(0f, Mathf.PI * 2f);
                    _wanderDir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    _nextTurn = Time.time + Random.Range(2f, 5f);
                    if (_waterDepth != null && Random.value < 0.5f) _swimFraction = Random.Range(0.2f, 0.8f); // 깊이를 바꿔 오르내림
                }
                // 가축은 무리에서 멀어지면 무리 쪽으로 돌아온다
                if (HasHome)
                {
                    Vector3 toHome = Home - transform.position;
                    toHome.y = 0f;
                    if (toHome.sqrMagnitude > HomeRadius * HomeRadius) _wanderDir = toHome.normalized;
                }
                // 서식지를 벗어났으면 돌아온다 (도망치다 나간 뒤 등)
                if (_inHabitat != null && !_inHabitat(transform.position))
                {
                    Vector3 back = _habitatAnchor - transform.position;
                    back.y = 0f;
                    if (back.sqrMagnitude > 0.01f) _wanderDir = back.normalized;
                }
                move = _wanderDir;
                speed = Data.wanderSpeed;
            }

            Vector3 next = transform.position + move * (speed * DragonRecipe.Core.DragonFear.SpeedScale * Time.deltaTime);
            if (_spawner) next = _spawner.ClampToArea(next);
            // 물고기는 물 밖으로 못 나간다: 가장자리에서 멈추고 안쪽으로 방향을 튼다
            if (_habitatHard && _inHabitat != null && !_inHabitat(next) && _inHabitat(transform.position))
            {
                next = transform.position;
                Vector3 back = _habitatAnchor - transform.position;
                back.y = 0f;
                if (back.sqrMagnitude > 0.01f) _wanderDir = back.normalized;
                _nextTurn = Time.time + 1.5f;
            }
            if (_waterDepth != null)
            {
                _swimY = Mathf.MoveTowards(_swimY, SwimTargetY(next), 2f * Time.deltaTime);
                next.y = _swimY;
            }
            else next.y = RestY;
            transform.position = next;
            if (move.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(move), 8f * Time.deltaTime);
        }
    }
}
