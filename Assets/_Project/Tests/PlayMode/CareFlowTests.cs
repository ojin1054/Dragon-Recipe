using System;
using System.Collections;
using System.IO;
using DragonRecipe.Care;
using DragonRecipe.Core;
using DragonRecipe.Flight;
using DragonRecipe.Food;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DragonRecipe.Tests
{
    /// <summary>둥지 ↔ 비행 씬과 허기·성장 상태가 실제로 연결되는지 확인.</summary>
    public class CareFlowTests
    {
        string _savePath;

        [SetUp]
        public void SetUp()
        {
            _savePath = Path.Combine(Path.GetTempPath(), $"dragon_care_{Guid.NewGuid():N}.json");
            SaveSystem.PathOverride = _savePath;
            DragonCare.UnloadForTests();
        }

        [TearDown]
        public void TearDown()
        {
            DragonCare.UnloadForTests();
            SaveSystem.PathOverride = null;
            if (File.Exists(_savePath)) File.Delete(_savePath);
            GamePause.Set(false);
        }

        [UnityTest]
        public IEnumerator RestingAdultTailReachesTheFrontPaw()
        {
            yield return SceneManager.LoadSceneAsync("Nest");
            yield return null;
            var look = UnityEngine.Object.FindFirstObjectByType<DragonLook>();
            var state = DragonCare.State;
            state.stage = GrowthStage.Adult;
            foreach (DragonForm form in Enum.GetValues(typeof(DragonForm)))
            {
                if (form == DragonForm.None) continue;
                state.form = form;
                look.Refresh(state, DragonCare.Config.care);
                yield return new WaitForSeconds(1.6f);
                var model = look.model;
                var bones = model.GetComponent<DragonSoftBody>().BonesOf("TailPivot");
                var tipBone = bones[bones.Length - 1];
                // Bone origins mark the beginning of each equally spaced segment.
                float segment = Vector3.Distance(tipBone.position, bones[bones.Length - 2].position);
                var tip = model.InverseTransformPoint(tipBone.position - tipBone.forward * segment);
                var hip = model.Find("TailPivot").localPosition;
                var paw = model.Find("ClawR").localPosition;
                Assert.Greater(tip.z, Mathf.Lerp(hip.z, paw.z, .78f), form + " tail reach");
                Assert.Less(tip.y, paw.y, form + " tail height");
                Assert.Less(Mathf.Abs(tip.x - paw.x), .55f, form + " paw clearance");
            }
        }

        [UnityTest]
        public IEnumerator AdultNeckStaysOnChestWhenHeadTurns()
        {
            yield return SceneManager.LoadSceneAsync("Nest");
            yield return null;
            var look = UnityEngine.Object.FindFirstObjectByType<DragonLook>();
            var state = DragonCare.State;
            state.stage = GrowthStage.Adult;
            foreach (DragonForm form in Enum.GetValues(typeof(DragonForm)))
            {
                if (form == DragonForm.None) continue;
                state.form = form;
                look.Refresh(state, DragonCare.Config.care);
                var pivot = look.model.Find("HeadPivot");
                var head = pivot.Find("Head");
                var prefab = Resources.Load<GameObject>("DragonForms/" + form);
                var restNeck = prefab.transform.Find("Neck");
                var restHead = prefab.transform.Find("Head");
                var restBody = prefab.transform.Find("Body");
                var restChest = restBody.Find("Body_cream").GetComponent<MeshFilter>().sharedMesh.vertices;
                var liveBody = look.model.Find("Body");
                pivot.localRotation = Quaternion.Euler(-35f, 40f, 7f);
                int chestMatches = 0, jawMatches = 0;
                foreach (var neck in look.GetComponentsInChildren<DragonNeckSkin>())
                {
                    neck.SendMessage("LateUpdate");
                    var filter = neck.GetComponent<MeshFilter>();
                    var renderer = neck.GetComponent<MeshRenderer>();
                    Assert.IsTrue(renderer.enabled && !renderer.forceRenderingOff, form.ToString());
                    var rest = restNeck.Find(neck.name.Replace("(Clone)", "")).GetComponent<MeshFilter>().sharedMesh.vertices;
                    var posed = filter.sharedMesh.vertices;
                    for (int i = 0; i < rest.Length; i++)
                    {
                        var inBody = restNeck.localPosition - restBody.localPosition + rest[i];
                        var inHead = restNeck.localPosition - restHead.localPosition + rest[i];
                        var world = neck.transform.TransformPoint(posed[i]);
                        if (Array.Exists(restChest, p => Vector3.Distance(inBody, p) < .0001f))
                        {
                            Assert.Less(Vector3.Distance(liveBody.TransformPoint(inBody), world), .001f, form + " chest");
                            chestMatches++;
                        }
                        // The terminal ring is buried in the head and moves rigidly with it.
                        if (inHead.magnitude < .28f && Vector3.Distance(head.TransformPoint(inHead), world) < .0001f)
                            jawMatches++;
                    }
                }
                Assert.Greater(chestMatches, 5, form + " chest rim");
                Assert.Greater(jawMatches, 5, form + " jaw overlap");
            }
        }

        [UnityTest]
        public IEnumerator AdultElementsSwapOnTheLiveNestAndFlightRig()
        {
            foreach (string scene in new[] { "Nest", "FlightPrototype" })
            {
                yield return SceneManager.LoadSceneAsync(scene);
                yield return null;
                var look = UnityEngine.Object.FindFirstObjectByType<DragonLook>();
                var state = DragonCare.State;
                state.stage = GrowthStage.Adult;
                Mesh previous = null;
                foreach (DragonForm form in Enum.GetValues(typeof(DragonForm)))
                {
                    if (form == DragonForm.None) continue;
                    state.form = form;
                    look.Refresh(state, DragonCare.Config.care);
                    var prefab = Resources.Load<GameObject>("DragonForms/" + form);
                    Assert.IsNotNull(prefab, form.ToString());
                    var body = prefab.transform.Find("Body/Body_skin").GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(1, VisibleMeshes(look, body), scene + " " + form);
                    if (previous) Assert.AreEqual(0, VisibleMeshes(look, previous));
                    var wing = prefab.transform.Find("WingR/Membrane/WingR_Membrane_wing").GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(1, VisibleMeshes(look.model.Find("WingR"), wing));
                    previous = body;
                    yield return null;
                }
                state.form = DragonForm.None;
                state.stage = GrowthStage.Hatchling;
                look.Refresh(state, DragonCare.Config.care);
                Assert.AreEqual(0, VisibleMeshes(look, previous));
            }
        }

        [UnityTest]
        public IEnumerator NestTrimFollowsStageInNurseryAndFlight()
        {
            foreach (var scene in new[] { "Nest", "FlightPrototype" })
            {
                yield return SceneManager.LoadSceneAsync(scene);
                yield return null;
                var beds = UnityEngine.Object.FindObjectsByType<DragonRecipe.Nests.NestBedGrowth>(FindObjectsSortMode.None);
                Assert.IsNotEmpty(beds, scene);
                foreach (var stage in new[] { GrowthStage.Hatchling, GrowthStage.Juvenile, GrowthStage.Adult, GrowthStage.Hatchling })
                {
                    DragonCare.State.stage = stage;
                    foreach (var bed in beds) bed.Snap();
                    yield return null;
                    yield return null;
                    foreach (var bed in beds)
                    {
                        var leaves = bed.transform.Find("NestLeafRim(Clone)");
                        var branches = bed.transform.Find("NestBranchCrown(Clone)");
                        Assert.AreEqual(stage >= GrowthStage.Juvenile, leaves && leaves.gameObject.activeSelf);
                        Assert.AreEqual(stage == GrowthStage.Adult, branches && branches.gameObject.activeSelf);
                    }
                }
            }
        }

        [UnityTest]
        public IEnumerator JuvenileSkin_FollowsStageInNestAndFlight()
        {
            yield return SceneManager.LoadSceneAsync("Nest");
            yield return null;
            var state = DragonCare.State;
            var look = UnityEngine.Object.FindFirstObjectByType<DragonLook>();
            var original = look.model.Find("Body/Body_skin").GetComponent<MeshRenderer>();
            var stage = DragonCare.Config.StageData(GrowthStage.Juvenile);
            Assert.IsNotNull(stage.skinModel);
            var skin = stage.skinModel.transform.Find("Body/Body_skin").GetComponent<MeshFilter>().sharedMesh;
            Assert.IsTrue(original.enabled);

            state.stage = GrowthStage.Juvenile;
            yield return new WaitForSecondsRealtime(look.refreshInterval + 0.1f);
            Assert.IsFalse(original.enabled);
            Assert.AreEqual(1, VisibleMeshes(look, skin));
            Assert.IsNotNull(look.model.Find("HeadPivot/Head"));
            state.stage = GrowthStage.Adult;
            yield return new WaitForSecondsRealtime(look.refreshInterval + 0.1f);
            Assert.IsTrue(original.enabled);
            Assert.AreEqual(0, VisibleMeshes(look, skin));

            state.stage = GrowthStage.Juvenile;
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            yield return null;
            look = UnityEngine.Object.FindFirstObjectByType<DragonLook>();
            yield return new WaitForSecondsRealtime(look.refreshInterval + 0.1f);
            Assert.AreEqual(1, VisibleMeshes(look, skin));
            var flight = look.GetComponent<DragonVisual>();
            var wing = stage.skinModel.transform.Find("WingL/Membrane/WingL_Membrane_wing");
            Assert.AreEqual(1, VisibleMeshes(flight.leftWing, wing.GetComponent<MeshFilter>().sharedMesh));
            var colors = new System.Collections.Generic.HashSet<Color>();
            var block = new MaterialPropertyBlock();
            var drakeBody = System.Array.Find(look.model.GetComponentsInChildren<MeshFilter>(),
                f => f.sharedMesh == skin).GetComponent<Renderer>();
            foreach (var element in FoodElements.Display)
            {
                state.traits.Clear();
                state.AddTrait(element, 100);
                look.Refresh(state, DragonCare.Config.care);
                drakeBody.GetPropertyBlock(block);
                Assert.IsTrue(colors.Add(block.GetColor("_BaseColor")), element.ToString());
            }
            var neck = look.model.GetComponentInChildren<DragonNeckSkin>();
            Assert.IsNotNull(neck);
            var throat = neck.GetComponent<MeshFilter>().mesh;
            var membrane = System.Array.Find(flight.leftWing.GetComponentsInChildren<SkinnedMeshRenderer>(),
                r => r.enabled && r.sharedMesh.name.Contains("Membrane_wing"));
            Assert.IsNotNull(membrane);
            Assert.AreEqual("DrakeFold", membrane.sharedMesh.GetBlendShapeName(0));
            Assert.Greater(membrane.GetBlendShapeWeight(0), 99f);
            var foldedWing = new Mesh();
            membrane.BakeMesh(foldedWing);
            bool coversShoulders = false, coversRump = false;
            foreach (var vertex in foldedWing.vertices)
            {
                var point = flight.body.InverseTransformPoint(membrane.transform.TransformPoint(vertex));
                Assert.Less(point.x, .16f, "Folded left membrane extends beyond the central overlap");
                if (Mathf.Abs(point.x) < .14f && point.y > .55f)
                {
                    coversShoulders |= point.z > -.20f && point.z < .36f;
                    coversRump |= point.z < -.40f && point.z > -1.15f;
                }
            }
            UnityEngine.Object.Destroy(foldedWing);
            Assert.IsTrue(coversShoulders && coversRump, "Resting membrane must cover the back from shoulder to rump");
            var restThroat = throat.vertices;
            flight.controller.Launch();
            flight.controller.enabled = false;
            flight.controller.Model.Bank = 0f;
            yield return new WaitForSeconds(1.8f);
            Assert.Less(membrane.GetBlendShapeWeight(0), 1f);
            Assert.Greater(Quaternion.Angle(Quaternion.identity, flight.leftWing.localRotation), 12f,
                "Drake fans its wings back for open glide");
            var soft = flight.body.GetComponent<DragonSoftBody>();
            var leftArm = soft.BonesOf("WingL")[BirdWing.Elbow];
            var rightArm = soft.BonesOf("WingR")[BirdWing.Elbow];
            float level = leftArm.localPosition.y - rightArm.localPosition.y;
            flight.controller.Model.Bank = flight.controller.Model.Params.maxBank;
            yield return new WaitForSeconds(.18f);
            Assert.Greater(leftArm.localPosition.y - rightArm.localPosition.y, level + .005f);
            Assert.Greater(System.Array.FindAll(throat.vertices, v => !System.Array.Exists(restThroat,
                r => (v-r).sqrMagnitude < .000001f)).Length, 0, "Throat flexes in flight");
            state.stage = GrowthStage.Hatchling;
            yield return new WaitForSecondsRealtime(look.refreshInterval + 0.1f);
            Assert.AreEqual(0, VisibleMeshes(look, skin));
            Assert.IsTrue(look.model.Find("Body/Body_skin").GetComponent<MeshRenderer>().enabled);
        }

        static int VisibleMeshes(Component root, Mesh mesh)
        {
            int count = 0;
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
                if (filter.sharedMesh == mesh && filter.GetComponent<MeshRenderer>().enabled) count++;
            return count;
        }

        [UnityTest]
        public IEnumerator NestScene_LoadsState_AndShowsUI()
        {
            yield return SceneManager.LoadSceneAsync("Nest");
            yield return null;

            Assert.IsTrue(DragonCare.IsLoaded, "둥지에서 드래곤 상태를 못 불러옴");
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<DragonRecipe.UI.NestUI>());
            Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<NestDragonView>());
            Assert.AreEqual(DragonCare.Config.care.startingHunger, DragonCare.State.hunger, 0.1f);
            Assert.IsTrue(File.Exists(_savePath), "처음 불러올 때 저장 파일이 만들어져야 함");

            var ui = UnityEngine.Object.FindFirstObjectByType<DragonRecipe.UI.NestUI>();
            Assert.IsNotNull(ui.icons, "아이콘 세트가 연결되지 않음");
            Assert.IsNotNull(ui.icons.faceHappy, "아이콘 스프라이트가 비어 있음");

            // 배가 차 있으면 말풍선이 없다 (상태 패널에도 기분 칸이 없다)
            yield return null;
            yield return null;
            var bubble = DragonRecipe.UI.NestMoodBubble.Instance;
            Assert.IsNotNull(bubble, "말풍선이 붙지 않음");
            Assert.IsFalse(bubble.IsShown, "배고프지 않은데 말풍선이 뜸");
            Assert.IsFalse(ui.statusIcons.gameObject.activeSelf, "상태 패널에 기분 칸이 남아 있음");
            Assert.IsTrue(ui.statsIcons.gameObject.activeSelf, "능력치 줄이 사라짐");

            // 배고프면: 드래곤 머리 위 말풍선에 먹이 아이콘 하나만
            DragonCare.State.hunger = 1f;
            yield return null;
            yield return null;
            Assert.AreEqual(DragonRecipe.UI.CareIcons.Mood.Hungry, bubble.ShownMood);
            Assert.IsTrue(bubble.IsShown, "배고픈데 말풍선이 안 뜸");
            var shown = bubble.Flow.GetComponentsInChildren<UnityEngine.UI.Image>();
            Assert.AreEqual(1, shown.Length, "말풍선에는 아이콘 하나만");
            Assert.AreEqual(ui.icons.meat, shown[0].sprite, "말풍선에 먹이 아이콘이 없음");

            var dragon = UnityEngine.Object.FindFirstObjectByType<NestDragonView>();
            Vector3 dragonScreen = Camera.main.WorldToScreenPoint(dragon.transform.position);
            Vector3 bubbleScreen = RectTransformUtility.WorldToScreenPoint(null, bubble.Bubble.position);
            Assert.Greater(bubbleScreen.y, dragonScreen.y, "말풍선이 드래곤 위에 있지 않음");
            Assert.Less(Mathf.Abs(bubbleScreen.x - dragonScreen.x), Screen.width * 0.25f, "말풍선이 드래곤에서 너무 멀리 있음");

            // 굶주려도 먹이 아이콘 하나
            DragonCare.State.hunger = 0f;
            yield return null;
            yield return null;
            Assert.AreEqual(DragonRecipe.UI.CareIcons.Mood.Starving, bubble.ShownMood);
            Assert.AreEqual(1, bubble.Flow.GetComponentsInChildren<UnityEngine.UI.Image>().Length);

            // 다치면: 말풍선이 아니라 드래곤 몸에 상처가 붙는다
            var wounds = dragon.GetComponent<DragonWounds>();
            Assert.IsNotNull(wounds, "드래곤에 상처 표시가 붙지 않음");
            Assert.IsFalse(wounds.IsShown, "다치지 않았는데 상처가 보임");
            DragonCare.State.injured = true;
            yield return null;
            yield return null;
            Assert.IsTrue(wounds.IsShown, "다쳤는데 상처가 안 보임");
            Assert.Greater(wounds.PartCount, 0, "부상 표시가 생성되지 않음");
            // 다치면 말풍선에 물약 아이콘도 붙는다 (먹이 다음)
            var both = bubble.Flow.GetComponentsInChildren<UnityEngine.UI.Image>();
            Assert.AreEqual(2, both.Length, "배고프고 다치면 아이콘 두 개");
            Assert.AreEqual(ui.icons.potion ? ui.icons.potion : ui.icons.bandage, both[1].sprite, "다쳤는데 물약 아이콘이 없음");
            CollectionAssert.AreEqual(new[] { DragonRecipe.UI.CareNeed.Food, DragonRecipe.UI.CareNeed.Potion }, bubble.Needs);

            // 말풍선 아이콘을 누르면 그 목록이 펼쳐진다: 물약 → 물약 칸 (없으면 빈 칸 표시)
            bubble.Toggle(DragonRecipe.UI.CareNeed.Potion);
            yield return null;
            Assert.IsTrue(bubble.Picker.IsOpen, "물약 목록이 안 열림");
            Assert.AreEqual(DragonRecipe.UI.CareNeed.Potion, bubble.Picker.Need);
            DragonCare.State.farm.potions = 2;
            yield return null;
            Assert.AreEqual(1, bubble.Picker.SlotCount, "물약 칸이 없음");
            // 칸 하나면 판도 칸 하나 폭 (예전엔 5칸 폭으로 넓게 나왔다), 4칸 이하면 끌 필요 없음
            var picker = bubble.Picker;
            Assert.Less(picker.Root.sizeDelta.x, picker.cell * 2f, "칸 하나인데 판이 넓음");
            Assert.IsFalse(picker.Scrolls, "칸 하나인데 좌우 스크롤이 켜짐");
            bubble.Toggle(DragonRecipe.UI.CareNeed.Food);
            yield return null;
            Assert.AreEqual(DragonRecipe.UI.CareNeed.Food, bubble.Picker.Need, "먹이 목록으로 바뀌지 않음");
            bubble.Toggle(DragonRecipe.UI.CareNeed.Food);
            Assert.IsFalse(bubble.Picker.IsOpen, "같은 아이콘을 다시 누르면 닫힘");

            DragonCare.State.injured = false;
            yield return null;
            Assert.IsFalse(wounds.IsShown, "나았는데 상처가 남아 있음");
        }

        [UnityTest]
        public IEnumerator ApricotDressings_FollowInjuryAndRecovery_InBothScenes()
        {
            foreach (var scene in new[] { "Nest", "FlightPrototype" })
            {
                yield return SceneManager.LoadSceneAsync(scene);
                yield return null;
                var wounds = UnityEngine.Object.FindFirstObjectByType<DragonWounds>();
                var model = wounds.model;
                var face = model.Find("HeadPivot") ?? model;
                var eye = face.Find("EyeR");
                var otherEye = face.Find("EyeL");
                for (int i = 0; i < 2; i++)
                {
                    DragonCare.State.injured = true;
                    yield return null;
                    yield return null;
                    var patch = face.Find("Head/Wound_Dressing/Head_cloth");
                    var tail = model.Find("TailPivot/Tail/Wound_Dressing/Tail_cloth");
                    Assert.IsTrue(patch.gameObject.activeInHierarchy);
                    Assert.IsTrue(tail.gameObject.activeInHierarchy);
                    Assert.AreSame(tail.GetComponent<Renderer>().sharedMaterial, patch.GetComponent<Renderer>().sharedMaterial);
                    Assert.IsFalse(eye.gameObject.activeSelf);
                    Assert.IsTrue(otherEye.gameObject.activeSelf);
                    Assert.AreEqual(4, wounds.PartCount);

                    DragonCare.State.injured = false;
                    yield return null;
                    yield return null;
                    Assert.IsTrue(eye.gameObject.activeSelf);
                    Assert.IsFalse(patch.gameObject.activeInHierarchy);
                    Assert.IsFalse(tail.gameObject.activeInHierarchy);
                }
            }
        }

        [UnityTest]
        public IEnumerator StarvingDragon_FliesWeaker()
        {
            var starving = new DragonState { hunger = 0f, lastTickUtc = DateTime.UtcNow.Ticks };
            SaveSystem.Save(starving);

            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            yield return null;

            var dragon = UnityEngine.Object.FindFirstObjectByType<DragonFlightController>();
            var stageDefault = CareStats.Base().stamina;
            Assert.Less(dragon.Model.Params.maxStamina, stageDefault, "굶주렸는데 스태미나가 그대로");
        }

        [UnityTest]
        public IEnumerator FlightResult_FeedsDragon_AndSaves()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            yield return null;

            float before = DragonCare.State.hunger;
            var food = ScriptableObject.CreateInstance<FoodData>();
            food.trait = FoodTrait.Water;
            var result = new FlightResult { reason = FlightEndReason.Crashed };
            result.caught.Add(new CaughtFood { food = food, satiety = 15f, eaten = true }); // 날면서 먹음

            GameEvents.RaiseFlightEnded(result);

            Assert.AreEqual(before + 15f, DragonCare.State.hunger, 0.5f);
            Assert.IsTrue(DragonCare.State.injured);
            Assert.AreEqual(1, DragonCare.State.totalFlights);
            Assert.IsTrue(SaveSystem.TryLoad(out var saved));
            Assert.AreEqual(15f, saved.GetTrait(FoodTrait.Water), 0.01f);
            UnityEngine.Object.Destroy(food);
        }

        [UnityTest]
        public IEnumerator CarriedFood_GoesToStorage_CrashDropsSome()
        {
            yield return SceneManager.LoadSceneAsync("FlightPrototype");
            yield return null;

            var food = DragonCare.Config.foods[0];
            float before = DragonCare.State.hunger;

            // 착지: 들고 온 2개는 창고로
            var landed = new FlightResult { reason = FlightEndReason.Landed };
            landed.caught.Add(new CaughtFood { food = food, satiety = 10f });
            landed.caught.Add(new CaughtFood { food = food, satiety = 10f, rare = true });
            GameEvents.RaiseFlightEnded(landed);
            Assert.AreEqual(before, DragonCare.State.hunger, 0.5f, "들고 온 먹이는 바로 먹지 않음");
            Assert.AreEqual(2, DragonCare.State.storage.Count);
            Assert.AreEqual(2, DragonCare.LastFlightReport.stored.Count);
            Assert.AreEqual(2, DragonCare.State.Codex(food.id).caught);
            Assert.AreEqual(1, DragonCare.State.Codex(food.id).rareCaught);

            // 추락: 떨어뜨린 건 잃고 나머지만 창고로
            var crashed = new FlightResult { reason = FlightEndReason.Crashed };
            crashed.caught.Add(new CaughtFood { food = food, satiety = 10f });
            crashed.caught.Add(new CaughtFood { food = food, satiety = 10f, dropped = true });
            GameEvents.RaiseFlightEnded(crashed);
            Assert.AreEqual(3, DragonCare.State.storage.Count);
            Assert.AreEqual(1, DragonCare.LastFlightReport.dropped.Count);
            Assert.IsTrue(DragonCare.State.injured);
        }

        [UnityTest]
        public IEnumerator Nest_Farm_PenToBasket_AndBoostCombine()
        {
            var now = DateTime.UtcNow;
            var s = new DragonState { hunger = 40f, lastTickUtc = now.Ticks };
            s.storage.Add(new StoredFood { id = "sheep", satiety = 12f, trait = FoodTrait.Earth });
            s.farm.animals.Add(new DragonRecipe.Farm.FarmAnimal { uid = "pen1", id = "boar", trait = FoodTrait.Earth, satiety = 10f });
            long ready = now.AddMinutes(20).Ticks;
            s.farm.jobs.Add(new DragonRecipe.Farm.CombineJob
            {
                recipeId = "meat_meat",
                inputA = new DragonRecipe.Farm.FarmAnimal { uid = "a", id = "boar", trait = FoodTrait.Earth },
                inputB = new DragonRecipe.Farm.FarmAnimal { uid = "b", id = "sheep", trait = FoodTrait.Earth },
                startUtcTicks = now.Ticks,
                readyUtcTicks = ready,
                success = true
            });
            SaveSystem.Save(s);

            yield return SceneManager.LoadSceneAsync("Nest");
            yield return null;
            yield return null;
            var farm = UnityEngine.Object.FindFirstObjectByType<DragonRecipe.UI.FarmPanel>();
            farm.Open();
            yield return null;
            yield return null;

            // 방출: 아무것도 안 고르면 꺼져 있고, 한 번 눌러서는 놓아주지 않는다 (두 번 눌러야)
            var release = farm.box.Find("CareTab/Release").GetComponent<UnityEngine.UI.Button>();
            Assert.IsFalse(release.interactable, "고른 것이 없는데 방출 버튼이 켜져 있음");
            farm.box.Find("CareTab/Storage").GetComponentsInChildren<UnityEngine.UI.Button>()[0].onClick.Invoke();
            yield return null;
            Assert.IsTrue(release.interactable);
            var idle = release.targetGraphic.color;
            release.onClick.Invoke();
            yield return null;
            Assert.AreEqual(1, DragonCare.State.storage.Count, "한 번 눌렀는데 놓아줌");
            Assert.AreNotEqual(idle, release.targetGraphic.color, "방출 준비 표시(붉은 버튼)가 없음");
            // 다른 것을 고르면 준비가 풀린다
            farm.box.Find("CareTab/Pen").GetComponentsInChildren<UnityEngine.UI.Button>()[0].onClick.Invoke();
            yield return null;
            Assert.AreEqual(idle, release.targetGraphic.color, "고른 것을 바꿨는데 방출 준비가 남아 있음");
            farm.box.Find("CareTab/Pen").GetComponentsInChildren<UnityEngine.UI.Button>()[0].onClick.Invoke(); // 고르기 취소
            yield return null;

            // 우리 동물을 고르면 옮기기 버튼이 바구니로 보낸다
            farm.box.Find("CareTab/Pen").GetComponentsInChildren<UnityEngine.UI.Button>()[0].onClick.Invoke();
            yield return null;
            var move = farm.box.Find("CareTab/ToPen").GetComponent<UnityEngine.UI.Button>();
            Assert.IsTrue(move.interactable, "우리 동물을 골랐는데 바구니로 버튼이 꺼져 있음");
            move.onClick.Invoke();
            yield return null;
            Assert.AreEqual(0, DragonCare.Farm.animals.Count);
            Assert.AreEqual(2, DragonCare.State.storage.Count);

            // 바구니의 멧돼지를 두 번 눌러 놓아준다
            var basketCells = farm.box.Find("CareTab/Storage").GetComponentsInChildren<UnityEngine.UI.Button>();
            basketCells[basketCells.Length - 1].onClick.Invoke();
            yield return null;
            release.onClick.Invoke();
            yield return null;
            release.onClick.Invoke();
            yield return null;
            Assert.AreEqual(1, DragonCare.State.storage.Count, "두 번 눌렀는데 놓아주지 않음");
            Assert.AreEqual("sheep", DragonCare.State.storage[0].id, "고르지 않은 것을 놓아줌");

            // 우리 동물도 놓아줄 수 있다
            DragonCare.MoveStorageToFarm(0);
            yield return null;
            DragonCare.State.storage.Add(new StoredFood { id = "sheep", satiety = 12f, trait = FoodTrait.Earth });
            Assert.IsTrue(DragonCare.ReleaseFarmAnimal(DragonCare.Farm.animals[0].uid));
            Assert.AreEqual(0, DragonCare.Farm.animals.Count);
            Assert.IsFalse(DragonCare.ReleaseFarmAnimal("none"));
            Assert.IsFalse(DragonCare.ReleaseFromStorage(5));
            DragonCare.State.storage.Add(new StoredFood { id = "boar", satiety = 10f, trait = FoodTrait.Earth });

            // 조합 탭: 진행 중인 조합을 고르고 바구니 양을 넣으면 일반 동물만큼 줄어든다
            farm.box.Find("TabCombine").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return null;
            farm.box.Find("ComboTab/Jobs/Job_0").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return null;
            var boost = farm.box.Find("ComboTab/Boost").GetComponent<UnityEngine.UI.Button>();
            Assert.IsTrue(boost.gameObject.activeSelf, "조합을 골랐는데 시간 줄이기 버튼이 없음");
            Assert.IsFalse(farm.box.Find("ComboTab/Start").gameObject.activeSelf);
            Assert.IsFalse(boost.interactable);
            var materials = farm.box.Find("ComboTab/BasketLane").GetComponentsInChildren<UnityEngine.UI.Button>();
            materials[materials.Length - 1].onClick.Invoke(); // 바구니 양 (우리 동물 다음)
            yield return null;
            Assert.IsTrue(boost.interactable, "넣을 동물을 골랐는데 버튼이 꺼져 있음");
            boost.onClick.Invoke();
            yield return null;
            float cut = DragonCare.FarmSettings.boostMinutesCommon;
            Assert.AreEqual(ready - TimeSpan.FromMinutes(cut).Ticks, DragonCare.Farm.jobs[0].readyUtcTicks);
            Assert.AreEqual(1, DragonCare.State.storage.Count);
            farm.Close();
        }

        [UnityTest]
        public IEnumerator Nest_StorageButtons_FeedDragon()
        {
            var s = new DragonState { hunger = 40f, lastTickUtc = DateTime.UtcNow.Ticks };
            s.storage.Add(new StoredFood { id = "sheep", satiety = 12f, trait = FoodTrait.Earth });
            s.storage.Add(new StoredFood { id = "sheep", satiety = 12f, trait = FoodTrait.Earth });
            SaveSystem.Save(s);

            yield return SceneManager.LoadSceneAsync("Nest");
            yield return null;
            yield return null;

            // 바구니는 농장 화면에 합쳐졌다: 바구니 먹이를 고르고 먹이기
            var farm = UnityEngine.Object.FindFirstObjectByType<DragonRecipe.UI.FarmPanel>();
            Assert.IsNotNull(farm, "농장 화면 없음");
            farm.Open();
            yield return null;
            yield return null;
            var storage = farm.box.Find("CareTab/Storage");
            Assert.IsNotNull(storage, "돌보기 탭에 바구니 줄이 없음");
            var buttons = storage.GetComponentsInChildren<UnityEngine.UI.Button>();
            Assert.AreEqual(1, buttons.Length, "같은 먹이는 버튼 하나로 묶여야 함");
            // 포만도·성장 게이지는 농장 안에 따로 두지 않는다 (둥지 게이지가 그대로 보인다)
            Assert.IsNull(farm.box.Find("Hunger"), "농장 화면에 게이지가 겹쳐 있음");
            Assert.IsNull(farm.box.Find("Growth"), "농장 화면에 게이지가 겹쳐 있음");

            // 조합 탭: 같은 바구니 먹이를 두 번 넣으면 시작이 켜진다 (우리를 거치지 않음)
            farm.box.Find("TabCombine").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return null;
            Assert.IsFalse(farm.box.Find("CareTab").gameObject.activeSelf, "조합 탭인데 돌보기 탭이 보임");
            var materials = farm.box.Find("ComboTab/BasketLane");
            var start = farm.box.Find("ComboTab/Start").GetComponent<UnityEngine.UI.Button>();
            Assert.IsFalse(start.interactable);
            materials.GetComponentsInChildren<UnityEngine.UI.Button>()[0].onClick.Invoke();
            yield return null;
            materials.GetComponentsInChildren<UnityEngine.UI.Button>()[0].onClick.Invoke();
            yield return null;
            Assert.IsTrue(start.interactable, "재료 두 개를 넣었는데 시작이 꺼져 있음");
            Assert.IsNotNull(farm.box.Find("ComboTab/Result/Fill/Mystery"), "처음 만드는 결과는 ?로만 보여야 함");
            // 재료 칸을 누르면 빠진다
            farm.box.Find("ComboTab/SlotB").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return null;
            Assert.IsFalse(start.interactable);

            // 돌보기 탭으로 돌아와 바구니 먹이를 고르고 먹이기
            farm.box.Find("TabCare").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
            yield return null;
            storage.GetComponentsInChildren<UnityEngine.UI.Button>()[0].onClick.Invoke();
            yield return null;
            var feed = farm.box.Find("CareTab/Feed").GetComponent<UnityEngine.UI.Button>();
            Assert.IsTrue(feed.interactable, "바구니 먹이를 골랐는데 먹이기가 꺼져 있음");
            feed.onClick.Invoke();
            Assert.AreEqual(52f, DragonCare.State.hunger, 0.5f);
            Assert.AreEqual(1, DragonCare.State.storage.Count);
            Assert.Greater(DragonCare.State.GetTrait(FoodTrait.Earth), 0f);
            farm.Close();

            var codex = UnityEngine.Object.FindFirstObjectByType<DragonRecipe.UI.CodexPanel>();
            Assert.IsNotNull(codex, "도감 없음");
            codex.Open();
            Assert.IsTrue(codex.IsOpen);
            Assert.Greater(codex.foodFlow.transform.childCount, 0, "도감 먹이 줄이 없음");
        }
    }
}
