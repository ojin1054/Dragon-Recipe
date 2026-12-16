using System;
using System.Collections.Generic;
using DragonRecipe.Core;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace DragonRecipe.Skills
{
    /// <summary>볼트 발사 충격파와 명중 폭발의 시안 (개발자 모드에서 고른다)</summary>
    public enum BlastStyle
    {
        /// <summary>1 천둥 돔: 음속 돌파 증기 원뿔 + 이중 충격 고리 / 섬광·불덩이·지면 충격파·연기</summary>
        Thunderclap,
        /// <summary>2 원소 분출: 속성마다 다른 분출 (불꽃 혀·물보라 왕관·흙먼지와 돌 조각·잎 회오리)과 속성 폭발</summary>
        ElementBloom,
        /// <summary>3 연쇄 고리: 레일건처럼 겹고리가 잇달아 튀어나감 / 안으로 빨려든 뒤 크게 터짐</summary>
        RailBreaker
    }

    /// <summary>구슬 속성 (R-428: 바위 → 얼음, 씨앗 → 독)</summary>
    public enum BoltElement { Fire, Water, Ice, Poison }

    /// <summary>
    /// 볼트 발사(입가 충격파)와 명중(폭발) 연출. 시안 셋이 같은 부품(섬광·빛·충격 고리·증기 원뿔·입자·돌 조각·카메라 반동)을
    /// 다르게 엮는다. 모든 입자는 SkillRibbon 셰이더 하나로 그리고, 빛나는 것은 가산 섞기 재질을 쓴다.
    /// </summary>
    public static class BoltBlast
    {
        // 키 이름을 바꾸면 예전에 개발자 버튼으로 골라 둔 값은 잊고 새 기본값(2 포구 화염)부터 시작한다
        const string PrefKey = "DragonRecipe.BoltBlastStyle.v2";
        static BlastStyle? _style;

        public static BlastStyle Style
        {
            get => _style ??= (BlastStyle)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, (int)BlastStyle.ElementBloom), 0, 2);
            set
            {
                _style = value;
                PlayerPrefs.SetInt(PrefKey, (int)value);
                PlayerPrefs.Save();
            }
        }

        public static string Name(BlastStyle s) => s switch
        {
            BlastStyle.ElementBloom => "포구 화염",
            BlastStyle.RailBreaker => "머즐 브레이크",
            _ => "충격파 돌파"
        };

        public static BoltElement ElementOf(SkillSpec spec, SkillBook book)
        {
            if (book != null)
            {
                if (spec.id == book.waterOrb.id) return BoltElement.Water;
                if (spec.id == book.iceOrb.id) return BoltElement.Ice;
                if (spec.id == book.poisonOrb.id) return BoltElement.Poison;
            }
            return BoltElement.Fire;
        }

        // ───────── 색 ─────────

        struct Palette
        {
            public Color core, main, deep, smoke;
        }

        static Palette PaletteOf(BoltElement e, Color skill) => e switch
        {
            BoltElement.Water => new Palette { core = new Color(.92f, 1f, 1f), main = new Color(.38f, .74f, 1f), deep = new Color(.15f, .42f, .85f), smoke = new Color(.78f, .9f, 1f) },
            BoltElement.Ice => new Palette { core = new Color(.96f, 1f, 1f), main = new Color(.62f, .9f, 1f), deep = new Color(.3f, .56f, .86f), smoke = new Color(.86f, .95f, 1f) },
            BoltElement.Poison => new Palette { core = new Color(.86f, 1f, .5f), main = new Color(.64f, .34f, .9f), deep = new Color(.3f, .1f, .46f), smoke = new Color(.5f, .78f, .28f) },
            _ => new Palette { core = new Color(1f, .97f, .78f), main = Color.Lerp(skill, new Color(1f, .55f, .14f), .5f), deep = new Color(.92f, .27f, .06f), smoke = new Color(.24f, .2f, .18f) }
        };

        // ───────── 재질 ─────────

        static Material _glow;

        /// <summary>빛나는 것(섬광·고리·불티)은 가산 섞기: 겹칠수록 밝아진다</summary>
        internal static Material Glow
        {
            get
            {
                if (_glow) return _glow;
                _glow = new Material(SkillFx.RibbonMaterial) { name = "Skill glow" };
                _glow.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                return _glow;
            }
        }

        // ───────── 발사 ─────────

        /// <summary>입가 충격파. carry = 쏘는 순간 드래곤 속도 (충격파가 처음 잠깐 입을 따라온다)</summary>
        public static void Muzzle(Vector3 at, Vector3 velocity, SkillSpec spec, SkillBook book, Vector3 carry)
        {
            var e = ElementOf(spec, book);
            var pal = PaletteOf(e, spec.color);
            float d = spec.BoltDiameter;
            Vector3 dir = velocity.sqrMagnitude > 0.001f ? velocity.normalized : Vector3.forward;
            var fx = new Fx(at, Quaternion.LookRotation(dir), 2.4f);
            fx.Drift(carry * .9f, 7f);
            switch (Style)
            {
                case BlastStyle.ElementBloom: BloomMuzzle(fx, e, pal, d); break;
                case BlastStyle.RailBreaker: RailMuzzle(fx, e, pal, d); break;
                default: ThunderMuzzle(fx, e, pal, d); break;
            }
        }

        // 발사는 입에서 조준 방향(+z)으로 터진다. 시안 셋은 무게가 다르다:
        //  1 충격파 돌파 — 불은 적고, 음속 돌파 원뿔과 충격 고리가 주인공 (날카롭고 하얗다)
        //  2 포구 화염 — 대포처럼 큰 불덩이(속성 덩어리)가 앞으로 굴러 나가고 짙은 연기가 남는다 (묵직하다)
        //  3 머즐 브레이크 — 빛이 모였다가, 불·연기는 옆으로 고리처럼 뿜고 가운데로 가는 불줄기와 고리 다섯이 곧게 뻗는다

        static void Flash(Fx fx, Vector3 c, float size, Palette pal, float light)
        {
            fx.Light(c + Vector3.forward * size * .3f, pal.main, size * 3f, light, .26f);
            var flash = fx.System("Flash", 12, true, Fx.Mode.Billboard, size: Curve(.55f, 1f, .5f));
            fx.Emit(flash, c + Vector3.forward * size * .15f, Vector3.zero, size, .11f, pal.core);
        }

        static Color PlumeColor(Palette pal, bool glow, int i) => glow
            ? Color.Lerp(pal.core, i % 4 == 0 ? pal.deep : pal.main, Random.value * .85f)
            : WithAlpha(Color.Lerp(pal.core, pal.main, Random.value), .8f);

        /// <summary>속성마다 함께 튀는 것: 물방울·돌 조각·잎과 꽃가루·불티. 모두 조준 방향 원뿔 안으로</summary>
        static void ElementDebris(Fx fx, Vector3 c, BoltElement e, Palette pal, float d, float spread)
        {
            switch (e)
            {
                case BoltElement.Water:
                {
                    var drops = fx.System("Water burst", 6, true, Fx.Mode.Stretch, gravity: 1.3f, drag: 1.2f);
                    for (int i = 0; i < 56; i++)
                    {
                        Vector3 o = Cone(spread);
                        fx.Emit(drops, c + o * d * .3f, o * Random.Range(14f, 30f), d * Random.Range(.07f, .14f), Random.Range(.4f, .75f),
                            Color.Lerp(pal.core, pal.main, Random.value));
                    }
                    break;
                }
                case BoltElement.Ice:
                    for (int i = 0; i < 14; i++)
                    {
                        Vector3 o = Cone(spread);
                        fx.Chunk(c + o * d * .3f, o * Random.Range(10f, 20f), d * Random.Range(.14f, .3f), Random.Range(.6f, 1f),
                            Color.Lerp(pal.deep, pal.main, Random.value * .5f), 1.2f);
                    }
                    break;
                case BoltElement.Poison:
                {
                    // 독: 보랏빛 독기가 뿜어져 나오고 초록 독방울이 흩날린다
                    var fumes = fx.System("Venom fumes", 7, false, Fx.Mode.Billboard, gravity: -.03f, drag: 2.6f, size: Curve(.5f, 1f, 1.6f));
                    for (int i = 0; i < 30; i++)
                    {
                        Vector3 o = Cone(spread);
                        var col = Color.Lerp(pal.main, pal.deep, Random.value * .6f);
                        fx.Emit(fumes, c + o * d * .3f, o * Random.Range(8f, 16f), d * Random.Range(.35f, .6f), Random.Range(.7f, 1.2f), WithAlpha(col, .75f),
                            Random.Range(0f, 360f), Random.Range(-90f, 90f));
                    }
                    ConeSpray(fx, c, "Venom drops", 12, true, .05f, spread * 1.2f, 24, 6f, 14f, d * .1f, d * .2f, .6f, 1.1f,
                        pal.smoke, pal.core);
                    break;
                }
                default:
                    ConeSpray(fx, c, "Embers", 6, true, .4f, spread, 30, 10f, 26f, d * .06f, d * .12f, .5f, 1f, pal.core, pal.deep);
                    break;
            }
        }

        static void ThunderMuzzle(Fx fx, BoltElement e, Palette pal, float d)
        {
            Vector3 c = Vector3.forward * d * .4f;
            Flash(fx, c, d * 3.2f, pal, 9f);
            // 음속 돌파 원뿔: 진하고 길다
            fx.Cone(d * .6f, d * 9f, d * .5f, d * 3.2f, .32f, Color.Lerp(Color.white, pal.main, .2f), .85f);
            // 앞으로 밀려가는 충격 고리 넷 + 입가에서 크게 펴지는 옅은 고리
            var rings = fx.System("Shock rings", 11, true, Fx.Mode.Aligned, size: Curve(.3f, 1f, 1f));
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                fx.After(k * .025f, () => fx.Emit(rings, c + Vector3.forward * d * k * .8f, Vector3.forward * d * (8f + k * 6f),
                    d * (3.5f + k * 1.5f), .28f, WithAlpha(Color.Lerp(pal.core, pal.main, k / 4f * .5f), 1f - k * .15f)));
            }
            var halo = fx.System("Halo", 8, true, Fx.Mode.Aligned, size: Curve(.25f, 1f, 1f));
            fx.Emit(halo, c, Vector3.zero, d * 11f, .4f, WithAlpha(Color.Lerp(pal.core, pal.main, .3f), .8f));
            // 작은 불꽃과 곧게 뻗는 긴 불티
            var plume = fx.System("Blast plume", 7, e == BoltElement.Fire, Fx.Mode.Billboard, size: Curve(.45f, 1f, 1.4f), drag: 6f);
            for (int i = 0; i < 14; i++)
            {
                float t = Random.value;
                Vector3 o = Cone(14f);
                fx.Emit(plume, c + o * d * t, o * d * (10f + t * 18f), d * (.6f + t * .7f), Random.Range(.2f, .32f), PlumeColor(pal, e == BoltElement.Fire, i));
            }
            ConeSpray(fx, c, "Streaks", 6, true, .1f, 10f, 40, 40f, 70f, d * .06f, d * .1f, .2f, .35f, pal.core, pal.main);
            ElementDebris(fx, c, e, pal, d, 16f);
            Kick(fx.Position, .3f, 4f);
        }

        static void BloomMuzzle(Fx fx, BoltElement e, Palette pal, float d)
        {
            Vector3 c = Vector3.forward * d * .4f;
            bool glow = e == BoltElement.Fire;
            Flash(fx, c, d * 4.2f, pal, 11f);
            // 대포처럼 굴러 나가는 큰 덩어리: 입에서 멀수록 크다
            var plume = fx.System("Blast plume", 7, glow, Fx.Mode.Billboard, size: Curve(.4f, 1f, 1.5f), drag: 5f);
            for (int i = 0; i < 56; i++)
            {
                float t = Random.value;
                Vector3 o = Cone(30f - t * 10f);
                fx.Emit(plume, c + o * d * t * 2f, o * d * (10f + t * 22f), d * (1.2f + t * 2.2f), Random.Range(.4f, .7f), PlumeColor(pal, glow, i));
            }
            // 짙게 남는 연기
            var smoke = fx.System("Smoke", 7, false, Fx.Mode.Billboard, gravity: -.05f, size: Curve(.5f, 1f, 2.5f), drag: 3f);
            for (int i = 0; i < 24; i++)
            {
                float t = Random.value;
                Vector3 o = Cone(34f);
                fx.Emit(smoke, c + o * d * (.8f + t * 5f), o * d * (2f + t * 6f), d * (1.2f + t * 1.4f), Random.Range(1.2f, 1.8f),
                    WithAlpha(pal.smoke, glow ? .8f : .6f));
            }
            ConeSpray(fx, c, "Sparks", 6, true, .6f, 32f, 40, 24f, 50f, d * .06f, d * .12f, .3f, .6f, pal.core, pal.main);
            var ring = fx.System("Ring", 11, true, Fx.Mode.Aligned, size: Curve(.3f, 1f, 1f));
            fx.Emit(ring, c, Vector3.forward * d * 6f, d * 5f, .24f, WithAlpha(pal.core, .55f));
            ElementDebris(fx, c, e, pal, d, 30f);
            Kick(fx.Position, .4f, 5f);
        }

        static void RailMuzzle(Fx fx, BoltElement e, Palette pal, float d)
        {
            Vector3 c = Vector3.forward * d * .4f;
            bool glow = e == BoltElement.Fire;
            // 입 앞에 빛이 빨려 모인다 (0.08초)
            var gather = fx.System("Gathering core", 12, true, Fx.Mode.Billboard, size: Curve(.2f, .7f, 1f));
            fx.Emit(gather, c, Vector3.zero, d * 2.4f, .09f, pal.core);
            var inrush = fx.System("Inrush", 6, true, Fx.Mode.Stretch);
            for (int i = 0; i < 20; i++)
            {
                Vector3 o = Random.onUnitSphere * d * Random.Range(2.5f, 3.5f);
                fx.Emit(inrush, c + o, -o / .09f, d * .07f, .09f, pal.core);
            }
            fx.After(.08f, () =>
            {
                Flash(fx, c, d * 3.6f, pal, 10f);
                // 옆으로 고리처럼 뿜는 불과 연기 (머즐 브레이크)
                var vent = fx.System("Side vent", 7, glow, Fx.Mode.Billboard, size: Curve(.4f, 1f, 1.5f), drag: 6f);
                var ventSmoke = fx.System("Vent smoke", 7, false, Fx.Mode.Billboard, gravity: -.05f, size: Curve(.5f, 1f, 2.2f), drag: 3.5f);
                for (int i = 0; i < 28; i++)
                {
                    Vector3 o = (Radial(i / 28f + Random.Range(-.01f, .01f)) + Vector3.forward * Random.Range(-.1f, .25f)).normalized;
                    fx.Emit(vent, c + o * d * .3f, o * d * Random.Range(14f, 22f), d * Random.Range(.8f, 1.3f), Random.Range(.25f, .4f), PlumeColor(pal, glow, i));
                    if (i % 2 == 0)
                        fx.Emit(ventSmoke, c + o * d * .6f, o * d * Random.Range(5f, 9f), d * Random.Range(.9f, 1.4f), Random.Range(1f, 1.5f),
                            WithAlpha(pal.smoke, glow ? .7f : .55f));
                }
                // 가운데로 곧게 뻗는 불줄기
                var jet = fx.System("Jet", 7, glow, Fx.Mode.Billboard, size: Curve(.5f, 1f, 1.3f), drag: 3f);
                for (int i = 0; i < 30; i++)
                {
                    float t = Random.value;
                    Vector3 o = Cone(6f);
                    fx.Emit(jet, c + o * d * t * 2f, o * d * (30f + t * 24f), d * (.5f + t * .5f), Random.Range(.18f, .3f), PlumeColor(pal, glow, i));
                }
                // 고리 다섯이 잇달아 튀어나간다
                var rings = fx.System("Rail rings", 11, true, Fx.Mode.Aligned, size: Curve(.35f, 1f, 1f));
                for (int i = 0; i < 5; i++)
                {
                    int k = i;
                    fx.After(k * .028f, () =>
                        fx.Emit(rings, c + Vector3.forward * d * k * 1.3f, Vector3.forward * d * (4f + k * 2.5f), d * (3.4f - k * .35f), .26f,
                            Color.Lerp(pal.core, pal.main, k / 5f)));
                }
                ElementDebris(fx, c, e, pal, d, 10f);
                Kick(fx.Position, .38f, 5f);
            });
        }

        /// <summary>조준 방향 원뿔 안으로 흩어지는 작은 입자 (불티·꽃가루)</summary>
        static void ConeSpray(Fx fx, Vector3 c, string name, float style, bool glow, float gravity, float spread, int n,
            float speedMin, float speedMax, float sizeMin, float sizeMax, float lifeMin, float lifeMax, Color a, Color b)
        {
            var ps = fx.System(name, style, glow, style == 6 ? Fx.Mode.Stretch : Fx.Mode.Billboard, gravity: gravity, drag: 2f);
            for (int i = 0; i < n; i++)
            {
                Vector3 o = Cone(spread);
                fx.Emit(ps, c + o * Random.Range(.1f, .6f), o * Random.Range(speedMin, speedMax), Random.Range(sizeMin, sizeMax),
                    Random.Range(lifeMin, lifeMax), Color.Lerp(a, b, Random.value));
            }
        }

        // ───────── 명중 ─────────

        public static void Impact(Vector3 at, Vector3 travel, SkillSpec spec, SkillBook book)
        {
            var e = ElementOf(spec, book);
            var pal = PaletteOf(e, spec.color);
            float r = spec.burstRadius;
            Vector3 dir = travel.sqrMagnitude > 0.001f ? travel.normalized : Vector3.forward;
            // 폭발의 위(연기가 오르는 쪽)는 늘 하늘이다: 날아온 방향의 수평 성분만 쓴다
            Vector3 yaw = new Vector3(dir.x, 0f, dir.z);
            var fx = new Fx(at, Quaternion.LookRotation(yaw.sqrMagnitude > .001f ? yaw : Vector3.forward), 2.6f);
            switch (Style)
            {
                case BlastStyle.ElementBloom: BloomImpact(fx, e, pal, r); break;
                case BlastStyle.RailBreaker:
                    RailImplode(fx, pal, r);
                    fx.After(.13f, () => ThunderImpact(fx, e, pal, r * 1.12f, true));
                    break;
                default: ThunderImpact(fx, e, pal, r, false); break;
            }
        }

        static void ThunderImpact(Fx fx, BoltElement e, Palette pal, float r, bool rail)
        {
            fx.Light(Vector3.zero, pal.main, r * 4.5f, 11f, .3f);
            var flash = fx.System("Flash", 12, true, Fx.Mode.Billboard, size: Curve(.5f, 1f, .6f));
            fx.Emit(flash, Vector3.zero, Vector3.zero, r * 4.2f, .16f, pal.core);
            // 충격 껍질: 순식간에 부풀었다가 옅어진다 (연쇄 고리는 두 겹)
            var shell = fx.System("Shock shell", 11, true, Fx.Mode.Billboard, size: Curve(.12f, 1f, 1f));
            fx.Emit(shell, Vector3.zero, Vector3.zero, r * 3f, .34f, Color.Lerp(pal.core, pal.main, .35f));
            var thin = fx.System("Second front", 8, true, Fx.Mode.Billboard, size: Curve(.1f, 1f, 1f));
            fx.After(rail ? .05f : .07f, () => fx.Emit(thin, Vector3.zero, Vector3.zero, r * (rail ? 4.2f : 3.6f), .36f, WithAlpha(pal.core, .9f)));
            // 땅을 따라 퍼지는 고리 (위를 보는 판)
            var ground = fx.System("Ground ring", 11, false, Fx.Mode.Flat, size: Curve(.15f, 1f, 1f));
            fx.Emit(ground, Vector3.down * r * .2f, Vector3.zero, r * 3.8f, .6f, WithAlpha(pal.smoke, .75f));
            // 뜨거운 불덩이 (짧게 빛남) + 그 뒤로 남는 연기 (오래 피어오름)
            var fire = fx.System("Fireball", 7, true, Fx.Mode.Billboard, size: Curve(.5f, 1f, 1.5f), drag: 4f);
            for (int i = 0; i < 28; i++)
            {
                Vector3 o = Random.onUnitSphere;
                fx.Emit(fire, o * r * Random.Range(.05f, .3f), o * r * Random.Range(2.5f, 5f), r * Random.Range(.65f, 1.1f), Random.Range(.26f, .48f),
                    Color.Lerp(pal.core, pal.main, Random.value));
            }
            var smoke = fx.System("Smoke", 7, false, Fx.Mode.Billboard, gravity: -.06f, size: Curve(.6f, 1f, 2f), drag: 2.5f);
            for (int i = 0; i < 14; i++)
            {
                Vector3 o = Random.onUnitSphere;
                o.y = Mathf.Abs(o.y);
                fx.Emit(smoke, o * r * Random.Range(.1f, .4f), o * r * Random.Range(1f, 2.2f) + Vector3.up * r * .5f, r * Random.Range(.5f, .85f),
                    Random.Range(.9f, 1.6f), WithAlpha(pal.smoke, e == BoltElement.Fire ? .7f : .45f));
            }
            // 사방으로 튀는 불티
            var sparks = fx.System("Sparks", 6, true, Fx.Mode.Stretch, gravity: .7f, drag: 2f);
            int n = rail ? 64 : 48;
            for (int i = 0; i < n; i++)
            {
                Vector3 o = Random.onUnitSphere;
                o.y = Mathf.Abs(o.y) * .8f + .1f;
                fx.Emit(sparks, o * r * .1f, o * Random.Range(14f, rail ? 44f : 34f), r * Random.Range(.03f, .06f), Random.Range(.3f, .7f),
                    Color.Lerp(pal.core, pal.main, Random.value));
            }
            if (e == BoltElement.Ice)
                for (int i = 0; i < 10; i++)
                {
                    Vector3 o = Random.onUnitSphere;
                    o.y = Mathf.Abs(o.y) + .3f;
                    fx.Chunk(o * r * .2f, o.normalized * Random.Range(7f, 15f), r * Random.Range(.08f, .16f), Random.Range(.8f, 1.3f), pal.deep, 1.6f);
                }
            Kick(fx.Position, rail ? .45f : .38f, rail ? 6f : 4.5f);
        }

        static void RailImplode(Fx fx, Palette pal, float r)
        {
            // 안으로 빨려드는 고리와 줄기, 가운데에서 부풀어 오르는 빛
            var ring = fx.System("Implosion", 11, true, Fx.Mode.Billboard, size: Curve(1f, .55f, .08f));
            fx.Emit(ring, Vector3.zero, Vector3.zero, r * 2.6f, .14f, Color.Lerp(pal.core, pal.main, .5f));
            var streaks = fx.System("Inrush", 6, true, Fx.Mode.Stretch);
            for (int i = 0; i < 32; i++)
            {
                Vector3 o = Random.onUnitSphere * r * Random.Range(1.3f, 1.8f);
                fx.Emit(streaks, o, -o / .13f, r * .05f, .13f, pal.core);
            }
            var core = fx.System("Gathering core", 12, true, Fx.Mode.Billboard, size: Curve(.2f, .6f, 1f));
            fx.Emit(core, Vector3.zero, Vector3.zero, r * 1.4f, .14f, pal.core);
            fx.Light(Vector3.zero, pal.main, r * 2.5f, 3f, .14f);
        }

        static void BloomImpact(Fx fx, BoltElement e, Palette pal, float r)
        {
            fx.Light(Vector3.zero, pal.main, r * 4f, 9f, .3f);
            var flash = fx.System("Flash", 12, true, Fx.Mode.Billboard, size: Curve(.5f, 1f, .6f));
            fx.Emit(flash, Vector3.zero, Vector3.zero, r * 3.6f, .15f, pal.core);
            var shell = fx.System("Shock shell", 11, true, Fx.Mode.Billboard, size: Curve(.12f, 1f, 1f));
            fx.Emit(shell, Vector3.zero, Vector3.zero, r * 2.6f, .3f, Color.Lerp(pal.core, pal.main, .4f));
            switch (e)
            {
                case BoltElement.Water:
                {
                    // 물기둥과 물보라 왕관, 땅에 두 겹 물결
                    var drops = fx.System("Splash crown", 6, true, Fx.Mode.Stretch, gravity: 2.2f, drag: .6f);
                    for (int i = 0; i < 80; i++)
                    {
                        float a = Random.Range(52f, 84f) * Mathf.Deg2Rad;
                        Vector3 h = Flat(Random.insideUnitCircle.normalized);
                        Vector3 v = (h * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a)) * Random.Range(9f, 20f);
                        fx.Emit(drops, h * r * Random.Range(.2f, .5f), v, r * Random.Range(.04f, .08f), Random.Range(.7f, 1.2f), Color.Lerp(pal.core, pal.main, Random.value));
                    }
                    var spout = fx.System("Spout", 7, false, Fx.Mode.Billboard, gravity: .9f, size: Curve(.6f, 1f, 1.4f), drag: 1.2f);
                    for (int i = 0; i < 12; i++)
                        fx.Emit(spout, Random.insideUnitSphere * r * .25f, Vector3.up * Random.Range(8f, 16f) + Random.insideUnitSphere * 2f, r * Random.Range(.35f, .6f),
                            Random.Range(.6f, 1f), WithAlpha(pal.smoke, .6f));
                    var ripple = fx.System("Ripples", 8, false, Fx.Mode.Flat, size: Curve(.1f, 1f, 1f));
                    fx.Emit(ripple, Vector3.down * r * .2f, Vector3.zero, r * 4f, .8f, WithAlpha(pal.core, .9f));
                    fx.After(.15f, () => fx.Emit(ripple, Vector3.down * r * .2f, Vector3.zero, r * 3f, .7f, WithAlpha(pal.main, .9f)));
                    break;
                }
                case BoltElement.Ice:
                {
                    // 얼음 조각이 튀고 서리 안개 돔이 부푼다
                    for (int i = 0; i < 22; i++)
                    {
                        Vector3 o = Random.onUnitSphere;
                        o.y = Mathf.Abs(o.y) + .25f;
                        fx.Chunk(o * r * .2f, o.normalized * Random.Range(7f, 17f), r * Random.Range(.08f, .2f), Random.Range(.9f, 1.5f),
                            Color.Lerp(pal.deep, pal.main, Random.value * .5f), 2f);
                    }
                    var dust = fx.System("Frost dome", 7, false, Fx.Mode.Billboard, gravity: -.02f, size: Curve(.5f, 1f, 2.2f), drag: 3f);
                    for (int i = 0; i < 22; i++)
                    {
                        Vector3 o = Random.onUnitSphere;
                        o.y = Mathf.Abs(o.y) * .7f;
                        fx.Emit(dust, o * r * .3f, o * r * Random.Range(1.5f, 3.2f), r * Random.Range(.5f, .9f), Random.Range(.9f, 1.6f), WithAlpha(pal.smoke, .7f));
                    }
                    var ground = fx.System("Ground ring", 11, false, Fx.Mode.Flat, size: Curve(.15f, 1f, 1f));
                    fx.Emit(ground, Vector3.down * r * .2f, Vector3.zero, r * 4.2f, .55f, WithAlpha(pal.smoke, .85f));
                    var sparks = fx.System("Sparks", 6, true, Fx.Mode.Stretch, gravity: .8f, drag: 2f);
                    for (int i = 0; i < 22; i++)
                    {
                        Vector3 o = Random.onUnitSphere;
                        o.y = Mathf.Abs(o.y);
                        fx.Emit(sparks, Vector3.zero, o * Random.Range(12f, 26f), r * .04f, Random.Range(.25f, .5f), pal.core);
                    }
                    break;
                }
                case BoltElement.Poison:
                {
                    // 독: 보랏빛 독구름이 낮게 부풀어 오래 머물고, 초록 독방울이 튀어 떨어진다
                    var cloud = fx.System("Venom cloud", 7, false, Fx.Mode.Billboard, gravity: -.01f, drag: 3.2f, size: Curve(.5f, 1f, 2.4f));
                    for (int i = 0; i < 30; i++)
                    {
                        Vector3 o = Random.onUnitSphere;
                        o.y = Mathf.Abs(o.y) * .5f + .05f;
                        var c = Color.Lerp(pal.main, pal.deep, Random.value * .7f);
                        fx.Emit(cloud, o * r * .3f, o * r * Random.Range(1.2f, 2.6f), r * Random.Range(.55f, .95f), Random.Range(1.6f, 2.4f), WithAlpha(c, .7f),
                            Random.Range(0f, 360f), Random.Range(-40f, 40f));
                    }
                    var drops = fx.System("Venom drops", 6, true, Fx.Mode.Stretch, gravity: .9f, drag: 1.5f);
                    for (int i = 0; i < 28; i++)
                    {
                        Vector3 o = Random.onUnitSphere;
                        o.y = Mathf.Abs(o.y) + .2f;
                        fx.Emit(drops, o * r * .1f, o.normalized * Random.Range(9f, 20f), r * Random.Range(.04f, .07f), Random.Range(.5f, .9f),
                            Color.Lerp(pal.core, pal.smoke, Random.value));
                    }
                    var ring = fx.System("Venom ring", 11, true, Fx.Mode.Flat, size: Curve(.15f, 1f, 1f));
                    fx.Emit(ring, Vector3.down * r * .2f, Vector3.zero, r * 3.6f, .6f, WithAlpha(pal.main, .9f));
                    break;
                }
                default:
                {
                    // 불덩이가 부풀어 오르고 검은 연기 기둥이 솟는다, 불티가 비처럼 떨어진다
                    var fire = fx.System("Fireball", 7, true, Fx.Mode.Billboard, gravity: -.15f, size: Curve(.5f, 1f, 1.6f), drag: 3f);
                    for (int i = 0; i < 26; i++)
                    {
                        Vector3 o = Random.onUnitSphere;
                        o.y = Mathf.Abs(o.y) * .8f;
                        fx.Emit(fire, o * r * Random.Range(.05f, .35f), o * r * Random.Range(2f, 4.5f), r * Random.Range(.7f, 1.2f), Random.Range(.35f, .6f),
                            Color.Lerp(pal.core, pal.deep, Random.value));
                    }
                    var smoke = fx.System("Smoke column", 7, false, Fx.Mode.Billboard, gravity: -.12f, size: Curve(.6f, 1f, 2.3f), drag: 1.8f);
                    for (int i = 0; i < 16; i++)
                        fx.Emit(smoke, Random.insideUnitSphere * r * .4f, Vector3.up * r * Random.Range(1.2f, 2.6f) + Random.insideUnitSphere * r * .6f,
                            r * Random.Range(.55f, .9f), Random.Range(1.2f, 2f), WithAlpha(pal.smoke, .75f));
                    Embers(fx, pal, r * .6f, 60, .55f);
                    var scorch = fx.System("Scorch", 11, false, Fx.Mode.Flat, size: Curve(.15f, 1f, 1f));
                    fx.Emit(scorch, Vector3.down * r * .2f, Vector3.zero, r * 3.6f, .7f, WithAlpha(pal.deep, .8f));
                    break;
                }
            }
            Kick(fx.Position, .32f, 4f);
        }

        // ───────── 자주 쓰는 묶음 ─────────

        static void Mist(Fx fx, Color c, float d, int n, float alpha)
        {
            var mist = fx.System("Mist", 7, false, Fx.Mode.Billboard, size: Curve(.5f, 1f, 1.8f), drag: 3f);
            for (int i = 0; i < n; i++)
            {
                Vector3 v = (Radial(Random.value) + Vector3.forward * Random.Range(.2f, 1f)).normalized * Random.Range(4f, 10f);
                fx.Emit(mist, Random.insideUnitSphere * d * .4f, v, d * Random.Range(.6f, 1.1f), Random.Range(.4f, .75f), WithAlpha(c, alpha));
            }
        }

        static void Embers(Fx fx, Palette pal, float scale, int n, float gravity)
        {
            var embers = fx.System("Embers", 6, true, Fx.Mode.Stretch, gravity: gravity, drag: 1.6f);
            for (int i = 0; i < n; i++)
            {
                Vector3 o = Random.onUnitSphere;
                o.y = Mathf.Abs(o.y) * .9f + .1f;
                fx.Emit(embers, o * scale * .2f, o * Random.Range(6f, 20f), scale * Random.Range(.04f, .08f), Random.Range(.5f, 1.1f),
                    Color.Lerp(pal.core, pal.deep, Random.value));
            }
        }

        static void Glitter(Fx fx, Color c, float scale, int n, float speed)
        {
            var glitter = fx.System("Glitter", 12, true, Fx.Mode.Billboard, gravity: -.03f, drag: 2.5f, size: Curve(1f, .8f, 0f));
            for (int i = 0; i < n; i++)
            {
                Vector3 o = Random.onUnitSphere;
                fx.Emit(glitter, o * scale * .3f, o * Random.Range(speed * .4f, speed), scale * Random.Range(.08f, .16f), Random.Range(.6f, 1.2f), c);
            }
        }

        // ───────── 수학 ─────────

        /// <summary>조준 축(+z) 둘레의 단위 원 위 방향</summary>
        static Vector3 Radial(float u)
        {
            float a = u * Mathf.PI * 2f;
            return new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
        }

        /// <summary>+z를 가운데로 halfAngle도 안의 무작위 방향</summary>
        static Vector3 Cone(float halfAngle)
        {
            float a = Random.Range(0f, halfAngle) * Mathf.Deg2Rad;
            float b = Random.Range(0f, Mathf.PI * 2f);
            return new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(a) * Mathf.Sin(b), Mathf.Cos(a));
        }

        static Vector3 Flat(Vector2 v) => new Vector3(v.x, 0f, v.y);

        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        /// <summary>처음·가운데·끝 크기 배율로 된 부드러운 곡선</summary>
        static AnimationCurve Curve(float start, float mid, float end)
        {
            var c = new AnimationCurve(new Keyframe(0f, start), new Keyframe(.35f, mid), new Keyframe(1f, end));
            for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
            return c;
        }

        // ───────── 카메라 반동 ─────────

        static CameraRig.SpeedJuice _juice;

        /// <summary>화면이 짧게 흔들리고 시야가 튄다. 카메라에서 멀수록 약하다</summary>
        static void Kick(Vector3 at, float shake, float fov)
        {
            if (!_juice) _juice = Object.FindAnyObjectByType<CameraRig.SpeedJuice>();
            var cam = Camera.main;
            if (!_juice || !cam) return;
            float near = Mathf.Clamp01(1f - Vector3.Distance(cam.transform.position, at) / 70f);
            if (near <= 0f) return;
            _juice.Kick(shake * near, fov * near);
        }

        /// <summary>
        /// 연출 하나 (발사 충격파 또는 폭발). 자식 입자계들은 root의 지역 공간에서 돈다:
        /// root의 +z가 조준(또는 날아온) 방향이라 Emit 좌표의 z는 "앞"이다
        /// </summary>
        sealed class Fx
        {
            public enum Mode { Billboard, Stretch, Aligned, Flat }

            readonly Transform _root;
            FxRunner _runner;

            public Vector3 Position => _root ? _root.position : Vector3.zero;

            public Fx(Vector3 at, Quaternion rot, float life)
            {
                var go = new GameObject("Bolt blast");
                _root = go.transform;
                _root.SetPositionAndRotation(at, rot);
                Object.Destroy(go, life);
            }

            FxRunner Runner => _runner ? _runner : (_runner = _root.gameObject.AddComponent<FxRunner>());

            /// <summary>처음 잠깐 드래곤을 따라 흐르다 멈춘다 (발사 충격파가 입에서 바로 떨어져 나가지 않게)</summary>
            public void Drift(Vector3 velocity, float damping)
            {
                if (velocity.sqrMagnitude < .01f) return;
                Runner.drift = velocity;
                Runner.damping = damping;
            }

            public void After(float seconds, Action act) => Runner.After(seconds, act);

            public ParticleSystem System(string name, float style, bool glow, Mode mode, float gravity = 0f, float drag = 0f,
                AnimationCurve size = null, float lengthScale = 1.4f)
            {
                var go = new GameObject(name);
                go.transform.SetParent(_root, false);
                if (mode == Mode.Flat) go.transform.rotation = Quaternion.LookRotation(Vector3.up, _root.forward);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.loop = false;
                main.playOnAwake = false;
                main.maxParticles = 128;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.gravityModifier = gravity;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                var shape = ps.shape; shape.enabled = false;
                var emission = ps.emission; emission.enabled = false;
                var fade = ps.colorOverLifetime;
                fade.enabled = true;
                var g = new Gradient();
                g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    glow ? new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.8f, .3f), new GradientAlphaKey(0f, 1f) }
                         : new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .08f), new GradientAlphaKey(.6f, .55f), new GradientAlphaKey(0f, 1f) });
                fade.color = g;
                if (size != null)
                {
                    var sizes = ps.sizeOverLifetime;
                    sizes.enabled = true;
                    sizes.size = new ParticleSystem.MinMaxCurve(1f, size);
                }
                if (drag > 0f)
                {
                    var limit = ps.limitVelocityOverLifetime;
                    limit.enabled = true;
                    limit.limit = 1000f;
                    limit.drag = drag;
                    limit.multiplyDragByParticleSize = false;
                    limit.multiplyDragByParticleVelocity = false;
                }
                if (style >= 9.5f && style < 10.5f) // 잎은 돈다
                {
                    var spin = ps.rotationOverLifetime;
                    spin.enabled = false; // 각속도는 입자마다 Emit에서 준다
                }
                var r = ps.GetComponent<ParticleSystemRenderer>();
                r.sharedMaterial = glow ? Glow : SkillFx.RibbonMaterial;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                switch (mode)
                {
                    case Mode.Stretch:
                        r.renderMode = ParticleSystemRenderMode.Stretch;
                        r.velocityScale = .028f;
                        r.lengthScale = lengthScale;
                        break;
                    case Mode.Aligned:
                    case Mode.Flat:
                        r.renderMode = ParticleSystemRenderMode.Billboard;
                        r.alignment = ParticleSystemRenderSpace.Local;
                        break;
                    default:
                        r.renderMode = ParticleSystemRenderMode.Billboard;
                        break;
                }
                var block = new MaterialPropertyBlock();
                block.SetFloat("_BreathStyle", style);
                block.SetFloat("_Strand", Random.Range(0f, 50f));
                r.SetPropertyBlock(block);
                ps.Play();
                return ps;
            }

            public void Emit(ParticleSystem ps, Vector3 localPos, Vector3 localVel, float size, float life, Color c, float rotation = 0f, float spin = 0f)
            {
                if (!ps) return;
                // Flat 판은 자기 축이 root와 달라서, root 기준 좌표를 그 판 기준으로 옮긴다
                if (ps.transform.localRotation != Quaternion.identity)
                {
                    var inv = Quaternion.Inverse(ps.transform.localRotation);
                    localPos = inv * localPos;
                    localVel = inv * localVel;
                }
                ps.Emit(new ParticleSystem.EmitParams
                {
                    position = localPos, velocity = localVel, startSize = size, startLifetime = life, startColor = c,
                    rotation = rotation, angularVelocity = spin
                }, 1);
            }

            /// <summary>잠깐 번쩍이는 빛 (드래곤 머리·땅을 비춘다)</summary>
            public void Light(Vector3 localPos, Color c, float range, float intensity, float life)
            {
                var go = new GameObject("Blast light");
                go.transform.SetParent(_root, false);
                go.transform.localPosition = localPos;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = Color.Lerp(c, Color.white, .35f);
                l.range = range;
                l.intensity = intensity;
                l.shadows = LightShadows.None;
                var f = go.AddComponent<FxLightFade>();
                f.peak = intensity;
                f.life = life;
            }

            /// <summary>입에서 앞으로 벌어지는 증기 원뿔 (반지름·길이가 시간에 따라 커지며 옅어진다)</summary>
            public void Cone(float length0, float length1, float rim0, float rim1, float life, Color c, float alpha)
            {
                var go = new GameObject("Vapor cone");
                go.transform.SetParent(_root, false);
                var cone = go.AddComponent<FxCone>();
                cone.Init(length0, length1, rim0, rim1, life, c, alpha, Glow);
            }

            /// <summary>돌 조각 하나 (각진 바위 메시, 빙글 돌며 떨어진다)</summary>
            public void Chunk(Vector3 localPos, Vector3 localVel, float size, float life, Color c, float gravity)
            {
                var go = new GameObject("Rock chip");
                go.transform.SetPositionAndRotation(_root.TransformPoint(localPos), Random.rotation);
                go.transform.localScale = new Vector3(size, size * Random.Range(.7f, 1f), size * Random.Range(.8f, 1.2f));
                go.AddComponent<MeshFilter>().sharedMesh = FxChunk.RockMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = FxChunk.Material;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", c);
                block.SetColor("_Color", c);
                mr.SetPropertyBlock(block);
                var chunk = go.AddComponent<FxChunk>();
                chunk.velocity = _root.TransformDirection(localVel);
                chunk.gravity = gravity * 9.81f;
                chunk.life = life;
                chunk.spin = Random.onUnitSphere * Random.Range(300f, 900f);
            }
        }
    }

    /// <summary>연출 하나의 시간표: 늦게 터지는 부품과, 처음 잠깐 드래곤을 따라 흐르는 움직임</summary>
    internal sealed class FxRunner : MonoBehaviour
    {
        public Vector3 drift;
        public float damping = 6f;
        readonly List<(float at, Action act)> _steps = new List<(float, Action)>();
        float _age;

        public void After(float seconds, Action act)
        {
            if (seconds <= 0f) act();
            else _steps.Add((seconds, act));
        }

        void Update()
        {
            if (GamePause.IsPaused) return;
            float dt = Time.deltaTime;
            _age += dt;
            if (drift.sqrMagnitude > .001f)
            {
                transform.position += drift * dt;
                drift *= Mathf.Exp(-damping * dt);
            }
            for (int i = _steps.Count - 1; i >= 0; i--)
            {
                if (_age < _steps[i].at) continue;
                var act = _steps[i].act;
                _steps.RemoveAt(i);
                act();
            }
        }
    }

    internal sealed class FxLightFade : MonoBehaviour
    {
        public float peak, life = .2f;
        Light _light;
        float _age;

        void Awake() => _light = GetComponent<Light>();

        void Update()
        {
            if (GamePause.IsPaused) return;
            _age += Time.deltaTime;
            float t = _age / Mathf.Max(.01f, life);
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            float k = 1f - t;
            _light.intensity = peak * k * k;
        }
    }

    /// <summary>증기 원뿔: 끝이 열린 원뿔 메시. 셰이더 9번(결이 진 증기 막)으로 그리고 정점 색으로 옅어진다</summary>
    internal sealed class FxCone : MonoBehaviour
    {
        const int Around = 40, Along = 4;
        Mesh _mesh;
        Color[] _colors;
        float _l0, _l1, _r0, _r1, _life, _alpha, _age;
        Color _color;

        public void Init(float length0, float length1, float rim0, float rim1, float life, Color c, float alpha, Material mat)
        {
            _l0 = length0; _l1 = length1; _r0 = rim0; _r1 = rim1; _life = life; _color = c; _alpha = alpha;
            _mesh = new Mesh { name = "Vapor cone" };
            var verts = new Vector3[(Around + 1) * Along];
            var uvs = new Vector2[verts.Length];
            _colors = new Color[verts.Length];
            var tris = new int[Around * (Along - 1) * 6];
            for (int j = 0; j < Along; j++)
            {
                float v = j / (float)(Along - 1);
                // 입 쪽은 좁고 끝은 활짝: 반지름 1의 원뿔 (Transform 크기로 늘린다)
                float radius = Mathf.Lerp(.18f, 1f, Mathf.Pow(v, .7f));
                for (int i = 0; i <= Around; i++)
                {
                    float u = i / (float)Around;
                    float a = u * Mathf.PI * 2f;
                    int k = j * (Around + 1) + i;
                    verts[k] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, v);
                    uvs[k] = new Vector2(u, v);
                }
            }
            int t = 0;
            for (int j = 0; j < Along - 1; j++)
            for (int i = 0; i < Around; i++)
            {
                int a = j * (Around + 1) + i, b = a + Around + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
            }
            _mesh.vertices = verts;
            _mesh.uv = uvs;
            _mesh.triangles = tris;
            _mesh.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var mr = gameObject.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var block = new MaterialPropertyBlock();
            block.SetFloat("_BreathStyle", 9f);
            block.SetFloat("_Strand", Random.Range(0f, 50f));
            mr.SetPropertyBlock(block);
            Draw(0f);
        }

        void Update()
        {
            if (GamePause.IsPaused) return;
            _age += Time.deltaTime;
            float t = _age / Mathf.Max(.01f, _life);
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            Draw(t);
        }

        void Draw(float t)
        {
            float grow = 1f - (1f - t) * (1f - t) * (1f - t);
            float rim = Mathf.Lerp(_r0, _r1, grow);
            transform.localScale = new Vector3(rim, rim, Mathf.Lerp(_l0, _l1, grow));
            float a = _alpha * (t < .12f ? t / .12f : 1f - Mathf.SmoothStep(0f, 1f, (t - .12f) / .88f));
            var c = new Color(_color.r, _color.g, _color.b, a);
            for (int i = 0; i < _colors.Length; i++) _colors[i] = c;
            _mesh.colors = _colors;
        }

        void OnDestroy()
        {
            if (_mesh) Destroy(_mesh);
        }
    }

    /// <summary>폭발에 튀는 돌 조각: 각진 바위 메시가 돌며 포물선으로 떨어지고 끝에 작아져 사라진다</summary>
    internal sealed class FxChunk : MonoBehaviour
    {
        public Vector3 velocity, spin;
        public float gravity = 9.81f, life = 1f;
        float _age;
        Vector3 _scale;

        static Mesh _rock;
        static Material _mat;

        /// <summary>면마다 조금씩 다르게 깎인 바위 (12면, 면별 법선으로 각이 산다)</summary>
        public static Mesh RockMesh
        {
            get
            {
                if (_rock) return _rock;
                var rng = new System.Random(7);
                float J() => .8f + (float)rng.NextDouble() * .4f;
                var p = new[]
                {
                    new Vector3(0, .62f * J(), 0), new Vector3(0, -.55f * J(), 0),
                    new Vector3(.5f * J(), .12f, .1f), new Vector3(.08f, -.05f, .52f * J()), new Vector3(-.5f * J(), .08f, .05f),
                    new Vector3(-.06f, .02f, -.5f * J()), new Vector3(.34f, -.22f, -.34f), new Vector3(-.3f, -.18f, .34f)
                };
                int[] faces =
                {
                    0, 3, 2, 0, 4, 3, 0, 5, 4, 0, 2, 5,
                    1, 2, 3, 1, 3, 7, 1, 7, 4, 1, 4, 5, 1, 5, 6, 1, 6, 2,
                    2, 6, 5, 3, 4, 7
                };
                var verts = new Vector3[faces.Length];
                var tris = new int[faces.Length];
                for (int i = 0; i < faces.Length; i++)
                {
                    verts[i] = p[faces[i]];
                    tris[i] = i;
                }
                _rock = new Mesh { name = "Rock chip", vertices = verts, triangles = tris };
                _rock.RecalculateNormals();
                _rock.RecalculateBounds();
                return _rock;
            }
        }

        public static Material Material
        {
            get
            {
                if (_mat) return _mat;
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader) shader = Shader.Find("Standard");
                _mat = shader ? new Material(shader) { name = "Rock chip" } : SkillFx.Mat;
                return _mat;
            }
        }

        void Start() => _scale = transform.localScale;

        void Update()
        {
            if (GamePause.IsPaused) return;
            float dt = Time.deltaTime;
            _age += dt;
            float t = _age / Mathf.Max(.01f, life);
            if (t >= 1f)
            {
                Destroy(gameObject);
                return;
            }
            velocity += Vector3.down * gravity * dt;
            velocity *= Mathf.Exp(-.6f * dt);
            transform.position += velocity * dt;
            transform.Rotate(spin * dt, Space.World);
            if (t > .75f) transform.localScale = _scale * (1f - (t - .75f) / .25f);
        }
    }
}
