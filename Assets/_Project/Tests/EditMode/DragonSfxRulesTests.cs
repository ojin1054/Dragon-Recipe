using System.IO;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Skills;
using NUnit.Framework;

namespace DragonRecipe.Tests
{
    public class DragonSfxRulesTests
    {
        [Test]
        public void CruisingFlapUsesFirstTakeQuickFlapUsesSecond()
        {
            StringAssert.EndsWith("sfx_wing_leather_juvenile_01", DragonSfxRules.Flap(GrowthStage.Juvenile, FlapOutcome.Normal, false, 0f).clip);
            StringAssert.EndsWith("sfx_wing_leather_juvenile_01", DragonSfxRules.Flap(GrowthStage.Juvenile, FlapOutcome.Perfect, false, 0f).clip);
            StringAssert.EndsWith("sfx_wing_leather_juvenile_02", DragonSfxRules.Flap(GrowthStage.Juvenile, FlapOutcome.Normal, true, 0f).clip);
        }

        [Test]
        public void QuickFlapMeansFasterThanTheRhythm()
        {
            var p = new FlightParams { idealFlapInterval = 0.6f, perfectWindow = 0.2f };
            Assert.IsTrue(DragonSfxRules.IsQuickFlap(0.25f, p), "박자보다 빨리 연타");
            Assert.IsFalse(DragonSfxRules.IsQuickFlap(0.6f, p), "박자에 맞춤");
            Assert.IsFalse(DragonSfxRules.IsQuickFlap(2f, p), "느긋한 날갯짓");
            Assert.IsFalse(DragonSfxRules.IsQuickFlap(float.PositiveInfinity, p), "첫 날갯짓");
        }

        [Test]
        public void FailedFlapIsQuieterAndLowerThanNormal()
        {
            var normal = DragonSfxRules.Flap(GrowthStage.Adult, FlapOutcome.Normal, false, 0f);
            var failed = DragonSfxRules.Flap(GrowthStage.Adult, FlapOutcome.Failed, true, 0f);
            Assert.Less(failed.volume, normal.volume);
            Assert.Less(failed.pitch, normal.pitch);
        }

        [Test]
        public void LaunchSounds_AreThirtyPercent()
        {
            Assert.AreEqual(0.3f, DragonSfxRules.Launch(GrowthStage.Hatchling, LaunchGrade.Perfect, 0f).volume, 1e-4f);
            Assert.AreEqual(0.3f, DragonSfxRules.LaunchGust(GrowthStage.Adult, LaunchGrade.Perfect, 0f).volume, 1e-4f);
        }

        [Test]
        public void Footsteps_GallopInPairs()
        {
            // 짝의 첫 발이 크고 둘째 발은 작다, 앞발 짝(2·3)은 뒷발 짝(0·1)보다 가볍다
            float[] v = new float[4];
            for (int b = 0; b < 4; b++) v[b] = DragonSfxRules.Footstep(GrowthStage.Hatchling, 1f, b, 0f, b).volume;
            Assert.Greater(v[0], v[1]);
            Assert.Greater(v[2], v[3]);
            Assert.Greater(v[0], v[2]);
            Assert.AreEqual(v[0], DragonSfxRules.Footstep(GrowthStage.Hatchling, 1f, 0, 0f, 4).volume, 1e-4f, "네 발 뒤에는 다시 처음");
            Assert.Less(DragonSfxRules.PairGap(1f), DragonSfxRules.PairGap(0f), "빨리 달릴수록 짝지은 두 발이 붙는다");
            Assert.Less(DragonSfxRules.PairGap(0f), 0.1f);
        }

        [Test]
        public void LaunchGetsLouderWithBetterGrade()
        {
            float stumble = DragonSfxRules.Launch(GrowthStage.Hatchling, LaunchGrade.Stumble, 0f).volume;
            float weak = DragonSfxRules.Launch(GrowthStage.Hatchling, LaunchGrade.Weak, 0f).volume;
            float good = DragonSfxRules.Launch(GrowthStage.Hatchling, LaunchGrade.Good, 0f).volume;
            float perfect = DragonSfxRules.Launch(GrowthStage.Hatchling, LaunchGrade.Perfect, 0f).volume;
            Assert.Less(stumble, weak);
            Assert.Less(weak, good);
            Assert.Less(good, perfect);
        }

        [Test]
        public void PitchJitterStaysSmall()
        {
            float lo = DragonSfxRules.Flap(GrowthStage.Adult, FlapOutcome.Normal, false, -1f).pitch;
            float hi = DragonSfxRules.Flap(GrowthStage.Adult, FlapOutcome.Normal, false, 1f).pitch;
            Assert.AreEqual(1f - DragonSfxRules.PitchJitter, lo, 1e-5f);
            Assert.AreEqual(1f + DragonSfxRules.PitchJitter, hi, 1e-5f);
        }

        [Test]
        public void ChargedShotIsLouderAndLower()
        {
            var plain = DragonSfxRules.OrbShot(BoltElement.Fire, 0f, 0f);
            var full = DragonSfxRules.OrbShot(BoltElement.Fire, 1f, 0f);
            Assert.Greater(full.volume, plain.volume);
            Assert.Less(full.pitch, plain.pitch);
        }

        [Test]
        public void ChargeLoopGrowsLouderAndHigher()
        {
            var start = DragonSfxRules.ChargeLoop(0f);
            var full = DragonSfxRules.ChargeLoop(1f);
            Assert.Greater(full.volume, start.volume);
            Assert.Greater(full.pitch, start.pitch);
            Assert.AreEqual(full.volume, DragonSfxRules.ChargeLoop(5f).volume, 1e-5f, "1을 넘어도 그대로");
        }

        [Test]
        public void WindIsQuietWhenNearlyStill()
        {
            var (s, m, f) = DragonSfxRules.WindMix(1f);
            Assert.AreEqual(0f, s + m + f, 1e-5f);
        }

        [Test]
        public void WindMovesFromSlowToFastAsSpeedRises()
        {
            var glide = DragonSfxRules.WindMix(DragonSfxRules.WindSlowSpeed);
            Assert.Greater(glide.slow, 0f);
            Assert.AreEqual(0f, glide.fast, 1e-5f, "느리면 빠른 바람 없음");

            float midSpeed = (DragonSfxRules.WindSlowSpeed + DragonSfxRules.WindTopSpeed) * 0.5f;
            var cruise = DragonSfxRules.WindMix(midSpeed);
            Assert.Greater(cruise.mid, cruise.slow);
            Assert.Greater(cruise.mid, cruise.fast);

            var dive = DragonSfxRules.WindMix(DragonSfxRules.WindTopSpeed + 10f);
            Assert.Greater(dive.fast, 0f);
            Assert.AreEqual(0f, dive.slow, 1e-5f, "아주 빠르면 느린 바람 없음");
        }

        [Test]
        public void WindGetsLouderOverall()
        {
            float Sum((float slow, float mid, float fast) w) => w.slow + w.mid + w.fast;
            float prev = 0f;
            foreach (float sp in new[] { 8f, 20f, 35f, 50f, 70f })
            {
                float now = Sum(DragonSfxRules.WindMix(sp));
                Assert.GreaterOrEqual(now, prev - 1e-4f, $"{sp} m/s");
                prev = now;
            }
        }

        /// <summary>규칙이 고르는 모든 소리의 파일이 Resources에 있다</summary>
        [Test]
        public void Impacts_HarderHitsAreLouder_SmallDragonsSoundLighter()
        {
            // R-371: 땅에 세게 닿을수록 크다. 아주 살짝 스치면 소리 없음
            var soft = DragonSfxRules.GroundHit(GrowthStage.Adult, 0.2f, 0, 0f);
            var hard = DragonSfxRules.GroundHit(GrowthStage.Adult, 1f, 0, 0f);
            Assert.Greater(hard.volume, soft.volume);
            Assert.Less(hard.pitch, soft.pitch, "세게 박으면 더 묵직하게");
            Assert.IsTrue(DragonSfxRules.GroundHit(GrowthStage.Adult, 0.01f, 0, 0f).IsEmpty);
            // 새끼는 높고 가볍게, 성체는 낮게
            Assert.Greater(DragonSfxRules.Crash(GrowthStage.Hatchling, 0, 0f).pitch, DragonSfxRules.Crash(GrowthStage.Adult, 0, 0f).pitch);
            // 테이크 두 개를 번갈아
            Assert.AreNotEqual(DragonSfxRules.Crash(GrowthStage.Adult, 0, 0f).clip, DragonSfxRules.Crash(GrowthStage.Adult, 1, 0f).clip);
            Assert.AreEqual(DragonSfxRules.Crash(GrowthStage.Adult, 0, 0f).clip, DragonSfxRules.Crash(GrowthStage.Adult, 2, 0f).clip);
        }

        [Test]
        public void FirstPassDragonSounds_FollowTheGameState()
        {
            // R-374: 잘 뛸수록 이륙 돌풍이 크다
            Assert.Greater(DragonSfxRules.LaunchGust(GrowthStage.Adult, LaunchGrade.Perfect, 0f).volume,
                DragonSfxRules.LaunchGust(GrowthStage.Adult, LaunchGrade.Stumble, 0f).volume);
            // 연속 사냥일수록 낚아채기가 높아지되 끝없이 오르지 않는다
            Assert.Greater(DragonSfxRules.Grab(GrowthStage.Adult, 3, 0f).pitch, DragonSfxRules.Grab(GrowthStage.Adult, 1, 0f).pitch);
            Assert.AreEqual(DragonSfxRules.Grab(GrowthStage.Adult, 6, 0f).pitch, DragonSfxRules.Grab(GrowthStage.Adult, 20, 0f).pitch, 1e-5f);
            // 쓰다듬을수록 그르릉이 커진다. 쉬는 숨은 뺐다 (R-381)
            var calm = DragonSfxRules.NestBreath(0f);
            var petted = DragonSfxRules.NestBreath(1f);
            Assert.AreEqual(0f, calm.rest, 1e-5f);
            Assert.AreEqual(0f, petted.rest, 1e-5f);
            Assert.Greater(petted.purr, calm.purr);
            Assert.AreEqual(0f, calm.purr, 1e-5f);
        }

        [Test]
        public void EveryCueHasAClipFile()
        {
            string resources = FindResources();
            foreach (GrowthStage st in System.Enum.GetValues(typeof(GrowthStage)))
            {
                foreach (FlapOutcome o in System.Enum.GetValues(typeof(FlapOutcome)))
                    { AssertClip(resources, DragonSfxRules.Flap(st, o, false, 0f)); AssertClip(resources, DragonSfxRules.Flap(st, o, true, 0f)); }
                foreach (LaunchGrade g in System.Enum.GetValues(typeof(LaunchGrade)))
                    AssertClip(resources, DragonSfxRules.Launch(st, g, 0f));
                AssertClip(resources, DragonSfxRules.HoverBeat(st, 0f));
                foreach (LaunchGrade g in System.Enum.GetValues(typeof(LaunchGrade)))
                    AssertClip(resources, DragonSfxRules.LaunchGust(st, g, 0f));
                AssertClip(resources, DragonSfxRules.SecondWindGust(st, 0f));
                AssertClip(resources, DragonSfxRules.Crouch(st, 0f));
                AssertClip(resources, DragonSfxRules.Grab(st, 1, 0f));
                AssertClip(resources, DragonSfxRules.GrabRefused(st, 0f));
                for (int take = 0; take < 2; take++)
                {
                    AssertClip(resources, DragonSfxRules.Chomp(st, take, 0f));
                    AssertClip(resources, DragonSfxRules.Footstep(st, 1f, take, 0f));
                    AssertClip(resources, DragonSfxRules.Crash(st, take, 0f));
                    AssertClip(resources, DragonSfxRules.GroundHit(st, 1f, take, 0f));
                }
            }
            foreach (BoltElement e in System.Enum.GetValues(typeof(BoltElement)))
            {
                AssertClip(resources, DragonSfxRules.OrbShot(e, 0f, 0f));
                AssertClip(resources, DragonSfxRules.OrbImpact(e, 0f));
            }
            AssertClip(resources, DragonSfxRules.ChargeStart);
            AssertClip(resources, DragonSfxRules.ChargeLoop(0.5f));
            AssertClip(resources, DragonSfxRules.ChargeFull);
            AssertClip(resources, DragonSfxRules.BreathStart);
            foreach (var clip in new[] { DragonSfxRules.BreathLoopClip, DragonSfxRules.BreathHitClip,
                         DragonSfxRules.RestBreathClip, DragonSfxRules.PurrClip,
                         DragonSfxRules.WindSlowClip, DragonSfxRules.WindMidClip, DragonSfxRules.WindFastClip })
                AssertClip(resources, new SfxCue(clip));
        }

        [Test]
        public void GroundImpact_UsesDamageWhenAngleIsShallow()
        {
            // 얕게 닿아도 크게 다치면 센 충격 (R-384)
            Assert.AreEqual(1f, DragonSfxRules.GroundImpact(0.1f, 30f, 100f), 1e-4f);
            Assert.AreEqual(0.5f, DragonSfxRules.GroundImpact(0.1f, 10f, 100f), 1e-4f);
            Assert.AreEqual(0.8f, DragonSfxRules.GroundImpact(0.8f, 2f, 100f), 1e-4f, "각도가 더 세면 각도");
            Assert.AreEqual(0.3f, DragonSfxRules.GroundImpact(0.3f, 5f, 0f), 1e-4f, "체력 정보 없으면 각도만");
        }

        [Test]
        public void GroundSlam_OnlyOnHardHits_LouderWhenHarder()
        {
            Assert.IsTrue(DragonSfxRules.GroundSlam(GrowthStage.Adult, 0.4f, 0, 0f).IsEmpty);
            var mid = DragonSfxRules.GroundSlam(GrowthStage.Adult, 0.5f, 0, 0f);
            var top = DragonSfxRules.GroundSlam(GrowthStage.Adult, 1f, 0, 0f);
            Assert.IsFalse(mid.IsEmpty);
            Assert.Greater(top.volume, mid.volume);
            Assert.AreEqual(1f, top.volume, 1e-4f);
        }

        [Test]
        public void WindDuck_DipsThenRecovers()
        {
            Assert.AreEqual(1f, DragonSfxRules.WindDuck(float.PositiveInfinity), 1e-4f);
            Assert.AreEqual(DragonSfxRules.WindDuckLevel, DragonSfxRules.WindDuck(0.1f), 1e-4f);
            float half = DragonSfxRules.WindDuck(DragonSfxRules.WindDuckHold + DragonSfxRules.WindDuckRelease * 0.5f);
            Assert.Greater(half, DragonSfxRules.WindDuckLevel);
            Assert.Less(half, 1f);
            Assert.AreEqual(1f, DragonSfxRules.WindDuck(5f), 1e-4f);
        }

        [Test]
        public void Loudness_TrimsLoudFilesOnly()
        {
            Assert.AreEqual(1f, SfxLoudness.Trim(DragonSfxRules.Folder + "sfx_body_thud_02"), 1e-4f, "작은 파일은 그대로");
            Assert.AreEqual(1f, SfxLoudness.Trim("Audio/Dragon/없는파일"), 1e-4f);
            float wind = SfxLoudness.Trim(DragonSfxRules.WindFastClip);
            Assert.Less(wind, 1f);
            Assert.AreEqual(SfxLoudness.Target, -7.6f + 20f * (float)System.Math.Log10(wind), 1e-3f, "맞춘 뒤 크기 = 목표");
        }

        [Test]
        public void Loudness_EveryDragonFileIsMeasured()
        {
            string dir = Path.Combine(FindResources(), "Audio", "Dragon");
            foreach (var f in Directory.GetFiles(dir))
            {
                string ext = Path.GetExtension(f);
                if (ext != ".wav" && ext != ".mp3") continue;
                string name = Path.GetFileNameWithoutExtension(f);
                Assert.IsTrue(SfxLoudness.Measured.ContainsKey(name), "크기를 재지 않은 파일: " + name);
            }
        }

        [Test]
        public void Mix_AssetListsEveryMeasuredClip()
        {
            // 크기 조절판(R-385)에 모든 드래곤 소리가 슬라이더로 있어야 한다
            string text = File.ReadAllText(Path.Combine(FindResources(), "Audio", "SfxMix.asset"));
            foreach (var name in SfxLoudness.Measured.Keys)
                StringAssert.Contains("clip: " + name + "\n", text.Replace("\r\n", "\n"), "조절판에 없는 소리: " + name);
            Assert.AreEqual("sfx_crash_break_01", SfxMix.ClipName(DragonSfxRules.Folder + "sfx_crash_break_01"));
        }

        [Test]
        public void Music_EverySceneHasATrackFile()
        {
            // 배경음악 (R-387, R-391): 둥지에만 곡이 있고, 비행·전투는 음악 없음. 장면 파일 이름과 맞는다
            string res = FindResources();
            string scenes = Path.Combine(Path.GetDirectoryName(res), "Scenes");
            foreach (var scene in new[] { "Nest", "FlightPrototype", "WarBattle" })
                Assert.IsTrue(File.Exists(Path.Combine(scenes, scene + ".unity")), "장면 없음: " + scene);
            string nest = MusicRules.TrackFor("Nest");
            Assert.IsFalse(string.IsNullOrEmpty(nest));
            Assert.IsTrue(File.Exists(Path.Combine(res, nest + ".wav")), "곡 파일 없음: " + nest);
            Assert.AreEqual(MusicRules.Silence, MusicRules.TrackFor("FlightPrototype"), "비행은 음악 없음");
            Assert.AreEqual(MusicRules.Silence, MusicRules.TrackFor("WarBattle"), "전투는 음악 없음");
            Assert.IsNull(MusicRules.TrackFor("Unknown"), "모르는 장면은 지금 곡을 그대로");
            foreach (var track in MusicRules.AllTracks)
                Assert.IsTrue(File.Exists(Path.Combine(res, track + ".wav")), "곡 파일 없음: " + track);
        }

        [Test]
        public void Music_FadesInSlowlyFromSilence_CrossfadesQuicklyFromAnotherTrack()
        {
            // R-398: 조용하던 데서 들어오는 곡(비행 → 둥지, 게임 시작)은 천천히 커진다
            Assert.AreEqual(MusicRules.FadeInSeconds, MusicRules.FadeSeconds(0f));
            Assert.AreEqual(MusicRules.CrossfadeSeconds, MusicRules.FadeSeconds(0.4f));
            Assert.Greater(MusicRules.FadeInSeconds, MusicRules.CrossfadeSeconds);
        }

        [Test]
        public void Mix_AssetListsEveryMusicTrack()
        {
            string text = File.ReadAllText(Path.Combine(FindResources(), "Audio", "SfxMix.asset")).Replace("\r\n", "\n");
            StringAssert.Contains("music: ", text);
            foreach (var track in MusicRules.AllTracks)
                StringAssert.Contains("clip: " + SfxMix.ClipName(track) + "\n", text, "조절판에 없는 곡: " + track);
        }

        static void AssertClip(string resources, SfxCue cue)
        {
            string p = Path.Combine(resources, cue.clip);
            Assert.IsTrue(File.Exists(p + ".mp3") || File.Exists(p + ".wav"), "없는 효과음: " + cue.clip);
        }

        static string FindResources()
        {
            var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (; dir != null; dir = dir.Parent)
            {
                string p = Path.Combine(dir.FullName, "Assets", "_Project", "Resources");
                if (Directory.Exists(p)) return p;
            }
            Assert.Inconclusive("프로젝트 폴더를 찾지 못함");
            return null;
        }
    }
}
