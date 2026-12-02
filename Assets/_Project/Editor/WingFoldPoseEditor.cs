using DragonRecipe.Flight;
using UnityEditor;
using UnityEngine;

namespace DragonRecipe.EditorTools
{
    /// <summary>
    /// WingFoldPose 인스펙터 아래에 드래곤 보기 버튼: 씬 뷰 카메라를 드래곤의 앞·뒤·옆·위로 옮기거나 빙글빙글 돌린다.
    /// 편집 모드 미리보기와 플레이 중 모두 쓸 수 있다. 씬에서 드래곤(또는 그 자식)을 선택해 두면 그 드래곤을, 아니면 첫 드래곤을 본다.
    /// </summary>
    [CustomEditor(typeof(WingFoldPose))]
    class WingFoldPoseEditor : Editor
    {
        static bool _orbit;
        static float _orbitSpeed = 40f;
        static double _lastTime;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (GUILayout.Button("기본값으로 (비둘기 자세)"))
            {
                var pose = (WingFoldPose)target;
                Undo.RecordObject(pose, "날개 접기 기본값");
                pose.ResetToDefaults();
                EditorUtility.SetDirty(pose);
            }
            if (GUILayout.Button("날갯짓 참여만 기본값으로"))
            {
                var pose = (WingFoldPose)target;
                Undo.RecordObject(pose, "날갯짓 참여 기본값");
                pose.ResetFlapMix();
                EditorUtility.SetDirty(pose);
            }
            if (((WingFoldPose)target).showMotion)
                EditorGUILayout.HelpBox("플레이 중 날 때 씬 뷰에서 날개 뼈대가 파랑(고정) ~ 주황(많이 움직임)으로 칠해집니다. 씬 뷰 Gizmos가 켜져 있어야 보입니다.", MessageType.None);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("드래곤 보기 (씬 뷰)", EditorStyles.boldLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("앞")) View(0f, 8f);
                if (GUILayout.Button("뒤")) View(180f, 8f);
                if (GUILayout.Button("왼쪽")) View(-90f, 5f);
                if (GUILayout.Button("오른쪽")) View(90f, 5f);
                if (GUILayout.Button("위")) View(180f, 80f);
                if (GUILayout.Button("아래")) View(180f, -60f);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                bool orbit = GUILayout.Toggle(_orbit, "빙글빙글 돌기", "Button");
                if (orbit != _orbit) SetOrbit(orbit);
                _orbitSpeed = EditorGUILayout.Slider(_orbitSpeed, -120f, 120f);
            }
        }

        static Transform Target(out Bounds bounds)
        {
            bounds = default;
            Transform model = null;
            var picked = Selection.activeTransform ? Selection.activeTransform.GetComponentInParent<DragonVisual>() : null;
            var visual = picked ? picked : Object.FindFirstObjectByType<DragonVisual>();
            if (visual) model = visual.body ? visual.body : visual.transform.Find("Model");
            if (!model) return null;
            bool any = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled) continue;
                if (!any) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
                any = true;
            }
            if (!any) bounds = new Bounds(model.position, Vector3.one * 2f);
            return model;
        }

        /// <summary>드래곤 정면 기준 <paramref name="yaw"/>도 돌아간 쪽에서, <paramref name="pitch"/>도 내려다본다</summary>
        static void View(float yaw, float pitch)
        {
            var view = SceneView.lastActiveSceneView;
            var model = Target(out var b);
            if (!view || !model) return;
            _orbit = false;
            // 카메라는 드래곤 앞(+forward)에서 드래곤을 바라본다 → 바라보는 방향은 -forward
            var flat = Vector3.ProjectOnPlane(model.forward, Vector3.up);
            if (flat.sqrMagnitude < 1e-4f) flat = Vector3.forward;
            var lookFromFront = Quaternion.LookRotation(-flat.normalized, Vector3.up);
            var rot = Quaternion.AngleAxis(yaw, Vector3.up) * lookFromFront * Quaternion.Euler(pitch, 0f, 0f);
            view.LookAt(b.center, rot, b.extents.magnitude * 1.6f);
            view.Repaint();
        }

        static void SetOrbit(bool on)
        {
            _orbit = on;
            EditorApplication.update -= Orbit;
            if (!on) return;
            _lastTime = EditorApplication.timeSinceStartup;
            EditorApplication.update += Orbit;
            var view = SceneView.lastActiveSceneView;
            var model = Target(out var b);
            if (view && model) view.LookAt(b.center, view.rotation, b.extents.magnitude * 1.6f);
        }

        static void Orbit()
        {
            var view = SceneView.lastActiveSceneView;
            var model = Target(out var b);
            if (!_orbit || !view || !model)
            {
                SetOrbit(false);
                return;
            }
            double now = EditorApplication.timeSinceStartup;
            float dt = (float)(now - _lastTime);
            _lastTime = now;
            // 드래곤이 움직여도(플레이 중) 따라가며 돈다
            view.pivot = b.center;
            view.rotation = Quaternion.AngleAxis(_orbitSpeed * dt, Vector3.up) * view.rotation;
            view.Repaint();
        }
    }
}
