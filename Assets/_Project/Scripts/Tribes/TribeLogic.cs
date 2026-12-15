using System;
using System.Collections.Generic;
using DragonRecipe.Farm;
using UnityEngine;

namespace DragonRecipe.Tribes
{
    /// <summary>병사가 드래곤을 대하는 태도</summary>
    public enum Aggression
    {
        /// <summary>쏘지 않음</summary>
        None,
        /// <summary>마을 땅에 들어오면 쏨</summary>
        Territorial,
        /// <summary>사거리 안이면 쏨</summary>
        Full
    }

    /// <summary>종족 호감도·제물·축복·전쟁 계산 (순수 함수 → 테스트 가능). rand는 [0, 1) 난수</summary>
    public static class TribeLogic
    {
        public static readonly Tribe[] All = { Tribe.Human, Tribe.Orc, Tribe.Elf };

        /// <summary>예전 저장에 없던 종족 기록을 채운다</summary>
        public static void Ensure(TribeState state, TribeSettings s)
        {
            state.tribes ??= new List<TribeRecord>();
            state.altar ??= new List<Offering>();
            state.war ??= new WarState();
            foreach (var t in All)
                if (state.Get(t) == null)
                    state.tribes.Add(new TribeRecord { tribe = t, reputation = s.StartReputation(t) });
            // 수호신은 한 종족만: 예전 저장에 동맹이 여럿이면 앞 종족 하나만 남기고, 동맹이 있으면 다른 청은 거둔다
            var guardian = Guardian(state, out var g) ? g : (Tribe?)null;
            if (guardian == null) return;
            foreach (var r in state.tribes)
            {
                if (r.tribe == guardian.Value) continue;
                r.allied = false;
                r.pleaPending = false;
            }
        }

        public static TribeState CreateNew(TribeSettings s)
        {
            var state = new TribeState();
            Ensure(state, s);
            return state;
        }

        public static float Reputation(TribeState state, Tribe t) => state.Get(t)?.reputation ?? 0f;

        public static Standing StandingOf(float rep, TribeSettings s)
        {
            if (rep <= s.hostileAt) return Standing.Hostile;
            if (rep <= s.waryAt) return Standing.Wary;
            if (rep >= s.reveredAt) return Standing.Revered;
            if (rep >= s.friendlyAt) return Standing.Friendly;
            return Standing.Neutral;
        }

        public static Standing StandingOf(TribeState state, Tribe t, TribeSettings s) => StandingOf(Reputation(state, t), s);

        /// <summary>
        /// 이번 비행에 둥지를 습격하러 올 종족들. 적대인 종족마다 roll()(0~1)이 nestRaidChance보다 작으면 온다.
        /// 참전 중(방어전)에는 오지 않는다
        /// </summary>
        public static List<Tribe> NestRaiders(TribeState state, TribeSettings s, System.Func<float> roll)
        {
            var list = new List<Tribe>();
            if (state == null || s == null || state.war.status == WarStatus.Joined) return list;
            foreach (var t in All)
                if (StandingOf(state, t, s) == Standing.Hostile && roll() < s.nestRaidChance) list.Add(t);
            return list;
        }

        /// <summary>습격대가 턴 만큼 창고에서 사라질 먹이 수 (창고에 있는 만큼만)</summary>
        public static int NestRaidLoot(int raidersReached, int stored, TribeSettings s)
            => Mathf.Clamp(raidersReached * Mathf.Max(0, s.nestRaidLootPerRaider), 0, Mathf.Max(0, stored));

        /// <summary>호감도 바 (0~1): 최저 = 0, 최고 = 1</summary>
        public static float Normalized(float rep, TribeSettings s)
            => Mathf.InverseLerp(s.minReputation, s.maxReputation, rep);

        public static void Add(TribeState state, Tribe t, float delta, TribeSettings s)
        {
            var r = state.Get(t);
            if (r == null) return;
            r.reputation = Mathf.Clamp(r.reputation + delta, s.minReputation, s.maxReputation);
        }

        /// <summary>
        /// 다른 종족을 공격해 오르는 호감도: 비행 한 번에 종족마다 attackGainPerFlight까지만 오른다.
        /// 실제로 오른 양을 돌려준다
        /// </summary>
        public static float AddAttackGain(TribeState state, Tribe t, float gain, TribeSettings s)
        {
            var r = state.Get(t);
            if (r == null || gain <= 0f) return 0f;
            if (s.attackGainPerFlight > 0f) gain = Mathf.Min(gain, Mathf.Max(0f, s.attackGainPerFlight - r.flightAttackGain));
            if (gain <= 0f) return 0f;
            r.flightAttackGain += gain;
            Add(state, t, gain, s);
            return gain;
        }

        // ───────────── 드래곤의 행동 ─────────────

        /// <summary>
        /// 드래곤이 종족을 공격함.
        /// 사람 공격 → 사람 크게 하락, 오크 상승, 엘프 미약하게 상승.
        /// 오크 공격 → 오크 크게 하락, 사람 상승, 엘프 미약하게 상승.
        /// 엘프 공격 → 엘프 적대감 크게 상승.
        /// 참전 중이면 적 편 공격은 승률을 올리고, 편든 쪽 공격은 깎는다.
        /// </summary>
        /// <param name="repScale">호감도 변화 배율 (방어전 침입자는 작게: 수십 명을 쓰러뜨려도 한 번에 치솟지 않게)</param>
        /// <param name="contribution">참전 중 승률 기여 (쓰러뜨린 수)</param>
        public static void RegisterAttack(TribeState state, TribeSettings s, Tribe target, float repScale = 1f, float contribution = 1f)
        {
            var rec = state.Get(target);
            if (rec != null) rec.attacksReceived++;
            float k = Mathf.Max(0f, repScale);
            switch (target)
            {
                case Tribe.Human:
                    Add(state, Tribe.Human, -s.attackedLoss * k, s);
                    AddAttackGain(state, Tribe.Orc, s.rivalGain * k, s);
                    AddAttackGain(state, Tribe.Elf, s.elfSideGain * k, s);
                    break;
                case Tribe.Orc:
                    Add(state, Tribe.Orc, -s.attackedLoss * k, s);
                    AddAttackGain(state, Tribe.Human, s.rivalGain * k, s);
                    AddAttackGain(state, Tribe.Elf, s.elfSideGain * k, s);
                    break;
                case Tribe.Elf:
                    Add(state, Tribe.Elf, -s.elfAttackedLoss * k, s);
                    break;
            }

            // 수호신으로 모신 드래곤이 자기들을 공격함: 배신. 동맹이 바로 깨지고 오래 원망한다
            if (rec != null && rec.allied && k > 0f)
            {
                rec.allied = false;
                rec.pleaCooldown = Mathf.Max(rec.pleaCooldown, s.betrayalCooldown);
                Add(state, target, -s.betrayalLoss, s);
            }

            var war = state.war;
            if (war.status == WarStatus.Joined)
            {
                if (target == war.Enemy(war.joined)) war.contribution += contribution;
                else if (target == war.joined) war.contribution = Mathf.Max(0f, war.contribution - contribution);
            }
        }

        /// <summary>엘프 땅에서 먹이를 사냥함: 엘프가 조금 싫어한다</summary>
        public static void RegisterElfLandHunt(TribeState state, TribeSettings s)
            => Add(state, Tribe.Elf, -s.elfLandHuntLoss, s);

        // ───────────── 단계별 효과 ─────────────

        /// <summary>병사가 드래곤을 쏘는지. 참전한 전쟁의 적 편은 단계와 상관없이 쏜다</summary>
        public static Aggression AggressionOf(TribeState state, Tribe t, TribeSettings s)
        {
            var war = state.war;
            if (war.status == WarStatus.Joined && war.Enemy(war.joined) == t) return Aggression.Full;
            return StandingOf(state, t, s) switch
            {
                Standing.Hostile => Aggression.Full,
                Standing.Wary => Aggression.Territorial,
                _ => Aggression.None
            };
        }

        /// <summary>마을의 병사 수: 적대할수록 많고, 전쟁에 지면 절반</summary>
        public static int SoldierCount(TribeState state, Tribe t, TribeSettings s)
        {
            int n = s.Combat(t).soldiers;
            switch (StandingOf(state, t, s))
            {
                case Standing.Hostile: n += 3; break;
                case Standing.Wary: n += 1; break;
            }
            var rec = state.Get(t);
            if (rec != null && rec.weakenedFlights > 0) n = Mathf.Max(1, n / 2);
            return n;
        }

        /// <summary>지금 받는 축복 전부 (우호·숭배 종족 + 승전). FarmBuffs.Apply에 그대로 넘길 수 있다</summary>
        public static List<ActiveBuff> Blessings(TribeState state, TribeSettings s)
        {
            var list = new List<ActiveBuff>();
            foreach (var t in All)
            {
                var b = s.Blessing(t);
                var effects = StandingOf(state, t, s) switch
                {
                    Standing.Revered => b.revered,
                    Standing.Friendly => b.friendly,
                    _ => null
                };
                if (effects != null && effects.Count > 0)
                    list.Add(new ActiveBuff { sourceId = $"tribe_{t}", effects = effects, flightsLeft = 1 });
            }
            if (state.victoryFlightsLeft > 0 && s.victoryBlessing.Count > 0)
                list.Add(new ActiveBuff { sourceId = "tribe_victory", effects = s.victoryBlessing, flightsLeft = state.victoryFlightsLeft });
            return list;
        }

        /// <summary>
        /// 비행 한 번이 끝난 뒤: 호감도가 원래 자리로 조금 돌아가고, 우호 종족이 제물을 보내고,
        /// 전쟁이 진행되거나 새로 일어난다.
        /// </summary>
        public static TribeReport AfterFlight(TribeState state, TribeSettings s, Func<float> rand)
        {
            Ensure(state, s);
            var report = new TribeReport();
            foreach (var t in All) report.repBefore[(int)t] = Reputation(state, t);

            // 시간이 지나면 처음 마음으로 돌아간다. 엘프의 원한은 오래간다.
            // 수호신으로 모신 종족(동맹)은 숭배 선으로 돌아간다: 해치지 않는 한 동맹이 이어진다
            foreach (var r in state.tribes)
            {
                float home = r.allied ? Mathf.Max(s.StartReputation(r.tribe), s.reveredAt) : s.StartReputation(r.tribe);
                float step = r.tribe == Tribe.Elf && r.reputation < home ? s.elfGrudgeDecay : s.decayPerFlight;
                r.reputation = Mathf.MoveTowards(r.reputation, home, step);
                r.flightAttackGain = 0f; // 다음 비행은 상한이 새로 찬다
                if (r.weakenedFlights > 0) r.weakenedFlights--;
            }
            if (state.victoryFlightsLeft > 0) state.victoryFlightsLeft--;

            // 제물 (단계는 감쇠 전 호감도로 판정: 이번 비행의 결과를 바로 돌려준다)
            foreach (var t in All)
            {
                var standing = StandingOf(report.repBefore[(int)t], s);
                float scale = t == Tribe.Elf ? s.elfOfferingScale : 1f;
                int count = 0;
                bool rareChance = false;
                if (standing == Standing.Revered)
                {
                    if (rand() < scale) count++;
                    if (rand() < s.reveredExtraChance * scale) count++;
                    rareChance = true;
                }
                else if (standing == Standing.Friendly && rand() < s.friendlyOfferingChance * scale)
                {
                    count++;
                }
                // 수호신께 드리는 제물: 동맹은 하나를 더 보낼 수 있다
                if (IsAllied(state, t) && rand() < s.allyExtraOfferingChance * scale) count++;
                for (int i = 0; i < count && state.altar.Count < s.altarCapacity; i++)
                {
                    var o = new Offering { from = t, foodId = s.OfferingFood(t), rare = rareChance && rand() < s.reveredRareChance };
                    state.altar.Add(o);
                    report.offerings.Add(o);
                }
            }

            StepAlliances(state, s, report);
            StepWar(state, s, rand, report);

            foreach (var t in All) report.repAfter[(int)t] = Reputation(state, t);
            return report;
        }

        // ───────────── 수호신 동맹 ─────────────

        /// <summary>맞수 종족 (사람 ↔ 오크): 한쪽을 수호하면 다른 쪽은 청하러 오지 않는다</summary>
        public static bool Rivals(Tribe a, Tribe b) => (a == Tribe.Human && b == Tribe.Orc) || (a == Tribe.Orc && b == Tribe.Human);

        public static bool IsAllied(TribeState state, Tribe t) => state.Get(t)?.allied ?? false;

        /// <summary>드래곤을 수호신으로 모신 종족 (수호신은 한 종족만 모실 수 있다)</summary>
        public static bool Guardian(TribeState state, out Tribe tribe)
        {
            foreach (var t in All)
                if (IsAllied(state, t)) { tribe = t; return true; }
            tribe = default;
            return false;
        }

        /// <summary>둥지 앞에서 답을 기다리는 사절의 종족 (한 번에 한 종족만 온다)</summary>
        public static bool PendingPlea(TribeState state, out Tribe tribe)
        {
            foreach (var t in All)
                if (state.Get(t)?.pleaPending ?? false) { tribe = t; return true; }
            tribe = default;
            return false;
        }

        /// <summary>
        /// 이 종족이 수호신이 되어 달라고 청하러 올 수 있는지: 숭배 단계이고, 드래곤이 아직 어느 종족의 수호신도 아니고,
        /// 거절·배신 뒤 기다리는 중이 아니고, 참전한 전쟁의 적 편이 아니다
        /// </summary>
        public static bool CanPlea(TribeState state, Tribe t, TribeSettings s, float reputation)
        {
            var r = state.Get(t);
            if (r == null || r.allied || r.pleaPending || r.pleaCooldown > 0) return false;
            if (StandingOf(reputation, s) != Standing.Revered) return false;
            if (Guardian(state, out _)) return false; // 수호신은 한 곳에서만
            var war = state.war;
            return !(war.status == WarStatus.Joined && war.Enemy(war.joined) == t);
        }

        /// <summary>
        /// 비행 한 번 뒤 동맹 쪽: 기다림이 줄고, 호감도가 동맹을 거둘 선 아래면 동맹(과 기다리던 청)이 풀리고,
        /// 숭배에 닿은 종족이 사절을 보낸다 (단계는 감쇠 전 호감도로: 제물과 같다)
        /// </summary>
        static void StepAlliances(TribeState state, TribeSettings s, TribeReport report)
        {
            foreach (var r in state.tribes)
            {
                if (r.pleaCooldown > 0) r.pleaCooldown--;
                // 감쇠(동맹은 숭배 선으로 되돌아감)가 끌어올리기 전 값으로도 본다: 이번 비행에 크게 해쳤으면 풀린다
                if (Mathf.Min(r.reputation, report.repBefore[(int)r.tribe]) >= s.allianceBreakAt) continue;
                if (r.allied)
                {
                    r.allied = false;
                    r.pleaCooldown = Mathf.Max(r.pleaCooldown, s.pleaRetryFlights);
                    report.alliancesBroken.Add(r.tribe);
                }
                r.pleaPending = false;
            }
            if (PendingPlea(state, out _)) return;
            foreach (var t in All)
            {
                if (!CanPlea(state, t, s, report.repBefore[(int)t])) continue;
                state.Get(t).pleaPending = true;
                report.pleas.Add(t);
                return;
            }
        }

        /// <summary>사절의 청을 받아들인다: 동맹이 되고, 맞수 종족은 서운해하며 청을 거둔다</summary>
        public static bool AcceptAlliance(TribeState state, TribeSettings s, Tribe t)
        {
            var r = state.Get(t);
            if (r == null || !r.pleaPending) return false;
            r.pleaPending = false;
            if (Guardian(state, out _)) return false; // 이미 다른 종족의 수호신: 청은 거둬진다
            r.allied = true;
            foreach (var o in All)
            {
                if (o == t) continue;
                var other = state.Get(o);
                if (other != null) other.pleaPending = false;
                if (Rivals(t, o)) Add(state, o, -s.rivalAllianceLoss, s);
            }
            return true;
        }

        /// <summary>사절의 청을 거절한다: 조금 서운해하고, 한참 뒤에 다시 청하러 온다</summary>
        public static bool DeclineAlliance(TribeState state, TribeSettings s, Tribe t)
        {
            var r = state.Get(t);
            if (r == null || !r.pleaPending) return false;
            r.pleaPending = false;
            r.pleaCooldown = Mathf.Max(r.pleaCooldown, s.pleaRetryFlights);
            Add(state, t, -s.declineLoss, s);
            return true;
        }

        // ───────────── 전쟁 ─────────────

        static void StepWar(TribeState state, TribeSettings s, Func<float> rand, TribeReport report)
        {
            var war = state.war;
            if (war.Active)
            {
                war.flightsLeft--;
                if (war.flightsLeft <= 0) ResolveWar(state, s, rand, report);
                return;
            }

            if (war.cooldown > 0)
            {
                war.cooldown--;
                return;
            }
            if (rand() >= s.warStartChance) return;
            StartWar(state, s, PickWarPair(s, rand()), PickWarScale(rand()));
            report.warStarted = true;
        }

        static (Tribe, Tribe) PickWarPair(TribeSettings s, float r)
        {
            float total = Mathf.Max(0.0001f, s.warWeightHumanOrc + s.warWeightHumanElf + s.warWeightOrcElf);
            r *= total;
            if (r < s.warWeightHumanOrc) return (Tribe.Human, Tribe.Orc);
            if (r < s.warWeightHumanOrc + s.warWeightHumanElf) return (Tribe.Human, Tribe.Elf);
            return (Tribe.Orc, Tribe.Elf);
        }

        /// <summary>전쟁 규모 뽑기 (roll 0~1): 소규모 45%, 중규모 35%, 대규모 20%</summary>
        public static WarScale PickWarScale(float roll)
            => roll < 0.45f ? WarScale.Small : roll < 0.8f ? WarScale.Medium : WarScale.Large;

        /// <summary>전쟁터에 편마다 나오는 병사 수 (절반은 앞줄 근접, 절반은 뒷줄 원거리)</summary>
        public static int WarPartySize(WarScale scale)
            => scale == WarScale.Large ? 50 : scale == WarScale.Medium ? 35 : 20;

        /// <summary>
        /// 전쟁터 기세 (R-413): -1 ~ 1. 양수면 A편이, 음수면 B편이 밀어붙인다 (B편은 부호를 뒤집어 쓴다).
        /// 느린 물결 두 개를 겹쳐 수십 초마다 기세가 넘어가므로, 두 편이 늘 똑같이 맞서지 않고 밀고 밀린다.
        /// </summary>
        public static float BrawlSurge(float time, float seed)
        {
            float v = 0.65f * Mathf.Sin(time * 0.11f + seed) + 0.35f * Mathf.Sin(time * 0.29f + seed * 1.7f + 1.3f);
            return Mathf.Clamp(v, -1f, 1f);
        }

        /// <summary>전쟁을 일으킨다. 드래곤과 사이가 좋은 편은 참여를 요청한다</summary>
        public static void StartWar(TribeState state, TribeSettings s, (Tribe a, Tribe b) sides, WarScale scale = WarScale.Medium)
        {
            var war = state.war;
            war.sideA = sides.a;
            war.sideB = sides.b;
            war.scale = scale;
            // 수호신으로 모신 종족은 단계와 상관없이 도움을 청한다
            war.requestA = StandingOf(state, sides.a, s) >= s.requestFrom || IsAllied(state, sides.a);
            war.requestB = StandingOf(state, sides.b, s) >= s.requestFrom || IsAllied(state, sides.b);
            war.status = war.requestA || war.requestB ? WarStatus.Requested : WarStatus.Bystander;
            war.flightsLeft = Mathf.Max(1, s.warDuration);
            war.contribution = 0f;
        }

        /// <summary>요청한 편으로 참전한다. 적 편은 바로 드래곤을 미워하고 공격한다</summary>
        public static bool JoinWar(TribeState state, TribeSettings s, Tribe side)
        {
            var war = state.war;
            if (war.status != WarStatus.Requested || !war.Requested(side)) return false;
            war.status = WarStatus.Joined;
            war.joined = side;
            Add(state, war.Enemy(side), -s.joinEnemyLoss, s);
            return true;
        }

        /// <summary>참여를 거절한다. 요청한 편이 조금 서운해한다</summary>
        public static bool DeclineWar(TribeState state, TribeSettings s)
        {
            var war = state.war;
            if (war.status != WarStatus.Requested) return false;
            if (war.requestA) Add(state, war.sideA, -s.declineLoss, s);
            if (war.requestB) Add(state, war.sideB, -s.declineLoss, s);
            war.status = WarStatus.Declined;
            return true;
        }

        /// <summary>승률 = 기본 + 적 편 공격 × 오름폭 − 뚫린 횟수 × 깎임폭</summary>
        public static float WinChance(WarState war, TribeSettings s)
            => Mathf.Clamp(s.baseWinChance + war.contribution * s.winChancePerAttack - war.breaches * s.breachPenalty,
                s.minWinChance, s.maxWinChance);

        /// <summary>적이 편든 쪽 마을까지 뚫고 들어옴: 승률이 깎이고 편든 쪽이 조금 실망한다</summary>
        public static void RegisterBreach(TribeState state, TribeSettings s)
        {
            var war = state.war;
            if (war.status != WarStatus.Joined) return;
            war.breaches++;
            Add(state, war.joined, -s.breachRepLoss, s);
        }

        /// <summary>
        /// 참전한 전쟁에서 공을 세움 (적 탑을 무너뜨림, 편든 쪽 병사가 적 진영까지 역습): 승률만 오르고 호감도는 그대로.
        /// 참전 중이 아니면 아무 일 없다
        /// </summary>
        public static void RegisterWarGain(TribeState state, float amount)
        {
            var war = state.war;
            if (war.status != WarStatus.Joined || amount <= 0f) return;
            war.contribution += amount;
        }

        /// <summary>적 진영에 닿은 편든 쪽 병사 수로 역습 횟수 (pushesPerGain명마다 한 번)</summary>
        public static int PushGains(int reached, TribeSettings s) => reached / Mathf.Max(1, s.warPushesPerGain);

        /// <summary>방어전 무리 크기 (0 = 첫 무리)</summary>
        public static int RaidSize(int wave, TribeSettings s) => Mathf.Max(1, s.raidBaseSize + wave * s.raidGrowth);

        /// <summary>전쟁 맵: 무리마다 병사 수 (훨씬 많다)</summary>
        public static int WarRaidSize(int wave, TribeSettings s) => Mathf.Max(1, s.warBaseSize + wave * s.warGrowth);

        static void ResolveWar(TribeState state, TribeSettings s, Func<float> rand, TribeReport report)
        {
            var war = state.war;
            report.warEnded = true;
            Tribe winner;
            if (war.status == WarStatus.Joined)
            {
                report.warJoined = true;
                bool won = rand() < WinChance(war, s);
                report.warWon = won;
                winner = won ? war.joined : war.Enemy(war.joined);
                if (won)
                {
                    Add(state, war.joined, s.winGain, s);
                    // 승전 보상은 제단이 가득 차도 받는다
                    for (int i = 0; i < s.winOfferings; i++)
                    {
                        var o = new Offering { from = war.joined, foodId = s.OfferingFood(war.joined), rare = rand() < s.winRareChance };
                        state.altar.Add(o);
                        report.offerings.Add(o);
                    }
                    state.victoryFlightsLeft = s.victoryFlights;
                    state.victoryFrom = war.joined;
                }
                else
                {
                    Add(state, war.joined, -s.loseLoss, s);
                }
            }
            else
            {
                winner = rand() < 0.5f ? war.sideA : war.sideB;
            }

            var loser = war.Enemy(winner);
            var lost = state.Get(loser);
            if (lost != null) lost.weakenedFlights = s.weakenedFlights;
            report.warWinner = winner;
            report.warLoser = loser;
            state.war = new WarState { cooldown = s.warCooldown };
        }
    }
}
