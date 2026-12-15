using UnityEngine;

namespace DragonRecipe.Hostile
{
    internal sealed class CockatriceRig
    {
        readonly Animation player;
        string goal, current;

        public CockatriceRig(Animation player) => this.player = player;

        public void Pose(bool limp, bool grounded, float gait, float flapScale)
        {
            string next = limp ? "Limp" : !grounded ? "Flight" : gait > 0f ? "Walk" : "Idle";
            if (next != goal)
            {
                bool opening = next == "Flight" && goal != "Flight";
                bool closing = grounded && !limp && goal == "Flight";
                string clip = opening ? "Spread" : closing ? "Fold" : next;
                float start = 0f;
                if ((current == "Spread" && closing) || (current == "Fold" && opening))
                    start = 1f - Mathf.Clamp01(player[current].normalizedTime);
                goal = next;
                Play(clip, start);
            }
            if ((current == "Spread" || current == "Fold") && player[current].normalizedTime >= 0.98f)
                Play(goal, 0f);
            player["Walk"].speed = Mathf.Lerp(0.65f, 2.2f, gait);
            player["Flight"].speed = Mathf.Clamp(flapScale, 0.6f, 1.5f);
        }

        void Play(string clip, float start)
        {
            player[clip].normalizedTime = start;
            player.CrossFade(clip, current == null ? 0f : 0.10f);
            current = clip;
        }
    }

    public static partial class NamedLook
    {
        static GameObject cockatricePrefab;

        static void Cockatrice(NamedBody body)
        {
            if (!cockatricePrefab)
                cockatricePrefab = Resources.Load<GameObject>("Cockatrice/Stonefeather");
            var rig = Object.Instantiate(cockatricePrefab, body.visual, false);
            // Feet in the bind pose are 0.98 units below the origin. The ground motor
            // keeps the actor origin 0.45 units above the terrain (before species scaling).
            rig.transform.localPosition = Vector3.up * 0.53f;
            body.cockatrice = new CockatriceRig(rig.GetComponent<Animation>());
        }
    }
}
