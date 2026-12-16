using System.Collections.Generic;
using DragonRecipe.Skills;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>브레스·볼트가 땅에 남기는 원소 지대 (R-431)</summary>
    public class GroundZoneTests
    {
        [Test]
        public void Elements_LeaveTheirOwnGround()
        {
            Assert.AreEqual(GroundZoneKind.Fire, GroundZoneRules.KindOf(BreathElement.Fire));
            Assert.AreEqual(GroundZoneKind.Ice, GroundZoneRules.KindOf(BreathElement.Ice));
            Assert.AreEqual(GroundZoneKind.Water, GroundZoneRules.KindOf(BreathElement.Water));
            Assert.AreEqual(GroundZoneKind.None, GroundZoneRules.KindOf(BreathElement.Wind), "바람은 땅에 남기지 않는다");
            Assert.AreEqual(GroundZoneKind.Poison, GroundZoneRules.KindOf(BoltElement.Poison));
            Assert.AreEqual(GroundZoneKind.Ice, GroundZoneRules.KindOf(BoltElement.Ice));
            Assert.Greater(GroundZoneRules.Duration(GroundZoneKind.Fire, true), GroundZoneRules.Duration(GroundZoneKind.Fire, false), "볼트가 브레스보다 오래 남는다");
        }

        [Test]
        public void SameElementNearby_GrowsInsteadOfStacking()
        {
            var set = new GroundZoneSet();
            set.Add(GroundZoneKind.Fire, Vector3.zero, 2f, 4f, 1f, 0f);
            Assert.IsNotNull(set.Created);
            for (int i = 1; i <= 30; i++)
                set.Add(GroundZoneKind.Fire, new Vector3(0.3f * (i % 3), 0f, 0f), 2f, 4f, 1f, i * 0.05f);
            Assert.AreEqual(1, set.Zones.Count, "브레스를 계속 뿜어도 한 자리에 지대가 쌓이지 않는다");
            Assert.LessOrEqual(set.Zones[0].radius, GroundZoneRules.MaxRadius);
            Assert.Greater(set.Zones[0].radius, 2f, "계속 맞히면 조금씩 넓어진다");
            Assert.AreEqual(1.5f + 4f, set.Zones[0].ends, 1e-4f, "마지막으로 맞힌 때부터 다시 센다");

            set.Add(GroundZoneKind.Fire, new Vector3(20f, 0f, 0f), 2f, 4f, 1f, 2f);
            Assert.AreEqual(2, set.Zones.Count, "멀리 떨어지면 따로 생긴다");
        }

        [Test]
        public void BreathStroke_JoinsHitsIntoOneUnbrokenLine()
        {
            var set = new GroundZoneSet();
            // 빠르게 날며 뿜어 맞은 자리가 0.05초마다 1.5m씩 벌어진다
            for (int i = 0; i < 20; i++)
                set.Add(GroundZoneKind.Fire, new Vector3(i * 1.5f, 0f, 0f), 1.5f, 3.5f, 1f, i * 0.05f, stroke: true);
            Assert.Greater(set.Zones.Count, 1, "길어지면 여러 토막으로 나뉜다");
            for (int i = 0; i < set.Zones.Count; i++)
            {
                Assert.IsTrue(set.Zones[i].stroke);
                Assert.LessOrEqual(set.Zones[i].Length, GroundZoneRules.MaxStroke + 1e-3f);
                if (i > 0) Assert.AreEqual(set.Zones[i - 1].end, set.Zones[i].center, "토막이 빈틈없이 이어진다");
            }
            for (float x = 0f; x <= 28.5f; x += 0.5f)
            {
                bool covered = false;
                foreach (var z in set.Zones) covered |= z.DistanceTo(new Vector3(x, 0f, 0.5f)) <= z.radius;
                Assert.IsTrue(covered, $"{x}m 자리가 비었다");
            }

            // 한 프레임에 이미 그은 자리 안쪽이 또 맞아도 띠가 되돌아가지 않는다
            var tip = set.Zones[set.Zones.Count - 1].end;
            set.Add(GroundZoneKind.Fire, new Vector3(27f, 0f, 0f), 1.5f, 3.5f, 1f, 0.96f, stroke: true);
            Assert.AreEqual(tip, set.Zones[set.Zones.Count - 1].end);

            // 휘며 그으면 꺾이는 자리에서 새 토막이 이어진다 (모서리가 비지 않게)
            int straightCount = set.Zones.Count;
            for (int i = 1; i <= 6; i++)
                set.Add(GroundZoneKind.Fire, new Vector3(28.5f, 0f, i * 1.5f), 1.5f, 3.5f, 1f, 0.96f + i * 0.05f, stroke: true);
            Assert.Greater(set.Zones.Count, straightCount);
            foreach (var p in new[] { new Vector3(28.5f, 0f, 0f), new Vector3(28.5f, 0f, 4.5f), new Vector3(28.5f, 0f, 9f) })
            {
                bool covered = false;
                foreach (var z in set.Zones) covered |= z.DistanceTo(p) <= z.radius;
                Assert.IsTrue(covered, $"꺾인 자리 {p} 가 비었다");
            }

            // 한참 뒤에 다시 뿜으면 이어지지 않고 새로 긋는다
            int before = set.Zones.Count;
            set.Add(GroundZoneKind.Fire, new Vector3(100f, 0f, 0f), 1.5f, 3.5f, 1f, 5f, stroke: true);
            Assert.AreEqual(before + 1, set.Zones.Count);
        }

        [Test]
        public void ElementsMeet_WaterPutsOutFire_FireMeltsIce_IceFreezesWater()
        {
            var set = new GroundZoneSet();
            set.Add(GroundZoneKind.Fire, Vector3.zero, 3f, 6f, 1f, 0f);
            set.Add(GroundZoneKind.Water, new Vector3(1f, 0f, 0f), 3f, 10f, 0f, 1f);
            Assert.AreEqual(1, set.Ended.Count, "물이 불을 끈다");
            Assert.AreEqual(GroundZoneKind.Water, set.Ended[0].endedBy);
            Assert.AreEqual(GroundZoneKind.Water, set.Zones[0].kind);

            set.Add(GroundZoneKind.Ice, Vector3.zero, 3f, 7f, 0f, 2f);
            Assert.AreEqual(1, set.Changed.Count, "얼음이 물웅덩이를 얼린다");
            Assert.AreEqual(GroundZoneKind.Ice, set.Zones[0].kind);
            Assert.AreEqual(1, set.Zones.Count);

            set.Add(GroundZoneKind.Fire, Vector3.zero, 3f, 6f, 1f, 3f);
            Assert.AreEqual(GroundZoneKind.Water, set.Zones[0].kind, "불이 얼음을 녹여 물웅덩이가 된다");

            set.Add(GroundZoneKind.Poison, new Vector3(30f, 0f, 0f), 3f, 8f, 1f, 4f);
            set.Add(GroundZoneKind.Water, new Vector3(30f, 0f, 0f), 3f, 10f, 0f, 4.5f);
            Assert.IsTrue(set.Ended.Exists(z => z.endedBy == GroundZoneKind.Water), "물이 독을 씻어 낸다");
        }

        [Test]
        public void ZonesExpire_TickOnInterval_AndAreCapped()
        {
            var set = new GroundZoneSet();
            set.Add(GroundZoneKind.Poison, Vector3.zero, 2f, 8f, 0.4f, 0f);
            var due = new List<GroundZone>();
            int ticks = 0;
            for (float t = 0f; t < 8f; t += 0.1f)
            {
                due.Clear();
                set.DueTicks(t, due);
                ticks += due.Count;
            }
            Assert.AreEqual(16, ticks, 1, "0.5초마다 효과");
            var ended = new List<GroundZone>();
            set.Expire(8.01f, ended);
            Assert.AreEqual(1, ended.Count);
            Assert.AreEqual(0, set.Zones.Count);

            for (int i = 0; i < GroundZoneRules.MaxZones + 5; i++)
                set.Add(GroundZoneKind.Fire, new Vector3(i * 20f, 0f, 0f), 2f, 6f, 1f, 10f + i * 0.01f);
            Assert.AreEqual(GroundZoneRules.MaxZones, set.Zones.Count, "너무 많으면 오래된 것부터 사라진다");
        }

        [Test]
        public void Effects_FireBurns_PoisonHurtsAndSlows_IceAndWaterSlow()
        {
            var fire = new GroundZone { kind = GroundZoneKind.Fire, damage = GroundZoneRules.TickDamage(GroundZoneKind.Fire, 2f, true) };
            var hit = GroundZoneRules.EnemyTick(fire);
            Assert.Greater(hit.damage, 0f);
            Assert.Greater(hit.burn, 0f);
            var poison = GroundZoneRules.EnemyTick(new GroundZone { kind = GroundZoneKind.Poison, damage = 0.5f });
            Assert.Greater(poison.damage, 0f);
            Assert.Greater(poison.slow, 0f);
            Assert.Greater(GroundZoneRules.EnemyTick(new GroundZone { kind = GroundZoneKind.Ice }).slow, 0f);
            Assert.Greater(GroundZoneRules.EnemyTick(new GroundZone { kind = GroundZoneKind.Water }).slow, 0f);
            Assert.AreEqual(Vector3.zero, hit.push, "지대는 밀지 않는다");

            Assert.AreEqual(0f, GroundZoneRules.PreyHold(GroundZoneKind.Fire, out bool scatter));
            Assert.IsTrue(scatter, "불 위의 먹이는 놀라 달아난다");
            Assert.Greater(GroundZoneRules.PreyHold(GroundZoneKind.Ice, out _), 0f);
        }
    }
}
