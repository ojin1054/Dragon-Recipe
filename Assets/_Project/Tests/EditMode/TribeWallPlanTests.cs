using DragonRecipe.Tribes;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>R-412 성벽·방책·숲 테두리 모양</summary>
    public class TribeWallPlanTests
    {
        static readonly WallStyle[] Styles = { WallStyle.Bastion, WallStyle.Palisade, WallStyle.Grove };

        [Test]
        public void Outline_StaysBetweenInnerHousesAndClearedGround()
        {
            foreach (var style in Styles)
                for (int seed = 0; seed < 40; seed++)
                {
                    var o = TribeWallPlan.Plan(seed, style, 61f, 76f, 70);
                    Assert.AreEqual(70, o.Count);
                    Assert.GreaterOrEqual(o.Min, 61f - 0.01f, $"{style} {seed}: 안쪽 집 고리를 넘는다");
                    Assert.LessOrEqual(o.Max, 76f + 0.01f, $"{style} {seed}: 마을 자리 밖으로 나간다");
                }
        }

        [Test]
        public void Outline_IsNotACircle_AndDiffersBetweenVillages()
        {
            foreach (var style in Styles)
            {
                var a = TribeWallPlan.Plan(11, style, 48f, 64f, 60);
                var b = TribeWallPlan.Plan(12, style, 48f, 64f, 60);
                Assert.Greater(a.Max - a.Min, 4f, $"{style}: 동그라미처럼 고르다");
                float diff = 0f;
                for (int i = 0; i < 60; i++) diff = Mathf.Max(diff, Mathf.Abs(a.radii[i] - b.radii[i]));
                Assert.Greater(diff, 2f, $"{style}: 마을마다 모양이 같다");
                var again = TribeWallPlan.Plan(11, style, 48f, 64f, 60);
                CollectionAssert.AreEqual(a.radii, again.radii, $"{style}: 같은 마을은 늘 같은 모양");
            }
        }

        [Test]
        public void Bastion_HasCorners_AndStraightWallsBetweenThem()
        {
            for (int seed = 0; seed < 20; seed++)
            {
                var o = TribeWallPlan.Plan(seed, WallStyle.Bastion, 61f, 76f, 72);
                Assert.That(o.corners.Length, Is.InRange(5, 8), "모서리 5~8개");
                // 모서리에서 멀리 떨어진 세 점은 한 줄 위에 있다 (곧은 벽)
                int straight = 0, checkedRuns = 0;
                for (int i = 1; i < o.Count - 1; i++)
                {
                    float a = i / (float)o.Count * Mathf.PI * 2f;
                    bool nearCorner = false;
                    foreach (var c in o.corners)
                        if (Mathf.Abs(Mathf.DeltaAngle(c * Mathf.Rad2Deg, a * Mathf.Rad2Deg)) < 360f / o.Count * 1.6f) nearCorner = true;
                    if (nearCorner) continue;
                    Vector3 p0 = o.Point(i - 1), p1 = o.Point(i), p2 = o.Point(i + 1);
                    float off = Vector3.Cross((p2 - p0).normalized, p1 - p0).magnitude;
                    checkedRuns++;
                    if (off < 0.05f) straight++;
                }
                Assert.Greater(checkedRuns, 0);
                Assert.GreaterOrEqual(straight, checkedRuns * 0.9f, $"{seed}: 모서리 사이 벽이 곧지 않다");
            }
        }

        [Test]
        public void Outline_StepsAroundWaterAndFollowsTheLand()
        {
            // 동쪽(각 −0.5 ~ 0.5)은 70m 안쪽이 물, 서쪽은 66m 넘어서 언덕이 솟는다
            float Cost(float ang, float r)
            {
                float a = Mathf.DeltaAngle(0f, ang * Mathf.Rad2Deg);
                if (Mathf.Abs(a) < 28f && r < 70f) return TribeWallPlan.Blocked;
                if (Mathf.Abs(Mathf.DeltaAngle(180f, ang * Mathf.Rad2Deg)) < 40f && r > 66f) return (r - 66f) * 0.35f * 3f;
                return 0f;
            }
            foreach (var style in new[] { WallStyle.Palisade, WallStyle.Grove })
                for (int seed = 0; seed < 10; seed++)
                {
                    var o = TribeWallPlan.Plan(seed, style, 61f, 76f, 72, Cost);
                    Assert.Greater(o.RadiusAt(0f), 67f, $"{style} {seed}: 물을 피해 바깥으로 돈다");
                    Assert.Less(o.RadiusAt(Mathf.PI), 69f, $"{style} {seed}: 언덕 앞에서 안쪽으로 비킨다");
                }
            for (int seed = 0; seed < 10; seed++)
            {
                var o = TribeWallPlan.Plan(seed, WallStyle.Bastion, 61f, 76f, 72, Cost);
                foreach (var c in o.corners)
                    Assert.Less(Cost(c, o.RadiusAt(c)), TribeWallPlan.Blocked, $"{seed}: 성벽 모서리가 물 위에 선다");
            }
        }
    }
}
