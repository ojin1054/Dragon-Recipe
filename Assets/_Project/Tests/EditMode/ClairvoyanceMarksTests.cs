using DragonRecipe.UI;
using NUnit.Framework;
using UnityEngine;

namespace DragonRecipe.Tests
{
    public class ClairvoyanceMarksTests
    {
        static readonly Vector2 Screen = new Vector2(1920f, 1080f);
        const float Margin = 70f;

        [Test]
        public void OnScreen_StaysWhereItIs()
        {
            var p = ClairvoyanceMarks.EdgePlace(new Vector3(500f, 300f, 40f), Screen, Margin, out bool on, out _);
            Assert.IsTrue(on);
            Assert.AreEqual(500f, p.x, 0.01f);
            Assert.AreEqual(300f, p.y, 0.01f);
        }

        [Test]
        public void OffToTheRight_SticksToRightEdge_PointingRight()
        {
            var p = ClairvoyanceMarks.EdgePlace(new Vector3(5000f, 540f, 40f), Screen, Margin, out bool on, out float angle);
            Assert.IsFalse(on);
            Assert.AreEqual(1920f - Margin, p.x, 0.01f);
            Assert.AreEqual(540f, p.y, 0.01f);
            Assert.AreEqual(0f, angle, 0.01f);
        }

        [Test]
        public void Behind_IsMirrored_AndKeptInsideMargin()
        {
            // 카메라 뒤 왼쪽 위에 맺힌 점 = 실제로는 오른쪽 아래 뒤
            var p = ClairvoyanceMarks.EdgePlace(new Vector3(800f, 700f, -30f), Screen, Margin, out bool on, out float angle);
            Assert.IsFalse(on);
            Assert.Greater(p.x, 960f);
            Assert.Less(p.y, 540f);
            Assert.GreaterOrEqual(p.x, Margin - 0.01f);
            Assert.LessOrEqual(p.x, 1920f - Margin + 0.01f);
            Assert.GreaterOrEqual(p.y, Margin - 0.01f);
            Assert.LessOrEqual(p.y, 1080f - Margin + 0.01f);
            Assert.Less(angle, 0f);

            // 바로 등 뒤: 아래쪽 가장자리
            p = ClairvoyanceMarks.EdgePlace(new Vector3(960f, 540f, -10f), Screen, Margin, out on, out angle);
            Assert.IsFalse(on);
            Assert.AreEqual(Margin, p.y, 0.01f);
            Assert.AreEqual(-90f, angle, 0.01f);
        }

        [Test]
        public void Beam_FadesAtBothEnds()
        {
            Assert.AreEqual(0f, ClairvoyanceMarks.BeamAlpha(0f), 1e-4f, "아래 끝은 투명");
            Assert.AreEqual(0f, ClairvoyanceMarks.BeamAlpha(1f), 1e-4f, "하늘 쪽 끝도 투명");
            Assert.AreEqual(1f, ClairvoyanceMarks.BeamAlpha(0.5f), 1e-4f, "가운데는 진하다");
            Assert.Greater(ClairvoyanceMarks.BeamAlpha(0.15f), 0.1f);
            Assert.Less(ClairvoyanceMarks.BeamAlpha(0.15f), 0.9f, "끝으로 갈수록 서서히 흐려진다");
        }

        [Test]
        public void Fade_TurnsOffWhenClose()
        {
            Assert.AreEqual(0f, ClairvoyanceMarks.FadeFor(10f, 25f, 45f), 1e-4f, "가까이 가면 꺼진다");
            Assert.AreEqual(1f, ClairvoyanceMarks.FadeFor(120f, 25f, 45f), 1e-4f);
            Assert.AreEqual(0.5f, ClairvoyanceMarks.FadeFor(35f, 25f, 45f), 1e-4f);
        }
    }
}
