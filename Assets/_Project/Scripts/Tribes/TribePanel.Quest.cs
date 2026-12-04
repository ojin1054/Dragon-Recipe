using DragonRecipe.Care;
using DragonRecipe.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DragonRecipe.Tribes
{
    /// <summary>
    /// 마을 도움 요청(R-338) 화면 표시. 문구 없이 얼굴·아이콘·숫자로만 보여 준다.
    /// - 이야기 중: 화면 아래 가운데 카드 (청한 종족 얼굴 → 할 일 아이콘 × 수 → 하트 +호감도)
    /// - 도움 중: 오른쪽 위 작은 칸 (얼굴 + 할 일 아이콘 + 진행 n/m). 마치면 체크 표시가 잠깐 뜨고 사라진다
    /// </summary>
    public partial class TribePanel
    {
        RectTransform _questCard, _questTrack;
        Image _cardFace, _cardTask, _cardReward;
        Text _cardCount, _cardGain;
        Image _trackFace, _trackTask;
        Text _trackCount;
        float _cardPop;
        UIIconSet _icons;
        static readonly Color CardBg = new Color(0.1f, 0.09f, 0.07f, 0.82f);
        static readonly Color QuestGold = new Color(1f, 0.82f, 0.3f);

        void BuildQuest()
        {
            var canvas = (RectTransform)_root.parent;
            _questCard = Box(canvas, "QuestCard", new Vector2(0.5f, 0f), new Vector2(0f, 230f), new Vector2(560f, 150f));
            _questCard.pivot = new Vector2(0.5f, 0f);
            Img(_questCard, "Bg", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, CardBg);
            Img(_questCard, "Edge", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -5f), Vector2.zero, QuestGold);

            _cardFace = Img(_questCard, "Face", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(104f, 104f), Color.white);
            Img(_questCard, "Arrow", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(168f, 0f), new Vector2(40f, 40f), QuestGold).sprite = Icons() ? Icons().arrowRight : null;
            _cardTask = Img(_questCard, "Task", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(240f, 0f), new Vector2(76f, 76f), Color.white);
            _cardCount = Text(_questCard, "", Vector2.zero, 38, Color.white);
            Place(_cardCount.rectTransform, new Vector2(0f, 0.5f), new Vector2(286f, 0f), new Vector2(90f, 60f), new Vector2(0f, 0.5f));
            _cardCount.alignment = TextAnchor.MiddleLeft;
            _cardReward = Img(_questCard, "Reward", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(420f, 0f), new Vector2(64f, 64f), new Color(1f, 0.45f, 0.5f));
            _cardGain = Text(_questCard, "", Vector2.zero, 34, TribeLook.FriendlyColor);
            Place(_cardGain.rectTransform, new Vector2(0f, 0.5f), new Vector2(458f, 0f), new Vector2(100f, 60f), new Vector2(0f, 0.5f));
            _cardGain.alignment = TextAnchor.MiddleLeft;
            _questCard.gameObject.SetActive(false);

            _questTrack = Box(_root, "QuestTrack", new Vector2(1f, 0f), new Vector2(0f, -140f), new Vector2(260f, 72f));
            _questTrack.pivot = new Vector2(1f, 1f);
            Img(_questTrack, "Bg", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, CardBg);
            _trackFace = Img(_questTrack, "Face", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 0f), new Vector2(54f, 54f), Color.white);
            _trackTask = Img(_questTrack, "Task", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(102f, 0f), new Vector2(46f, 46f), Color.white);
            _trackCount = Text(_questTrack, "", Vector2.zero, 32, Color.white);
            Place(_trackCount.rectTransform, new Vector2(0f, 0.5f), new Vector2(136f, 0f), new Vector2(120f, 50f), new Vector2(0f, 0.5f));
            _trackCount.alignment = TextAnchor.MiddleLeft;
            _questTrack.gameObject.SetActive(false);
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
                _trackCount.text = $"+{DragonCare.TribeSettings.questRepGain:0}";
                _trackCount.color = TribeLook.FriendlyColor;
                float pulse = 1f + 0.1f * Mathf.Sin(world.QuestDoneAge * 10f) * Mathf.Clamp01(1.5f - world.QuestDoneAge);
                _questTrack.localScale = Vector3.one * pulse;
            }
            else
            {
                _trackTask.sprite = TaskIcon(world.QuestKind);
                _trackTask.color = Color.white;
                _trackCount.text = $"{world.QuestProgress}/{world.QuestGoal}";
                _trackCount.color = Color.white;
                _questTrack.localScale = Vector3.one;
            }
        }

        void FillCard(TribeWorld world)
        {
            var icons = Icons();
            _cardFace.sprite = TribeLook.Face(world.QuestTribe);
            _cardTask.sprite = TaskIcon(world.QuestKind);
            _cardCount.text = $"×{world.QuestGoal}";
            _cardReward.sprite = icons ? icons.heart : null;
            _cardGain.text = $"+{DragonCare.TribeSettings.questRepGain:0}";
        }

        Sprite TaskIcon(TribeQuestKind kind)
        {
            var icons = Icons();
            if (!icons) return null;
            return kind == TribeQuestKind.DriveOffHunters ? (icons.target ? icons.target : icons.boom) : icons.meat;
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
