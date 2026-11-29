using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonRecipe.Core
{
    /// <summary>
    /// 움직이지 않는 지형('World' 아래 땅·절벽·나무·바위·연못)을 씬마다 한 번 정적 배칭으로 묶는다.
    /// 씬 빌더가 만든 지형은 정적 표시가 없어 상자 하나하나가 따로 그려진다 (비행 씬 렌더러 360개).
    /// 같은 머티리얼끼리 큰 메시 하나로 합쳐 드로우콜을 줄인다. 오브젝트별 시야 밖 컬링은 그대로 된다.
    ///
    /// 묶지 않는 것 (합치면 그 자리에 굳는다):
    /// - 스크립트·물리·애니메이션이 붙은 오브젝트와 그 아래 전부 (농장 우리의 동물, 문 등)
    /// - 씬을 불러온 뒤 다른 스크립트가 더하는 것: 한 프레임 기다렸다가 그때 있는 것만 묶는다
    /// </summary>
    public class WorldBatcher : MonoBehaviour
    {
        public const string RootName = "World";

        /// <summary>마지막으로 묶은 렌더러 수 (확인용)</summary>
        public static int LastBatched { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Attach();
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Attach();

        static void Attach()
        {
            var world = GameObject.Find(RootName);
            if (!world || world.GetComponent<WorldBatcher>()) return;
            world.AddComponent<WorldBatcher>();
        }

        IEnumerator Start()
        {
            // 절벽 벽 고치기, 연못 둘레 장애물 치우기 같은 씬 시작 손질이 끝난 뒤에 묶는다
            yield return null;
            yield return null;
            var list = Collect(transform);
            if (list.Count > 1) StaticBatchingUtility.Combine(list.ToArray(), gameObject);
            LastBatched = list.Count;
        }

        /// <summary>root 아래에서 정적 배칭으로 묶어도 되는 오브젝트</summary>
        public static List<GameObject> Collect(Transform root)
        {
            var list = new List<GameObject>();
            Walk(root, root, list);
            return list;
        }

        static void Walk(Transform t, Transform root, List<GameObject> list)
        {
            if (t != root && IsDynamic(t.gameObject)) return; // 이 아래는 전부 움직일 수 있다
            var mf = t.GetComponent<MeshFilter>();
            var mr = t.GetComponent<MeshRenderer>();
            if (mf && mr && mf.sharedMesh && mf.sharedMesh.isReadable && mr.sharedMaterial)
                list.Add(t.gameObject);
            for (int i = 0; i < t.childCount; i++)
                Walk(t.GetChild(i), root, list);
        }

        static readonly List<Component> _scratch = new List<Component>();

        /// <summary>스크립트·물리·애니메이션·파티클이 붙어 있으면 움직일 수 있는 것으로 본다</summary>
        public static bool IsDynamic(GameObject go)
        {
            go.GetComponents(_scratch);
            foreach (var c in _scratch)
            {
                if (!c) continue; // 스크립트를 잃은 컴포넌트
                if (c is MonoBehaviour || c is Rigidbody || c is Animator || c is Animation
                    || c is ParticleSystem || c is Joint || c is SkinnedMeshRenderer)
                    return true;
            }
            return false;
        }
    }
}
