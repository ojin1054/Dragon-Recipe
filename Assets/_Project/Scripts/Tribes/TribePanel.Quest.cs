using DragonRecipe.Care;
using DragonRecipe.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 마을 도움 요청(R-338) 화면 표시. 퀘스트 내용은 글로 보여 준다(R-362, 사용자 요청: 청하는 말과 할 일 제목. 조작법 안내는 넣지 않는다).
    /// - 이야기 중: 화면 아래 가운데 카드 (위: "○○ 마을" + 청하는 말 / 아래: 청한 종족 얼굴 → 할 일 아이콘 × 수 → 하트 +호감도)
    /// - 도움 중: 오른쪽 위 칸 (얼굴 + 할 일 아이콘 + 진행 n/m, 아래 줄에 할 일 제목). 마치면 체크 표시가 잠깐 뜨고 사라진다
    /// </summary>
    public partial class TribePanel
    {
        RectTransform _questCard, _questTrack;
        Image _cardFace, _cardTask, _cardReward;
        Text _cardCount, _cardGain, _cardSpeaker, _cardPlea;
        Image _trackFace, _trackTask, _trackArrow;
        Image[] _cardPips;
        Text _trackCount, _trackTitle;
        float _cardPop;
        UIIconSet _icons;
        static readonly Color CardBg = new Color(0.1f, 0.09f, 0.07f, 0.82f);
        static readonly Color QuestGold = new Color(1f, 0.82f, 0.3f);

        void BuildQuest()
        {
            var canvas = (RectTransform)_root.parent;
            // 위 절반: 누가(○○ 마을) 무엇을 청하는지 글로, 아래 줄: 얼굴 → 할 일 아이콘 × 수 → 하트 +호감도
            const float row = 64f;
            _questCard = Box(canvas, "QuestCard", new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(660f, 250f));
            _questCard.pivot = new Vector2(0.5f, 0f);
            Img(_questCard, "Bg", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, CardBg);
            Img(_questCard, "Edge", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -5f), Vector2.zero, QuestGold);

            _cardSpeaker = Text(_questCard, "", Vector2.zero, 26, QuestGold);
            Place(_cardSpeaker.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -16f), new Vector2(600f, 34f), new Vector2(0f, 1f));
            _cardSpeaker.alignment = TextAnchor.UpperLeft;
            _cardSpeaker.fontStyle = FontStyle.Bold;
            _cardPlea = Text(_questCard, "", Vector2.zero, 28, Color.white);
            Place(_cardPlea.rectTransform, new Vector2(0f, 1f), new Vector2(28f, -52f), new Vector2(604f, 76f), new Vector2(0f, 1f));
            _cardPlea.alignment = TextAnchor.UpperLeft;
            _cardPlea.horizontalOverflow = HorizontalWrapMode.Wrap;
            _cardPlea.verticalOverflow = VerticalWrapMode.Overflow;
            _cardPlea.lineSpacing = 1.05f;
            Img(_questCard, "Rule", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(24f, row * 2f - 2f), new Vector2(-24f, row * 2f), new Color(1f, 1f, 1f, 0.12f));

            _cardFace = Img(_questCard, "Face", Vector2.zero, Vector2.zero, new Vector2(80f, row), new Vector2(96f, 96f), Color.white);
            Img(_questCard, "Arrow", Vector2.zero, Vector2.zero, new Vector2(168f, row), new Vector2(40f, 40f), QuestGold).sprite = Icons() ? Icons().arrowRight : null;
            _cardTask = Img(_questCard, "Task", Vector2.zero, Vector2.zero, new Vector2(240f, row), new Vector2(72f, 72f), Color.white);
            _cardCount = Text(_questCard, "", Vector2.zero, 38, Color.white);
            Place(_cardCount.rectTransform, Vector2.zero, new Vector2(286f, row), new Vector2(90f, 60f), new Vector2(0f, 0.5f));
            _cardCount.alignment = TextAnchor.MiddleLeft;
            _cardReward = Img(_questCard, "Reward", Vector2.zero, Vector2.zero, new Vector2(440f, row), new Vector2(60f, 60f), new Color(1f, 0.45f, 0.5f));
            _cardGain = Text(_questCard, "", Vector2.zero, 34, TribeLook.FriendlyColor);
            Place(_cardGain.rectTransform, Vector2.zero, new Vector2(478f, row), new Vector2(100f, 60f), new Vector2(0f, 0.5f));
            _cardGain.alignment = TextAnchor.MiddleLeft;
            _questCard.gameObject.SetActive(false);

            _questTrack = Box(_root, "QuestTrack", new Vector2(1f, 0f), new Vector2(0f, -140f), new Vector2(330f, 104f));
            _questTrack.pivot = new Vector2(1f, 1f);
            Img(_questTrack, "Bg", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, CardBg);
            _trackFace = Img(_questTrack, "Face", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -36f), new Vector2(54f, 54f), Color.white);
            _trackTask = Img(_questTrack, "Task", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(102f, -36f), new Vector2(46f, 46f), Color.white);
            _trackCount = Text(_questTrack, "", Vector2.zero, 32, Color.white);
            Place(_trackCount.rectTransform, new Vector2(0f, 1f), new Vector2(136f, -36f), new Vector2(180f, 50f), new Vector2(0f, 0.5f));
            _trackCount.alignment = TextAnchor.MiddleLeft;
            _trackTitle = Text(_questTrack, "", Vector2.zero, 22, new Color(1f, 0.93f, 0.78f));
            Place(_trackTitle.rectTransform, new Vector2(0f, 0f), new Vector2(16f, 18f), new Vector2(300f, 30f), new Vector2(0f, 0.5f));
            _trackTitle.alignment = TextAnchor.MiddleLeft;
            // 가야 할 곳 화살표 (화면 위쪽 = 앞)
            _trackArrow = Img(_questTrack, "Arrow", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-34f, -36f), new Vector2(40f, 40f), QuestGold);
            _trackArrow.sprite = Icons() ? Icons().arrowRight : null;
            _questTrack.gameObject.SetActive(false);

            // 난이도 점 세 개 (카드 오른쪽 위): 하 1 · 중 2 · 상 3
            _cardPips = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                _cardPips[i] = Img(_questCard, "Pip" + i, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-100f + i * 34f, -32f), new Vector2(28f, 28f), QuestGold);
                _cardPips[i].sprite = Icons() ? Icons().star : null;
            }
        }

        void RefreshQuest(float dt)
        {
            if (!_questCard) return;
            var world = TribeWorld.Instance;
            var stage = world ? world.QuestStage : TribeQuestStage.None;

            // 이야기 카드
            bool card = world && world.QuestCardShown;
            if (_questCard.gameObject.activeSelf != card)
            {
                _questCard.gameObject.SetActive(card);
                _cardPop = 0f;
                if (card) FillCard(world);
            }
            if (card)
            {
                _cardPop = Mathf.Min(1f, _cardPop + dt * 4f);
                float s = 1f + 0.12f * Mathf.Sin(_cardPop * Mathf.PI); // 튀어나오듯
                _questCard.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, _cardPop) * s;
            }

            // 진행 칸
            bool track = stage == TribeQuestStage.Active || (stage == TribeQuestStage.Done && world.QuestDoneAge < 3f);
            if (_questTrack.gameObject.activeSelf != track) _questTrack.gameObject.SetActive(track);
            if (!track) return;
            _trackFace.sprite = TribeLook.Face(world.QuestTribe);
            var icons = Icons();
            if (stage == TribeQuestStage.Done)
            {
                _trackTask.sprite = icons ? icons.check : null;
                _trackTask.color = TribeLook.FriendlyColor;
                _trackCount.text = $"+{TribeQuests.RepGain(world.Quest.difficulty, DragonCare.TribeSettings):0}";
                _trackCount.color = TribeLook.FriendlyColor;
                _trackTitle.text = TribeQuests.Title(world.Quest);
                _trackArrow.enabled = false;
                float pulse = 1f + 0.1f * Mathf.Sin(world.QuestDoneAge * 10f) * Mathf.Clamp01(1.5f - world.QuestDoneAge);
                _questTrack.localScale = Vector3.one * pulse;
            }
            else
            {
                _trackTask.sprite = TaskIcon(world.Quest);
                _trackTask.color = world.QuestItemHeld ? QuestGold : Color.white;
                _trackCount.text = $"{world.QuestProgress}/{world.QuestGoal}";
                _trackCount.color = Color.white;
                _trackTitle.text = TribeQuests.Title(world.Quest);
                _questTrack.localScale = Vector3.one;
                PointArrow(world);
            }
        }

        void FillCard(TribeWorld world)
        {
            var icons = Icons();
            _cardFace.sprite = TribeLook.Face(world.QuestTribe);
            var q = world.Quest;
            _cardSpeaker.text = TribeQuests.Speaker(q, TribeLook.Name(q.tribe));
            _cardPlea.text = TribeQuests.Plea(q);
            _cardTask.sprite = TaskIcon(q);
            _cardCount.text = $"×{q.goal}";
            _cardReward.sprite = icons ? icons.heart : null;
            _cardGain.text = $"+{TribeQuests.RepGain(q.difficulty, DragonCare.TribeSettings):0}";
            for (int i = 0; i < _cardPips.Length; i++)
                _cardPips[i].color = i <= (int)q.difficulty ? QuestGold : new Color(1f, 1f, 1f, 0.15f);
        }

        /// <summary>할 일 아이콘: 사냥꾼 = 과녁, 물건 = 바구니, 정해진 동물 = 그 동물 아이콘, 먹이 = 고기</summary>
        Sprite TaskIcon(TribeQuestPlan q)
        {
            var icons = Icons();
            if (q == null) return null;
            switch (q.kind)
            {
                case TribeQuestKind.DriveOffHunters: return icons ? (icons.target ? icons.target : icons.boom) : null;
                case TribeQuestKind.FetchItem: return icons ? icons.basket : null;
                case TribeQuestKind.BringAnimal:
                    var food = DragonCare.FindFood(q.animalId);
                    return food && food.icon ? food.icon : icons ? icons.meat : null;
                default: return icons ? icons.meat : null;
            }
        }

        /// <summary>진행 칸 화살표가 가야 할 곳을 가리킨다 (카메라가 보는 쪽이 위)</summary>
        void PointArrow(TribeWorld world)
        {
            var cam = Camera.main;
            bool show = world.QuestTarget(out var at) && cam;
            _trackArrow.enabled = show;
            if (!show) return;
            Vector3 to = at - cam.transform.position;
            Vector3 fwd = cam.transform.forward;
            to.y = fwd.y = 0f;
            if (to.sqrMagnitude < 1f || fwd.sqrMagnitude < 1e-4f) { _trackArrow.enabled = false; return; }
            float ang = Vector3.SignedAngle(fwd, to, Vector3.up);
            // 화살표 스프라이트는 오른쪽을 본다: 앞(0°) = 위(90°)
            _trackArrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f - ang);
        }

        UIIconSet Icons()
        {
            if (_icons) return _icons;
            var hud = FindAnyObjectByType<CarryHUD>();
            if (hud && hud.icons) return _icons = hud.icons;
            var all = Resources.FindObjectsOfTypeAll<UIIconSet>();
            return _icons = all.Length > 0 ? all[0] : null;
        }
    }
}
