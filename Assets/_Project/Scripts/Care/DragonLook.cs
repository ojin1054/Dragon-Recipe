using System.Collections.Generic;
using DragonRecipe.Food;
using DragonRecipe.Flight;
using UnityEngine;

namespace DragonRecipe.Care
{
    /// <summary>
    /// 먹은 먹이에 따라 드래곤 몸 색이 조금씩 물들고, 성체가 되면 모습(뿔·지느러미·불꽃·잎·수정)이 붙는다.
    /// 둥지 / 비행 드래곤 모두에 붙인다. 글 없이 "어느 쪽으로 자라는지"를 보여 주는 장치.
    /// </summary>
    public class DragonLook : MonoBehaviour
    {
        [Tooltip("드래곤 모델 루트 (비우면 자식 'Model')")]
        public Transform model;
        [Tooltip("어릴 때 → 다 자랐을 때 먹이 색이 몸에 스미는 정도")]
        public float minTint = 0.15f;
        public float maxTint = 0.7f;
        public float refreshInterval = 0.5f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        readonly List<Renderer> _body = new List<Renderer>();
        readonly List<Renderer> _wing = new List<Renderer>();
        Color _bodyBase = new Color(0.3f, 0.65f, 0.55f);
        Color _wingBase = new Color(0.85f, 0.55f, 0.35f);
        Material _decoMat;
        MaterialPropertyBlock _block;
        Transform _deco;
        DragonForm _decoForm = (DragonForm)(-1);
        readonly List<Transform> _flames = new List<Transform>();
        float _nextRefresh;
        readonly List<Renderer> _crest = new List<Renderer>();
        Color _crestBase;
        (DragonForm, Color, Color, Color)? _painted;

        public static Color TraitColor(FoodTrait t) => t switch
        {
            FoodTrait.Earth => new Color(0.62f, 0.44f, 0.26f),
            FoodTrait.Water => new Color(0.25f, 0.5f, 0.92f),
            FoodTrait.Fire => new Color(1f, 0.45f, 0.1f),
            FoodTrait.Wind => new Color(0.45f, 0.85f, 0.72f),
            FoodTrait.Light => new Color(1f, 0.85f, 0.35f),
            FoodTrait.Dark => new Color(0.45f, 0.3f, 0.72f),
            _ => new Color(0.38f, 0.78f, 0.3f)
        };

        public static Color FormColor(DragonForm f) => f switch
        {
            DragonForm.Hunter => TraitColor(FoodTrait.Earth),
            DragonForm.Tide => TraitColor(FoodTrait.Water),
            DragonForm.Ember => TraitColor(FoodTrait.Fire),
            DragonForm.Grove => TraitColor(FoodTrait.Wind),
            DragonForm.Prism => new Color(0.82f, 0.62f, 1f),
            DragonForm.Radiant => TraitColor(FoodTrait.Light),
            DragonForm.Umbra => TraitColor(FoodTrait.Dark),
            _ => new Color(0.3f, 0.65f, 0.55f)
        };

        /// <summary>먹은 성질 비율로 섞은 색 (아무것도 안 먹었으면 base)</summary>
        public static Color DietColor(DragonState s, Color fallback)
        {
            float total = s.TotalTraits;
            if (total <= 0f) return fallback;
            var c = new Color(0, 0, 0, 1);
            foreach (var t in s.traits)
            {
                var tc = TraitColor(t.trait);
                float w = t.amount / total;
                c.r += tc.r * w;
                c.g += tc.g * w;
                c.b += tc.b * w;
            }
            return c;
        }

        DragonStageSkin _skin;

        void Awake()
        {
            if (!model) model = transform.Find("Model");
            if (!model) model = transform;
            if (!GetComponent<DragonWounds>()) gameObject.AddComponent<DragonWounds>().model = model; // 다치면 몸에 상처
            _skin = new DragonStageSkin(model);
            _block = new MaterialPropertyBlock();
            CacheSkinMaterials();
        }

        void CacheSkinMaterials()
        {
            _body.Clear();
            _wing.Clear();
            _crest.Clear();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeSelf) continue;
                var name = r.sharedMaterial ? r.sharedMaterial.name : "";
                if (name.StartsWith("M_DragonBody"))
                {
                    _body.Add(r);
                    _bodyBase = r.sharedMaterial.color;
                    _decoMat ??= r.sharedMaterial;
                }
                else if (name.StartsWith("M_DragonWing"))
                {
                    _wing.Add(r);
                    _wingBase = r.sharedMaterial.color;
                }
                else if (name == "Apricot_jade")
                {
                    _crest.Add(r);
                    _crestBase = r.sharedMaterial.color;
                }
            }
        }

        void OnEnable()
        {
            _painted = null;
            DragonCare.StageChanged += OnStageChanged;
        }

        void OnDisable() => DragonCare.StageChanged -= OnStageChanged;

        /// <summary>단계·모습이 바뀜 (개발자 모드 포함): 0.5초를 기다리지 않고 바로 다시 칠한다</summary>
        void OnStageChanged(GrowthStage stage)
        {
            if (!DragonCare.IsLoaded) return;
            _painted = null;
            _nextRefresh = Time.unscaledTime + refreshInterval;
            Refresh(DragonCare.State, DragonCare.Config.care);
        }

        void Update()
        {
            AnimateFlames();
            if (Time.unscaledTime < _nextRefresh || !DragonCare.IsLoaded) return;
            _nextRefresh = Time.unscaledTime + refreshInterval;
            Refresh(DragonCare.State, DragonCare.Config.care);
        }

        public void Refresh(DragonState s, CareSettings c)
        {
            var stage = DragonCare.Config ? DragonCare.Config.StageData(s.stage) : null;
            if (_skin.Set(stage ? stage.skinModel : null))
            {
                CacheSkinMaterials();
                _painted = null;
            }
            Color body, wing;
            Color crest = _crestBase;
            if (s.stage == GrowthStage.Juvenile && CareLogic.DominantTrait(s, out var trait, out float share) && share > 0f)
            {
                (body, wing, crest) = DrakeColors(trait);
            }
            else if (s.form != DragonForm.None)
            {
                var fc = FormColor(s.form);
                body = Color.Lerp(_bodyBase, fc, 0.75f);
                wing = Color.Lerp(_wingBase, Color.Lerp(fc, Color.white, 0.25f), 0.6f);
            }
            else
            {
                float grow = Mathf.Clamp01(s.growthXp / Mathf.Max(1f, c.xpToAdult));
                float k = s.TotalTraits > 0f ? Mathf.Lerp(minTint, maxTint, grow) : 0f;
                var diet = DietColor(s, _bodyBase);
                body = Color.Lerp(_bodyBase, diet, k);
                wing = Color.Lerp(_wingBase, Color.Lerp(diet, Color.white, 0.25f), k * 0.6f);
            }
            UpdateArmor();
            var palette = (s.form, body, wing, crest);
            if (_painted.HasValue && _painted.Value.Equals(palette)) return;
            _painted = palette;
            Paint(_crest, crest);
            Paint(_body, body);
            Paint(_wing, wing);
            BuildDecorations(s.form);
        }

        // Body, wing membrane and crest. Wind keeps the original Windblade palette.
        static (Color, Color, Color) DrakeColors(FoodTrait trait) => trait switch
        {
            FoodTrait.Fire  => (Rgb(171, 61, 49), Rgb(255, 157, 63), Rgb(87, 44, 52)),
            FoodTrait.Water => (Rgb(43, 103, 154), Rgb(120, 218, 226), Rgb(34, 68, 113)),
            FoodTrait.Earth => (Rgb(137, 99, 66), Rgb(211, 174, 106), Rgb(78, 69, 58)),
            FoodTrait.Light => (Rgb(234, 218, 171), Rgb(255, 203, 89), Rgb(168, 124, 65)),
            FoodTrait.Dark  => (Rgb(73, 55, 100), Rgb(166, 114, 198), Rgb(45, 41, 68)),
            _               => (Rgb(54, 125, 105), Rgb(237, 172, 113), Rgb(33, 86, 79))
        };

        static Color Rgb(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        void Paint(List<Renderer> rs, Color c)
        {
            _block.SetColor(BaseColorId, c);
            _block.SetColor(ColorId, c);
            foreach (var r in rs)
                if (r) r.SetPropertyBlock(_block);
        }

        // ───────────── 성체 모습 장식 ─────────────

        void BuildDecorations(DragonForm form)
        {
            if (form == _decoForm) return;
            _decoForm = form;
            _flames.Clear();
            if (_deco) Destroy(_deco.gameObject);
            if (form == DragonForm.None) return;

            _deco = new GameObject($"Form_{form}").transform;
            _deco.SetParent(model, false);
            var main = FormColor(form);
            var light = Color.Lerp(main, Color.white, 0.45f);
            var dark = Color.Lerp(main, Color.black, 0.35f);

            switch (form)
            {
                case DragonForm.Hunter: // 크게 휜 뿔 + 등 가시
                    Deco(PrimitiveType.Cube, new Vector3(-0.2f, 1.05f, 1.15f), new Vector3(-55, -15, 0), new Vector3(0.14f, 0.7f, 0.14f), light);
                    Deco(PrimitiveType.Cube, new Vector3(0.2f, 1.05f, 1.15f), new Vector3(-55, 15, 0), new Vector3(0.14f, 0.7f, 0.14f), light);
                    for (int i = 0; i < 4; i++)
                        Deco(PrimitiveType.Cube, new Vector3(0, 0.5f, 0.6f - i * 0.45f), new Vector3(45, 0, 45), Vector3.one * (0.3f - i * 0.04f), dark);
                    break;
                case DragonForm.Tide: // 등지느러미 + 꼬리지느러미
                    Deco(PrimitiveType.Cube, new Vector3(0, 0.75f, -0.1f), new Vector3(-20, 0, 0), new Vector3(0.05f, 0.7f, 1.3f), light);
                    Deco(PrimitiveType.Cube, new Vector3(0, 0.1f, -2.9f), new Vector3(0, 0, 0), new Vector3(1.4f, 0.05f, 0.7f), light);
                    Deco(PrimitiveType.Cube, new Vector3(-0.32f, 0.6f, 1.45f), new Vector3(0, -30, 0), new Vector3(0.05f, 0.25f, 0.35f), dark);
                    Deco(PrimitiveType.Cube, new Vector3(0.32f, 0.6f, 1.45f), new Vector3(0, 30, 0), new Vector3(0.05f, 0.25f, 0.35f), dark);
                    break;
                case DragonForm.Ember: // 목과 머리를 따라 흔들리는 불꽃 갈기
                    for (int i = 0; i < 6; i++)
                    {
                        float t = i / 5f;
                        var pos = Vector3.Lerp(new Vector3(0, 0.95f, 1.35f), new Vector3(0, 0.55f, -0.6f), t);
                        var col = Color.Lerp(new Color(1f, 0.85f, 0.2f), main, t);
                        _flames.Add(Deco(PrimitiveType.Cube, pos, new Vector3(0, 45, 0), Vector3.one * Mathf.Lerp(0.35f, 0.22f, t), col));
                    }
                    break;
                case DragonForm.Grove: // 머리의 깃 + 날개 끝 깃
                    Deco(PrimitiveType.Cube, new Vector3(-0.15f, 1.0f, 1.35f), new Vector3(0, 0, 35), new Vector3(0.45f, 0.05f, 0.25f), light);
                    Deco(PrimitiveType.Cube, new Vector3(0.15f, 1.0f, 1.35f), new Vector3(0, 0, -35), new Vector3(0.45f, 0.05f, 0.25f), light);
                    AddWingLeaf("WingL", -1, main);
                    AddWingLeaf("WingR", 1, main);
                    Deco(PrimitiveType.Sphere, new Vector3(0, 0.15f, -3.0f), Vector3.zero, Vector3.one * 0.45f, light);
                    break;
                case DragonForm.Prism: // 등에 박힌 무지갯빛 수정
                    var rainbow = new[]
                    {
                        new Color(1f, 0.5f, 0.5f), new Color(1f, 0.85f, 0.4f), new Color(0.5f, 0.9f, 0.5f),
                        new Color(0.45f, 0.7f, 1f), new Color(0.8f, 0.55f, 1f)
                    };
                    for (int i = 0; i < rainbow.Length; i++)
                        Deco(PrimitiveType.Cube, new Vector3(0, 0.55f, 0.8f - i * 0.4f), new Vector3(45, 45, 0), new Vector3(0.18f, 0.45f, 0.18f), rainbow[i]);
                    Deco(PrimitiveType.Cube, new Vector3(0, 1.05f, 1.4f), new Vector3(45, 45, 0), Vector3.one * 0.22f, Color.white);
                    break;
                case DragonForm.Radiant: // 머리 둘레 금빛 수정 왕관 + 등의 빛 구슬
                    for (int i = 0; i < 5; i++)
                    {
                        float a = Mathf.Lerp(-60f, 60f, i / 4f) * Mathf.Deg2Rad;
                        Deco(PrimitiveType.Cube, new Vector3(Mathf.Sin(a) * 0.35f, 1.1f, 1.25f + Mathf.Cos(a) * 0.15f),
                            new Vector3(0, 0, -Mathf.Rad2Deg * a * 0.6f), new Vector3(0.1f, 0.38f, 0.1f), light);
                    }
                    for (int i = 0; i < 3; i++)
                        Deco(PrimitiveType.Sphere, new Vector3(0, 0.6f, 0.5f - i * 0.6f), Vector3.zero, Vector3.one * 0.26f, Color.white);
                    break;
                case DragonForm.Umbra: // 등과 꼬리를 따라 검보랏빛 가시
                    for (int i = 0; i < 6; i++)
                        Deco(PrimitiveType.Cube, new Vector3(0, 0.55f - i * 0.04f, 1.0f - i * 0.6f), new Vector3(-30, 0, 0),
                            new Vector3(0.12f, 0.5f - i * 0.05f, 0.12f), i % 2 == 0 ? dark : main);
                    Deco(PrimitiveType.Cube, new Vector3(-0.22f, 1.0f, 1.2f), new Vector3(-70, -20, 0), new Vector3(0.1f, 0.55f, 0.1f), dark);
                    Deco(PrimitiveType.Cube, new Vector3(0.22f, 1.0f, 1.2f), new Vector3(-70, 20, 0), new Vector3(0.1f, 0.55f, 0.1f), dark);
                    break;
            }
        }

        void AddWingLeaf(string wingName, int side, Color c)
        {
            var wing = model.Find(wingName);
            if (!wing) return;
            var leaf = Deco(PrimitiveType.Cube, Vector3.zero, Vector3.zero, new Vector3(0.9f, 0.05f, 0.6f), c);
            leaf.SetParent(wing, false); // 날개와 같이 퍼덕이게
            leaf.localPosition = new Vector3(2.6f * side, 0.02f, -0.4f);
            leaf.localRotation = Quaternion.Euler(0, -35f * side, 0);
        }

        Transform Deco(PrimitiveType type, Vector3 localPos, Vector3 euler, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            DestroyImmediate(go.GetComponent<Collider>()); // 드래곤 충돌은 SphereCast로만
            go.transform.SetParent(_deco, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (_decoMat) r.sharedMaterial = _decoMat;
            var b = new MaterialPropertyBlock();
            b.SetColor(BaseColorId, color);
            b.SetColor(ColorId, color);
            r.SetPropertyBlock(b);
            return go.transform;
        }

        // ───────────── 사람의 갑옷 (종족 업그레이드) ─────────────

        const string ArmorNodeId = "th_t3";
        static readonly Color Steel = new Color(0.72f, 0.75f, 0.8f);
        static readonly Color SteelDark = new Color(0.42f, 0.45f, 0.52f);
        static readonly Color Brass = new Color(0.92f, 0.72f, 0.3f);
        static readonly Color Leather = new Color(0.45f, 0.28f, 0.16f);

        Transform _armor, _helmet, _bodyPart, _headPart;

        /// <summary>
        /// 사람의 갑옷을 배웠으면(잠들지 않았으면) 등판·가슴판·어깨받이·투구를 입힌다.
        /// 몸판은 Body 위치를, 투구는 Head를 따라간다 (드레이크 모델로 바뀌어도, 둥지에서 고개를 돌려도)
        /// </summary>
        void UpdateArmor()
        {
            var node = DragonRecipe.Upgrades.UpgradeCatalog.Find(ArmorNodeId);
            bool on = node != null && DragonCare.UpgradeStatusOf(node) == DragonRecipe.Upgrades.UpgradeStatus.Owned;
            if (!on)
            {
                if (_armor) Destroy(_armor.gameObject);
                if (_helmet) Destroy(_helmet.gameObject);
                _armor = _helmet = null;
                return;
            }
            if (!_bodyPart) _bodyPart = FindPart(model, "Body");
            if (!_headPart) _headPart = FindPart(model, "Head");
            if (!_armor) BuildArmor();
            // 드레이크 모델은 몸 위치를 조금 옮긴다: 몸판도 같이
            _armor.localPosition = _bodyPart ? _bodyPart.localPosition : Vector3.zero;
        }

        void BuildArmor()
        {
            _armor = new GameObject("Armor").transform;
            _armor.SetParent(model, false);
            var root = _armor;
            // 등판은 두지 않는다 (몸 가운데에 네모 상자처럼 보였다)
            // 가슴판 + 배 띠
            ArmorPiece(root, PrimitiveType.Cube, new Vector3(0f, -0.05f, 0.62f), new Vector3(-25f, 0, 0), new Vector3(0.6f, 0.5f, 0.12f), Steel);
            ArmorPiece(root, PrimitiveType.Cube, new Vector3(0f, -0.4f, 0.05f), Vector3.zero, new Vector3(0.82f, 0.06f, 0.22f), Leather);
            ArmorPiece(root, PrimitiveType.Cube, new Vector3(-0.42f, 0.02f, 0.05f), new Vector3(0, 0, 90f), new Vector3(0.84f, 0.05f, 0.22f), Leather);
            ArmorPiece(root, PrimitiveType.Cube, new Vector3(0.42f, 0.02f, 0.05f), new Vector3(0, 0, 90f), new Vector3(0.84f, 0.05f, 0.22f), Leather);
            // 어깨받이 (날개 뿌리 앞)
            ArmorPiece(root, PrimitiveType.Sphere, new Vector3(-0.4f, 0.28f, 0.48f), Vector3.zero, new Vector3(0.34f, 0.2f, 0.34f), Steel);
            ArmorPiece(root, PrimitiveType.Sphere, new Vector3(0.4f, 0.28f, 0.48f), Vector3.zero, new Vector3(0.34f, 0.2f, 0.34f), Steel);
            ArmorPiece(root, PrimitiveType.Cube, new Vector3(-0.4f, 0.37f, 0.48f), new Vector3(0, 45f, 0), new Vector3(0.1f, 0.06f, 0.1f), Brass);
            ArmorPiece(root, PrimitiveType.Cube, new Vector3(0.4f, 0.37f, 0.48f), new Vector3(0, 45f, 0), new Vector3(0.1f, 0.06f, 0.1f), Brass);

            // 투구: 머리 위에 얹고 Head를 따라가게 (모델 기준 자리를 잡은 뒤 Head 밑으로 옮긴다)
            _helmet = new GameObject("ArmorHelmet").transform;
            _helmet.SetParent(model, false);
            var head = _headPart ? _headPart.localPosition : new Vector3(0f, 0.6f, 1.45f);
            _helmet.localPosition = head;
            ArmorPiece(_helmet, PrimitiveType.Cube, new Vector3(0f, 0.22f, -0.02f), Vector3.zero, new Vector3(0.5f, 0.1f, 0.5f), Steel);
            ArmorPiece(_helmet, PrimitiveType.Cube, new Vector3(0f, 0.27f, -0.02f), Vector3.zero, new Vector3(0.08f, 0.06f, 0.52f), Brass);
            ArmorPiece(_helmet, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0.3f), new Vector3(20f, 0, 0), new Vector3(0.08f, 0.2f, 0.1f), SteelDark);
            ArmorPiece(_helmet, PrimitiveType.Cube, new Vector3(-0.26f, 0.12f, -0.05f), new Vector3(0, 0, 15f), new Vector3(0.06f, 0.18f, 0.32f), SteelDark);
            ArmorPiece(_helmet, PrimitiveType.Cube, new Vector3(0.26f, 0.12f, -0.05f), new Vector3(0, 0, -15f), new Vector3(0.06f, 0.18f, 0.32f), SteelDark);
            if (_headPart) _helmet.SetParent(_headPart, true);
        }

        static Transform FindPart(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        void ArmorPiece(Transform parent, PrimitiveType type, Vector3 localPos, Vector3 euler, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = "ArmorPart";
            DestroyImmediate(go.GetComponent<Collider>()); // 드래곤 충돌은 SphereCast로만
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (_decoMat) r.sharedMaterial = _decoMat;
            var b = new MaterialPropertyBlock();
            b.SetColor(BaseColorId, color);
            b.SetColor(ColorId, color);
            r.SetPropertyBlock(b);
        }

        void AnimateFlames()
        {
            for (int i = 0; i < _flames.Count; i++)
            {
                var f = _flames[i];
                if (!f) continue;
                float s = 1f + Mathf.Sin(Time.time * 12f + i * 1.7f) * 0.25f;
                float baseSize = Mathf.Lerp(0.35f, 0.22f, i / 5f);
                f.localScale = new Vector3(baseSize, baseSize * s * 1.4f, baseSize);
            }
        }
    }
}
