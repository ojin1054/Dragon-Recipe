using System.Collections.Generic;
using DragonRecipe.Flight;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    /// <summary>꼬리·날개가 한 박자 늦게 따라오는 스프링 사슬과 메시를 뼈에 붙이는 규칙</summary>
    public class SoftBodyTests
    {
        static Vector3[] Line(int n, Vector3 origin, Vector3 dir, float seg)
        {
            var r = new Vector3[n];
            for (int i = 0; i < n; i++) r[i] = origin + dir * (seg * i);
            return r;
        }

        [Test]
        public void Chain_AtRest_StaysPut()
        {
            var rest = Line(6, Vector3.zero, Vector3.back, 0.5f);
            var c = new SpringChain(rest);
            for (int i = 0; i < 120; i++) c.Step(rest, 1f / 60f);
            for (int i = 0; i < rest.Length; i++) Assert.Less(Vector3.Distance(rest[i], c.points[i]), 1e-4f);
        }

        [Test]
        public void Chain_TipLagsBehind_ThenCatchesUp()
        {
            var rest = Line(6, Vector3.zero, Vector3.back, 0.5f);
            var c = new SpringChain(rest);
            // 몸이 옆으로 홱 돈다: 쉬는 자리가 오른쪽으로 꺾인다
            var turned = Line(6, Vector3.zero, Vector3.right, 0.5f);
            c.Step(turned, 1f / 60f);
            float tipLag = Vector3.Distance(c.points[5], turned[5]);
            float nearLag = Vector3.Distance(c.points[1], turned[1]);
            Assert.Greater(tipLag, nearLag, "끝이 뿌리 쪽보다 늦게 따라와야 함");
            for (int i = 0; i < 300; i++) c.Step(turned, 1f / 60f);
            Assert.Less(Vector3.Distance(c.points[5], turned[5]), 0.02f, "결국 쉬는 자리로 돌아와야 함");
        }

        [Test]
        public void Chain_KeepsSegmentLengths()
        {
            var rest = Line(5, Vector3.zero, Vector3.back, 0.4f);
            var c = new SpringChain(rest);
            var moved = Line(5, new Vector3(0f, 2f, 1f), Vector3.up, 0.4f);
            for (int i = 0; i < 10; i++)
            {
                c.Step(moved, 1f / 30f);
                for (int j = 1; j < c.Count; j++)
                    Assert.AreEqual(0.4f, Vector3.Distance(c.points[j - 1], c.points[j]), 1e-3f);
            }
        }

        [Test]
        public void Chain_StifferLagsLess()
        {
            var rest = Line(6, Vector3.zero, Vector3.back, 0.5f);
            var turned = Line(6, Vector3.zero, Vector3.right, 0.5f);
            var loose = new SpringChain(rest);
            var stiff = new SpringChain(rest);
            // 1초 동안 끝이 제자리에서 벗어나 있던 정도를 모두 더한다
            float looseLag = 0f, stiffLag = 0f;
            for (int i = 0; i < 60; i++)
            {
                loose.Step(turned, 1f / 60f, 1f);
                stiff.Step(turned, 1f / 60f, 3f);
                looseLag += Vector3.Distance(loose.points[5], turned[5]);
                stiffLag += Vector3.Distance(stiff.points[5], turned[5]);
            }
            Assert.Less(stiffLag, looseLag * 0.7f, "빠르게 날면 꼬리가 곧게 펴진다");
        }

        [Test]
        public void Chain_ZeroTime_DoesNothing()
        {
            var rest = Line(4, Vector3.zero, Vector3.back, 0.5f);
            var c = new SpringChain(rest);
            c.Step(Line(4, Vector3.one, Vector3.right, 0.5f), 0f);
            Assert.AreEqual(rest[3], c.points[3], "일시정지 중에는 그대로");
        }

        [Test]
        public void Weights_SumToOne_AndEndsBelongToTheirBones()
        {
            for (float s = 0f; s <= 2f; s += 0.05f)
            {
                SoftSkin.Weights(s, 2f, 4, out int i0, out float w0, out int i1, out float w1);
                Assert.AreEqual(1f, w0 + w1, 1e-5f);
                Assert.That(i0, Is.InRange(0, 3));
                Assert.That(i1, Is.InRange(0, 3));
            }
            SoftSkin.Weights(0f, 2f, 4, out int a, out float wa, out _, out _);
            Assert.AreEqual(0, a);
            Assert.AreEqual(1f, wa, 1e-5f, "뿌리는 첫 뼈에만");
            SoftSkin.Weights(2f, 2f, 4, out int b, out float wb, out _, out _);
            Assert.AreEqual(3, b);
            Assert.AreEqual(1f, wb, 1e-5f, "끝은 마지막 뼈에만");
        }

        [Test]
        public void Subdivide_SplitsLongEdges_KeepsShortOnes()
        {
            // 길이 방향(z)으로 2 m인 얇은 사각형 (삼각형 2개)
            var pos = new List<Vector3> { new Vector3(0, 0, 0), new Vector3(0.2f, 0, 0), new Vector3(0.2f, 0, -2f), new Vector3(0, 0, -2f) };
            var nrm = new List<Vector3> { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            var uv = new List<Vector2> { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            var tris = new List<int> { 0, 1, 2, 0, 2, 3 };
            SoftSkin.Subdivide(pos, nrm, uv, tris, Vector3.back, 0.3f);
            Assert.Greater(tris.Count, 6 * 4, "길이 방향으로 잘게 나뉘어야 함");
            Assert.AreEqual(pos.Count, nrm.Count);
            Assert.AreEqual(pos.Count, uv.Count);
            for (int t = 0; t < tris.Count; t += 3)
            for (int k = 0; k < 3; k++)
            {
                var a = pos[tris[t + k]];
                var b = pos[tris[t + (k + 1) % 3]];
                Assert.LessOrEqual(Mathf.Abs(a.z - b.z), 0.3f + 1e-4f);
            }

            // 짧은 메시는 그대로
            var p2 = new List<Vector3> { Vector3.zero, Vector3.right, Vector3.forward * 0.1f };
            var t2 = new List<int> { 0, 1, 2 };
            SoftSkin.Subdivide(p2, null, null, t2, Vector3.back, 0.3f);
            Assert.AreEqual(3, p2.Count);
            Assert.AreEqual(3, t2.Count);
        }

        [Test]
        public void Tree_Branches_KeepLengths_AndReturnToRest()
        {
            var rest = BirdWing.Layout(-1, 2.45f, 0.2f, -0.95f, -0.5f);
            var tree = new SpringTree(rest, BirdWing.Parents);
            // 어깨를 홱 돌린 자세
            var turned = new Vector3[rest.Length];
            float cs = Mathf.Cos(40f * Mathf.Deg2Rad), sn = Mathf.Sin(40f * Mathf.Deg2Rad); // y축으로 40도
            for (int i = 0; i < rest.Length; i++)
                turned[i] = new Vector3(rest[i].x * cs + rest[i].z * sn, rest[i].y, -rest[i].x * sn + rest[i].z * cs);
            tree.Step(turned, 1f / 60f);
            Assert.Greater(Vector3.Distance(tree.points[BirdWing.Tip], turned[BirdWing.Tip]),
                Vector3.Distance(tree.points[BirdWing.Elbow], turned[BirdWing.Elbow]), "날개 끝이 팔보다 늦게 따라와야 함");
            for (int s = 0; s < 300; s++)
            {
                tree.Step(turned, 1f / 60f);
                for (int i = 1; i < rest.Length; i++)
                    Assert.AreEqual(tree.LengthOf(i), Vector3.Distance(tree.points[tree.parent[i]], tree.points[i]), 1e-3f);
            }
            for (int i = 0; i < rest.Length; i++) Assert.Less(Vector3.Distance(tree.points[i], turned[i]), 0.02f);
        }

        [Test]
        public void PinnedRoot_StaysOnTheBody_WhileTheRestLags()
        {
            var rest = BirdWing.Layout(-1, 2.45f, 0.2f, -0.95f, -0.5f);
            var tree = new SpringTree(rest, BirdWing.Parents) { pinned = new bool[rest.Length] };
            for (int i = 0; i < rest.Length; i++) tree.pinned[i] = BirdWing.IsPinned(i);
            // 몸이 위로 홱 움직인다
            var moved = new Vector3[rest.Length];
            for (int i = 0; i < rest.Length; i++) moved[i] = rest[i] + Vector3.up * 0.5f;
            tree.Step(moved, 1f / 60f);
            Assert.Less(Vector3.Distance(tree.points[BirdWing.RootBack], moved[BirdWing.RootBack]), 1e-5f, "날개 뿌리는 몸에 딱 붙어 따라감");
            Assert.Greater(Vector3.Distance(tree.points[BirdWing.Tip], moved[BirdWing.Tip]), 0.05f, "날개 끝은 늦게 따라옴");
            Assert.AreEqual(0f, rest[BirdWing.RootBack].x, 1e-6f, "뿌리 뼈는 몸에 붙는 선 위 (바깥으로 나가지 않음)");
        }

        [Test]
        public void Flap_BendsTheTipsAgainstTheStroke()
        {
            Assert.Less(BirdWing.FlapBend(700f, 700f, 30f), 0f, "올릴 때 끝은 아래로 처짐");
            Assert.Greater(BirdWing.FlapBend(-700f, 700f, 30f), 0f, "내려칠 때 끝은 위로 처짐");
            Assert.AreEqual(30f, BirdWing.FlapBend(-5000f, 700f, 30f), 1e-4f, "가장 크게 휘어도 정한 각도까지");
            Assert.AreEqual(0f, BirdWing.FlapBend(0f, 700f, 30f), 1e-6f, "가만히 있으면 곧게");
            Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, BirdWing.FlapPose(BirdWing.RootBack, -1, 30f, 30f, 30f, 0f)), 1e-4f,
                "몸에 붙은 뿌리는 그대로");
            // 손목에서 꺾여 내려칠 때는 역ㅅ자(V), 올릴 때는 ㅅ자(Λ)
            foreach (int side in new[] { -1, 1 })
            {
                float Up(int i, float bend) => (BirdWing.FlapPose(i, side, bend, bend, bend, 0f) * (Vector3.right * side)).y;
                Assert.Less(Up(BirdWing.Elbow, 30f), 0f, "내려칠 때 위팔은 앞서 아래로");
                Assert.Greater(Up(BirdWing.LeadMid, 30f), 0f, "내려칠 때 손은 늦게 따라와 위로");
                Assert.AreEqual(Up(BirdWing.LeadMid, 30f), Up(BirdWing.Tip, 30f), 1e-4f, "손은 한 덩어리로 꺾인다");
                Assert.Greater(Up(BirdWing.Elbow, -30f), 0f, "올릴 때 위팔은 앞서 위로");
                Assert.Less(Up(BirdWing.LeadMid, -30f), 0f, "올릴 때 손은 아래로 처진다");
                Assert.AreEqual(Up(BirdWing.LeadMid, -30f), Up(BirdWing.Tip, -30f), 1e-4f);
            }
            // 올릴 때만 손목을 접는다
            Assert.Greater(BirdWing.UpstrokeFlex(700f, 700f, 0.3f), 0.29f);
            Assert.AreEqual(0f, BirdWing.UpstrokeFlex(-700f, 700f, 0.3f));
        }

        [Test]
        public void Flap_UpstrokeFoldsTheJoints_AndNarrowsTheWing()
        {
            foreach (int side in new[] { -1, 1 })
            {
                var rest = BirdWing.Layout(side, 2f, 0.5f, -0.5f, -0.3f);
                Vector3 Posed(float flex)
                {
                    // 마디마다 받은 회전으로 뿌리에서 끝까지 이어 붙인다
                    var p = new Vector3[rest.Length];
                    p[0] = rest[0];
                    for (int i = 1; i < rest.Length; i++)
                        p[i] = p[BirdWing.Parents[i]] + BirdWing.FlapPose(i, side, 0f, 0f, 0f, flex) * (rest[i] - rest[BirdWing.Parents[i]]);
                    return p[BirdWing.Tip];
                }
                Vector3 open = Posed(0f), folded = Posed(0.42f);
                Assert.AreEqual(rest[BirdWing.Tip].x, open.x, 1e-4f, "펴면 원래 자리");
                Assert.Less(Mathf.Abs(folded.x), Mathf.Abs(open.x) - 0.1f, "올릴 때 날개 폭이 줄어든다");
                Assert.Less(folded.z, open.z, "손은 뒤로 접힌다");
                // 아래팔은 위팔보다 앞으로 (Z자)
                var elbowDir = BirdWing.FlapPose(BirdWing.Elbow, side, 0f, 0f, 0f, 1f) * Vector3.right * side;
                var forearmDir = BirdWing.FlapPose(BirdWing.Wrist, side, 0f, 0f, 0f, 1f) * Vector3.right * side;
                Assert.Greater(forearmDir.z, elbowDir.z, "아래팔은 앞으로 꺾인다");
            }
        }

        [Test]
        public void Flap_HandDigitsMoveTogether_SoTheFanNeverCloses()
        {
            // R-328: 손목 너머 깃대가 따로 접히면 부채가 오므라들어 막이 겹쳐 구겨진다
            int[] hand = { BirdWing.LeadMid, BirdWing.Tip, BirdWing.OuterMid, BirdWing.OuterEnd, BirdWing.InnerMid, BirdWing.InnerEnd };
            foreach (int side in new[] { -1, 1 })
            foreach (float flex in new[] { 0f, 0.42f })
            foreach (float bend in new[] { -45f, 0f, 45f })
            {
                var lead = BirdWing.FlapPose(BirdWing.LeadMid, side, bend, bend, bend, flex);
                foreach (int i in hand)
                    Assert.AreEqual(0f, Quaternion.Angle(lead, BirdWing.FlapPose(i, side, bend, bend, bend, flex)), 1e-3f, $"깃대 {i}");
            }
            // 손목 꺾임은 26°까지만
            var a = BirdWing.FlapPose(BirdWing.LeadMid, 1, 0f, 26f, 0f, 0f);
            var b = BirdWing.FlapPose(BirdWing.LeadMid, 1, 0f, 80f, 0f, 0f);
            Assert.AreEqual(0f, Quaternion.Angle(a, b), 1e-3f);
        }

        [Test]
        public void Tree_RejectsParentsAfterChildren()
        {
            Assert.Throws<System.ArgumentException>(() => new SpringTree(new Vector3[3], new[] { -1, 2, 0 }));
        }

        [Test]
        public void BirdWing_WristIsTheFrontPeak_AndBranchesFanBack()
        {
            var p = BirdWing.Layout(-1, 2.45f, 0.2f, -0.95f, -0.5f);
            Assert.AreEqual(BirdWing.PointCount, BirdWing.Parents.Length);
            float wristZ = p[BirdWing.Wrist].z;
            foreach (var v in p) Assert.LessOrEqual(v.z, wristZ + 1e-5f, "손목이 가장 앞");
            Assert.AreEqual(-2.45f, p[BirdWing.Tip].x, 1e-4f, "첫째 깃이 날개 끝까지");
            // 손목에서 세 갈래
            int branches = 0;
            foreach (int parent in BirdWing.Parents) if (parent == BirdWing.Wrist) branches++;
            Assert.AreEqual(3, branches);
            // 왼날개는 모두 바깥(-x) 쪽, 오른날개는 거울
            var r = BirdWing.Layout(1, 2.45f, 0.2f, -0.95f, -0.5f);
            for (int i = 0; i < p.Length; i++)
            {
                Assert.LessOrEqual(p[i].x, 1e-5f);
                Assert.AreEqual(-p[i].x, r[i].x, 1e-5f);
            }
            // 접으면 위팔은 뒤로, 아래팔은 앞으로 (Z자), 깃은 모두 뒤로
            Vector3 Fold(int i)
            {
                BirdWing.DefaultFold(i, out var d, out _);
                return d.normalized;
            }
            Assert.Less(Fold(BirdWing.Elbow).z, 0f);
            Assert.Greater(Fold(BirdWing.Wrist).z, 0f);
            foreach (int i in new[] { BirdWing.LeadMid, BirdWing.Tip, BirdWing.OuterMid, BirdWing.OuterEnd, BirdWing.InnerMid, BirdWing.InnerEnd,
                         BirdWing.ElbowMid, BirdWing.ElbowEnd })
                Assert.Less(Fold(i).z, -0.9f, "깃대는 모두 뒤로 눕는다");
            // 비둘기처럼 판판하게: 손목 너머 세 갈래가 위아래로 크게 벌어지지 않는다 (막이 아래로 늘어지지 않게)
            foreach (int i in new[] { BirdWing.LeadMid, BirdWing.OuterMid, BirdWing.InnerMid })
                Assert.Less(Mathf.Abs(Fold(i).y), 0.2f);
            Assert.AreEqual(Fold(BirdWing.Tip).x, -BirdWing.Mirror(Fold(BirdWing.Tip), 1).x, 1e-6f, "오른날개는 좌우 거울");
        }

        [Test]
        public void Nearest_FollowsTheClosestBone_AndBlendsBetweenTwo()
        {
            var from = new[] { new Vector2(0, 0), new Vector2(0, 0) };
            var to = new[] { new Vector2(1, 0), new Vector2(0, -1) };
            var onFirst = SoftSkin.Nearest(new Vector2(0.8f, 0f), from, to, 0.05f);
            Assert.AreEqual(0, onFirst.boneIndex0);
            Assert.Greater(onFirst.weight0, 0.9f);
            var between = SoftSkin.Nearest(new Vector2(0.5f, -0.5f), from, to, 0.05f);
            Assert.AreEqual(0.5f, between.weight0, 0.01f, "두 깃대 한가운데는 반반");
            Assert.AreEqual(1f, between.weight0 + between.weight1 + between.weight2 + between.weight3, 1e-4f);
        }
    
        [Test]
        public void FlapMix_ZeroFreezesAJoint_OneMatchesTheDefault()
        {
            foreach (int side in new[] { -1, 1 })
            {
                for (int i = 1; i < BirdWing.PointCount; i++)
                {
                    var plain = BirdWing.FlapPose(i, side, 20f, 25f, 30f, 0.4f, 5f);
                    var one = BirdWing.FlapPose(i, side, 20f, 25f, 30f, 0.4f, 5f, BirdWing.FlapMix.One);
                    Assert.AreEqual(0f, Quaternion.Angle(plain, one), 1e-3f, $"참여 1은 기본과 같음 (점 {i})");
                }
                var still = new BirdWing.FlapMix(0f, 0f, 0f, 0f);
                Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, BirdWing.FlapPose(BirdWing.Elbow, side, 20f, 25f, 30f, 0.4f, 0f, still)), 1e-3f,
                    "위팔 참여 0이면 위팔은 날갯짓에 꺾이지 않는다");
                Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, BirdWing.FlapPose(BirdWing.Tip, side, 20f, 25f, 30f, 0.4f, 0f, still)), 1e-3f,
                    "모두 0이면 날개 끝도 고정");
                // 손만 움직이면 아래팔(손목 점)은 그대로, 손 너머는 꺾인다
                var handOnly = new BirdWing.FlapMix(0f, 0f, 1f, 0f);
                Assert.AreEqual(0f, Quaternion.Angle(Quaternion.identity, BirdWing.FlapPose(BirdWing.Wrist, side, 20f, 25f, 30f, 0.4f, 0f, handOnly)), 1e-3f);
                Assert.Greater(Quaternion.Angle(Quaternion.identity, BirdWing.FlapPose(BirdWing.LeadMid, side, 20f, 25f, 30f, 0.4f, 0f, handOnly)), 5f);
            }
        }

        [Test]
        public void RootAnchor_RangeSetsWhereTheMembraneLetsGo()
        {
            Assert.AreEqual(1f, DragonSoftBody.RootAnchorWeight(-0.1f, 1f, 0.3f), 1e-4f, "어깨 안쪽은 몸에 붙음");
            Assert.AreEqual(0f, DragonSoftBody.RootAnchorWeight(0.3f, 1f, 0.3f), 1e-4f, "범위 끝부터는 날개 뼈만 따름");
            Assert.Greater(DragonSoftBody.RootAnchorWeight(0.15f, 1f, 0.4f), DragonSoftBody.RootAnchorWeight(0.15f, 1f, 0.2f), "범위가 넓을수록 더 붙어 있음");
        }
    }
}
