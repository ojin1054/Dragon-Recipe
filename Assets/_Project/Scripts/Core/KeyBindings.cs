using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonRecipe.Core
{
    /// <summary>
    /// PC 키 설정. 키보드·마우스 쪽 버튼 하나씩을 설정 → 조작 → 키 설정에서 바꾼다 (패드·화면 버튼은 그대로).
    /// 바꾼 값은 PlayerPrefs(<c>key_&lt;id&gt;</c>)에 남고, 입력을 쓰는 쪽은 <see cref="Apply"/>로 붙여 두면 바뀌는 즉시 따라간다.
    /// </summary>
    public static class KeyBindings
    {
        public enum Key
        {
            Forward,
            Back,
            Left,
            Right,
            Flap,
            Crouch,
            Eat,
            Bolt,
            Breath,
            LookCenter,
            /// <summary>하이 G 턴 (R-419: 웅크리기 키에서 떼어 냄)</summary>
            HighG
        }

        public struct Entry
        {
            public Key key;
            public string label;
            public string defaultPath;
        }

        public static readonly Entry[] All =
        {
            new Entry { key = Key.Forward, label = "위로", defaultPath = "<Keyboard>/w" },
            new Entry { key = Key.Back, label = "아래로", defaultPath = "<Keyboard>/s" },
            new Entry { key = Key.Left, label = "왼쪽", defaultPath = "<Keyboard>/a" },
            new Entry { key = Key.Right, label = "오른쪽", defaultPath = "<Keyboard>/d" },
            new Entry { key = Key.Flap, label = "날갯짓", defaultPath = "<Keyboard>/space" },
            // 땅에서는 웅크리기, 날 때는 제동 (누른 채 기수를 끝까지 당기면 코브라)
            new Entry { key = Key.Crouch, label = "웅크리기 · 제동", defaultPath = "<Keyboard>/leftCtrl" },
            new Entry { key = Key.HighG, label = "하이 G 턴", defaultPath = "<Keyboard>/leftShift" },
            new Entry { key = Key.Eat, label = "먹기", defaultPath = "<Keyboard>/e" },
            new Entry { key = Key.Bolt, label = "볼트", defaultPath = "<Mouse>/leftButton" },
            new Entry { key = Key.Breath, label = "브레스", defaultPath = "<Mouse>/rightButton" },
            new Entry { key = Key.LookCenter, label = "시점 가운데로", defaultPath = "<Mouse>/middleButton" },
        };

        /// <summary>키 하나가 바뀜 (기본값으로 되돌릴 때는 키마다 한 번씩)</summary>
        public static event Action<Key> Changed;

        static string PrefKey(Key k) => "key_" + k;

        public static string DefaultPath(Key k)
        {
            foreach (var e in All)
                if (e.key == k) return e.defaultPath;
            return null;
        }

        public static string Label(Key k)
        {
            foreach (var e in All)
                if (e.key == k) return e.label;
            return k.ToString();
        }

        public static string Path(Key k)
        {
            MigrateOnce();
            return PlayerPrefs.GetString(PrefKey(k), DefaultPath(k));
        }

        const string MigratedKey = "key_migrated_v2";
        static bool _migrated;

        /// <summary>
        /// 기본값이 바뀌었을 때(R-419: 웅크리기·제동 = 왼쪽 Ctrl, 하이 G 턴 = 왼쪽 Shift) 직접 바꿔 둔 다른 키가 그 버튼을 쓰고 있으면
        /// 한 버튼이 두 일을 하지 않게 그 키를 기본값으로 되돌린다. 한 번만 한다
        /// </summary>
        static void MigrateOnce()
        {
            if (_migrated) return;
            _migrated = true;
            if (PlayerPrefs.GetInt(MigratedKey, 0) == 1) return;
            PlayerPrefs.SetInt(MigratedKey, 1);
            foreach (var k in All)
            {
                if (PlayerPrefs.HasKey(PrefKey(k.key))) continue;
                foreach (var e in All)
                    if (e.key != k.key && PlayerPrefs.GetString(PrefKey(e.key), null) == k.defaultPath)
                        PlayerPrefs.DeleteKey(PrefKey(e.key));
            }
            PlayerPrefs.Save();
        }

        public static void Set(Key k, string path)
        {
            if (string.IsNullOrEmpty(path) || path == Path(k)) return;
            // 같은 버튼을 이미 쓰던 키가 있으면 서로 바꾼다 (한 버튼이 두 일을 하지 않게)
            string old = Path(k);
            foreach (var e in All)
                if (e.key != k && Path(e.key) == path)
                {
                    Store(e.key, old);
                    Changed?.Invoke(e.key);
                }
            Store(k, path);
            Changed?.Invoke(k);
        }

        public static void ResetAll()
        {
            foreach (var e in All)
            {
                if (!PlayerPrefs.HasKey(PrefKey(e.key))) continue;
                PlayerPrefs.DeleteKey(PrefKey(e.key));
                Changed?.Invoke(e.key);
            }
            PlayerPrefs.Save();
        }

        static void Store(Key k, string path)
        {
            if (path == DefaultPath(k)) PlayerPrefs.DeleteKey(PrefKey(k));
            else PlayerPrefs.SetString(PrefKey(k), path);
            PlayerPrefs.Save();
        }

        /// <summary>버튼 이름 (설정 화면 표시용): "Space", "왼쪽 클릭" 등</summary>
        public static string Display(string path)
        {
            switch (path)
            {
                case "<Mouse>/leftButton": return "왼쪽 클릭";
                case "<Mouse>/rightButton": return "오른쪽 클릭";
                case "<Mouse>/middleButton": return "휠 클릭";
                case "<Mouse>/forwardButton": return "마우스 앞 버튼";
                case "<Mouse>/backButton": return "마우스 뒤 버튼";
            }
            try
            {
                var s = InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
                return string.IsNullOrEmpty(s) ? path : s;
            }
            catch (Exception)
            {
                return path;
            }
        }

        /// <summary>키 설정에서 받아 주는 버튼인지 (키보드 키, 마우스 버튼). Esc는 고르기를 그만두는 데 쓴다</summary>
        public static bool Accepts(InputControl c)
        {
            if (c == null) return false;
            if (c.device is Keyboard) return c.name != "escape" && c.name != "anyKey";
            if (c.device is Mouse) return c is UnityEngine.InputSystem.Controls.ButtonControl && c.name != "press";
            return false;
        }

        /// <summary>
        /// action의 binding 칸(index)을 키 설정 k에 묶는다: 지금 값을 바로 넣고, 바뀌면 따라 바꾼다.
        /// 돌려받은 함수를 부르면 따라 바꾸기를 그만둔다 (OnDestroy에서)
        /// </summary>
        public static Action Apply(InputAction action, int bindingIndex, Key k)
        {
            action.ApplyBindingOverride(bindingIndex, Path(k));
            Action<Key> on = changed =>
            {
                if (changed == k) action.ApplyBindingOverride(bindingIndex, Path(k));
            };
            Changed += on;
            return () => Changed -= on;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Changed = null;
            _migrated = false;
        }
    }
}
