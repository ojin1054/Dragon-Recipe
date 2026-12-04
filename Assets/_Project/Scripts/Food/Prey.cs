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
        /// <summary>둥지 사이 길목에 사는 야생 무리 (주인 없음). 제 자리 둘레에 머물고, 드래곤이 멀면 쉰다</summary>
        public bool Roams { get; private set; }
        /// <summary>길목 동물이 쉬는 거리: 드래곤이 이보다 멀면 움직이지 않는다 (먼 동물 계산 줄이기)</summary>
        public const float RoamSleepDistance = 450f;
        /// <summary>익힌 먹이 포만도 배율</summary>
        public const float CookedSatietyMultiplier = 1.5f;

        static readonly Color RareColor = new Color(1f, 0.82f, 0.2f);
        static readonly Color CookedColor = new Color(0.5f, 0.26f, 0.12f);
        public const float RareScale = 1.25f;
        /// <summary>업그레이드로 커진 배율 (희귀 크기와 별개). 먹이 양도 이만큼 커진다</summary>
        public float SizeScale { get; private set; } = 1f;

        Transform _threat;
        PreySpawner _spawner;
        Renderer[] _parts;
        bool _hasCoatPalette;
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
        float _swimFraction; // 물 깊이의 어느 만큼에서 헤엄칠지 (0 = 수면 바로 아래, 지느러미가 물 위로)
        float _swimY;
        bool _jumping;
        float _jumpT;
        Vector3 _jumpDir;
        float _nextJump;
        float _nextRipple;

        /// <summary>물속을 헤엄치는 물고기</summary>
        public bool IsFish => _waterDepth != null;
        /// <summary>물 위로 튀어 오른 중</summary>
        public bool IsJumping => _jumping;

        public void Init(FoodData data, PreySpawner spawner, Transform threat, Renderer[] parts = null, GameObject sparkle = null, bool hasCoatPalette = false)
        {
            Data = data;
            _spawner = spawner;
            _threat = threat;
            _parts = parts;
            _hasCoatPalette = hasCoatPalette;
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

        /// <summary>길목 야생 무리로 만든다: 주인 없이 자리(home) 둘레에 머문다</summary>
        public void SetRoamHome(Vector3 home, float radius)
        {
            Owner = null;
            Home = home;
            HomeRadius = Mathf.Max(0.1f, radius);
            Roams = true;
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
            // 대부분 수면 바로 아래에서 헤엄쳐 하늘에서도 등지느러미와 물결이 보인다
            _swimFraction = 0f;
            _jumping = false;
            _nextJump = Time.time + Random.Range(FishRules.JumpDelayMin, FishRules.JumpDelayMax);
            _nextRipple = Time.time + Random.value * FishRules.RippleInterval;
            var pos = transform.position;
            _swimY = _waterDepth != null ? SwimTargetY(pos) : RestY;
            pos.y = _swimY;
            transform.position = pos;
        }

        /// <summary>물속에서 헤엄칠 높이: 수면 아래, 바닥 위 (몸이 바닥에 박히지 않게)</summary>
        float SwimTargetY(Vector3 at)
        {
            float half = HalfHeight;
            if (_swimFraction <= 0f)
                return CruiseY + Mathf.Sin(Time.time * 1.3f + _bobPhase) * FishRules.CruiseBob;
            float depth = Mathf.Max(0f, _waterDepth(at));
            float below = Mathf.Clamp(depth * _swimFraction, half + 0.3f, Mathf.Max(half + 0.3f, depth - half - 0.3f));
            return _groundY - below + Mathf.Sin(Time.time * 1.3f + _bobPhase) * 0.25f;
        }

        /// <summary>수면 바로 아래 헤엄치는 높이 (출렁임 빼고)</summary>
        float CruiseY => _groundY - FishRules.CruiseBelow(HalfHeight);

        /// <summary>무리가 옮겨 감: 모이는 자리를 바꾼다</summary>
        public void MoveHome(Vector3 home) => Home = home;

        public void Place(Vector3 groundPoint, bool rare = false)
        {
            _inHabitat = null;
            _waterDepth = null;
            IsRare = rare;
            // 야생 동물은 업그레이드(살찐 사냥감)만큼 크다. 종족 가축은 그대로
            SizeScale = Owner == null && _spawner ? Mathf.Max(0.1f, _spawner.sizeScale) : 1f;
            _scale = (rare ? RareScale : 1f) * SizeScale;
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
            _jumping = false;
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
            var c = _hasCoatPalette ? Color.white : Data.color;
            if (IsRare) c = Color.Lerp(c, RareColor, 0.7f);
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
        public float AwarenessRadius => Data ? Data.fleeRadius * (_spawner ? _spawner.AwarenessNow : 1f) : 0f;

        void Update()
        {
            if (!IsAvailable || Data == null) return;
            if (_sparkle && _sparkle.activeSelf) _sparkle.transform.Rotate(0f, 180f * Time.deltaTime, 0f, Space.World);
            if (IsHeld) return;
            if (IsFish && FishSurfaceLife()) return;
            if (Roams && _threat && (_threat.position - transform.position).sqrMagnitude > RoamSleepDistance * RoamSleepDistance) return;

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
                if (IsFish) _swimFraction = 0f; // 수면을 가르며 달아난다
            }
            else
            {
                if (Time.time >= _nextTurn)
                {
                    float a = Random.Range(0f, Mathf.PI * 2f);
                    _wanderDir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                    _nextTurn = Time.time + Random.Range(2f, 5f);
                    // 가끔 깊이 들어갔다가 다시 수면 가까이로 올라온다
                    if (IsFish) _swimFraction = Random.value < FishRules.DeepChance ? Random.Range(0.3f, 0.7f) : 0f;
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

            // 뭍짐승이 물에 들어가면 느려지고 헤엄친다
            float wade = _waterDepth == null && _submerge <= 0f ? WadeDepthAt(transform.position) : 0f;
            speed *= DragonRecipe.Flight.WaterRules.WadeSpeed(wade);
            Vector3 next = transform.position + move * (speed * DragonRecipe.Core.DragonFear.ScaleAt(transform.position) * Time.deltaTime);
            if (_spawner) next = _spawner.ClampFor(this, next);
            next = AvoidObstacles(transform.position, next, ref move);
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
            else
            {
                // 물속에서는 몸이 잠기고 헤엄치듯 까딱거린다. 지나간 자리에 물결이 인다
                float drop = DragonRecipe.Flight.WaterRules.WadeDrop(wade, HalfHeight * 2f);
                _wadeDrop = Mathf.MoveTowards(_wadeDrop, drop, 1.5f * Time.deltaTime);
                IsSwimming = _wadeDrop > 0.02f;
                float bob = IsSwimming ? Mathf.Sin(Time.time * 5f + _bobPhase) * 0.06f * Mathf.Clamp01(_wadeDrop * 4f) : 0f;
                next.y = RestY - _wadeDrop + bob;
                if (IsSwimming && speed > 0.05f && Time.time >= _nextWadeRipple)
                {
                    _nextWadeRipple = Time.time + 0.45f;
                    DragonRecipe.Skills.SkillFx.Ring(new Vector3(next.x, _groundY + 0.12f, next.z), SwimRipple, Mathf.Max(0.8f, BodyRadius * 1.6f), 0.55f);
                }
            }
            transform.position = next;
            if (move.sqrMagnitude > 0.001f)
            {
                var look = Quaternion.LookRotation(move);
                // 헤엄칠 때는 몸이 좌우로 살짝 흔들린다
                if (IsSwimming) look *= Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 5f + _bobPhase) * 7f);
                transform.rotation = Quaternion.Slerp(transform.rotation, look, 8f * Time.deltaTime);
            }
        }

        static readonly Color SwimRipple = new Color(0.7f, 0.88f, 1f);
        float _wadeDrop;
        float _nextWadeRipple;
        /// <summary>뭍짐승이 지금 물에 들어가 헤엄치는 중</summary>
        public bool IsSwimming { get; private set; }

        /// <summary>이 자리의 물 깊이 (연못 밖이면 0)</summary>
        float WadeDepthAt(Vector3 p)
        {
            var map = _spawner ? _spawner.Habitats : null;
            return map != null ? DragonRecipe.Flight.WaterRules.DepthAt(map.ponds, p) : 0f;
        }

        /// <summary>
        /// 나무 · 바위 · 벽 · 집을 뚫고 지나가지 않게: 막히면 벽을 따라 미끄러지고,
        /// 그쪽도 막혔으면 이번엔 멈추고 튕겨 나오는 쪽으로 방향을 바꾼다 (물고기는 물속이라 빼고)
        /// </summary>
        Vector3 AvoidObstacles(Vector3 from, Vector3 next, ref Vector3 move)
        {
            if (IsFish || _habitatHard) return next;
            Vector3 step = next - from;
            step.y = 0f;
            float len = step.magnitude;
            if (len < 1e-5f) return next;
            Vector3 dir = step / len;
            float r = BodyRadius;
            float dist = len + ObstacleSkin;
            var origin = new Vector3(from.x, _groundY + Mathf.Max(HalfHeight, r + 0.15f), from.z);
            if (!PreyObstacles.Blocked(origin, dir, r, dist, out var normal)) return next;

            Vector3 slide = PreyObstacles.Slide(dir, normal);
            if (slide != Vector3.zero && !PreyObstacles.Blocked(origin, slide, r, dist, out _))
            {
                move = slide;
                if (!IsScattering) _wanderDir = slide;
                return new Vector3(from.x + slide.x * len, next.y, from.z + slide.z * len);
            }
            // 구석: 그 자리에 서서 벽에서 멀어지는 쪽으로 돈다
            var away = Vector3.Reflect(dir, normal);
            away.y = 0f;
            _wanderDir = away.sqrMagnitude > 0.01f ? away.normalized : -dir;
            _nextTurn = Time.time + Random.Range(1.5f, 3f);
            if (IsScattering) _scatterFrom = from - _wanderDir; // 흩어지던 중이면 빠져나오는 쪽으로
            move = _wanderDir;
            return new Vector3(from.x, next.y, from.z);
        }

        /// <summary>장애물에 부딪히는 몸 반지름 (수평)</summary>
        float BodyRadius => Mathf.Clamp(Mathf.Min(Data.bodySize.x, Data.bodySize.z) * 0.5f * _scale, 0.15f, 1f);

        /// <summary>장애물 앞에서 이만큼 띄워 멈춘다</summary>
        const float ObstacleSkin = 0.15f;

        /// <summary>
        /// 물고기의 수면 연출: 물결을 남기고, 가끔 물 위로 튀어 오른다.
        /// 뛰는 중이면 이번 프레임 움직임을 여기서 끝냈으므로 true.
        /// </summary>
        bool FishSurfaceLife()
        {
            float now = Time.time;
            if (_jumping) return StepJump();

            bool nearSurface = _swimFraction <= 0f && Mathf.Abs(_swimY - CruiseY) < 0.3f;
            if (nearSurface && now >= _nextRipple)
            {
                bool fleeing = IsScattering || (_threat && (transform.position - _threat.position).sqrMagnitude < AwarenessRadius * AwarenessRadius);
                _nextRipple = now + (fleeing ? FishRules.FleeRippleInterval : FishRules.RippleInterval) * Random.Range(0.8f, 1.2f);
                var at = transform.position;
                FishRipple.Spawn(new Vector3(at.x, _groundY + 0.05f, at.z), (fleeing ? 1.4f : 1f) * _scale);
            }
            if (nearSurface && !IsScattering && now >= _nextJump)
            {
                _jumping = true;
                _jumpT = 0f;
                var f = transform.forward;
                f.y = 0f;
                _jumpDir = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
                Splash(0.6f);
                return StepJump();
            }
            return false;
        }

        bool StepJump()
        {
            _jumpT += Time.deltaTime;
            float u = _jumpT / FishRules.JumpDuration;
            var pos = transform.position;
            var next = pos + _jumpDir * (FishRules.JumpSpeed * Time.deltaTime);
            if (_inHabitat != null && !_inHabitat(next)) next = pos; // 연못 밖으로는 안 떨어진다
            if (_spawner) next = _spawner.ClampFor(this, next);
            next.y = CruiseY + FishRules.JumpLift(u);
            transform.position = next;
            transform.rotation = Quaternion.LookRotation(_jumpDir) * Quaternion.Euler(-FishRules.JumpPitch(u), 0f, 0f);
            if (u < 1f) return true;

            _jumping = false;
            _swimY = next.y;
            _nextJump = Time.time + Random.Range(FishRules.JumpDelayMin, FishRules.JumpDelayMax);
            transform.rotation = Quaternion.LookRotation(_jumpDir);
            Splash(1f);
            return true;
        }

        /// <summary>물 위로 나오거나 떨어질 때 물보라</summary>
        void Splash(float strength)
        {
            var at = new Vector3(transform.position.x, _groundY + 0.05f, transform.position.z);
            FishRipple.Spawn(at, 1.6f * _scale, 0.8f);
            int drops = Mathf.RoundToInt(4 + 4 * strength);
            for (int i = 0; i < drops; i++)
            {
                var side = Random.insideUnitCircle * 0.8f;
                DragonRecipe.Skills.SkillFx.Puff(at, new Vector3(side.x, Random.Range(2.5f, 4.5f) * strength + 1f, side.y),
                    0.18f, 0.04f, 0.5f, DragonRecipe.Skills.SkillFx.Vary(FishRipple.WaterColor, 0.08f));
            }
        }
    }
}
