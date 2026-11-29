using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace nur_ieren
{
    /// <summary>
    /// 右クリックメニュー GameObject/DropPin/ の固定項目。
    /// 登録済みツールの項目は DropPinMenus.generated.cs に自動生成される。
    /// </summary>
    public static class DropPinLauncher
    {
        // 登録項目は区切り線が入るよう、ツール項目(-998〜)から十分離す
        [MenuItem("GameObject/DropPin/＋ ツールを登録...", false, -900)]
        private static void OpenRegister()
        {
            DropPinRegisterWindow.Open();
        }
    }

    /// <summary>自動生成メニューから呼ばれる。登録済みツールを開いて、選択中のアバターを入れる。</summary>
    public static class DropPinMenuBridge
    {
        public static void Run(string windowType)
        {
            var target = Selection.activeGameObject;
            if (target == null) return;

            var entry = DropPinRegistry.Load().FirstOrDefault(e => e.windowType == windowType);
            if (entry == null)
            {
                EditorUtility.DisplayDialog("DropPin", "登録データが見つかりませんでした。", "OK");
                return;
            }
            DropPinRegistry.Launch(entry, target);
        }

        public static bool CanRun()
        {
            var go = Selection.activeGameObject;
            return go != null && !EditorUtility.IsPersistent(go);
        }
    }

    /// <summary>
    /// ツール登録(学習モード)。
    /// ツールの空欄にアバターを1回ドラッグ&ドロップすると、変化した空欄を検出して保存する。
    /// </summary>
    public class DropPinRegisterWindow : EditorWindow
    {
        [MenuItem("nur_ieren/DropPin", false, 0)]
        public static void Open()
        {
            var w = GetWindow<DropPinRegisterWindow>("DropPin 登録");
            w.minSize = new Vector2(400f, 380f);
            w.RefreshWindows();
        }

        private List<EditorWindow> windows = new List<EditorWindow>();
        private string[] labels = new string[0];
        private int index = -1;
        private string displayName = "";

        private EditorWindow target;
        private bool learning;
        private Dictionary<string, UnityEngine.Object> before;
        private List<DropPinCandidate> pending;
        private double nextCheck;
        private string message;
        private Vector2 scroll;

        private void OnEnable()
        {
            EditorApplication.update += OnUpdate;
            RefreshWindows();
        }

        private void OnDisable()
        {
            EditorApplication.update -= OnUpdate;
        }

        private static bool IsUserTool(Type t)
        {
            var asm = t.Assembly.GetName().Name;
            if (asm.StartsWith("UnityEditor") || asm.StartsWith("UnityEngine") || asm.StartsWith("Unity.")) return false;
            return t.Namespace != "nur_ieren";
        }

        private void RefreshWindows()
        {
            windows = Resources.FindObjectsOfTypeAll<EditorWindow>()
                .Where(w => w != null && w != this && IsUserTool(w.GetType()))
                .OrderBy(w => w.titleContent.text)
                .ToList();
            labels = windows.Select(w => w.titleContent.text + "  (" + w.GetType().Name + ")").ToArray();
            index = -1;
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "1. 登録したいツールを開いておく\n" +
                "2. 下でそのツールを選び「学習開始」\n" +
                "3. ツールの空欄にアバターを1回ドラッグ&ドロップ\n" +
                "→ 変化した空欄を自動で検出して保存します。", MessageType.Info);

            if (GUILayout.Button("開いているツール一覧を更新")) RefreshWindows();

            if (windows.Count == 0)
            {
                EditorGUILayout.HelpBox("登録できるツールのウィンドウが開かれていません。", MessageType.Warning);
            }
            else
            {
                using (new EditorGUI.DisabledScope(learning))
                {
                    var newIndex = EditorGUILayout.Popup("ツール", Mathf.Max(index, 0), labels);
                    if (newIndex != index || string.IsNullOrEmpty(displayName))
                    {
                        index = newIndex;
                        displayName = windows[index].titleContent.text;
                    }
                    displayName = EditorGUILayout.TextField("表示名", displayName);

                    if (GUILayout.Button("学習開始", GUILayout.Height(28))) StartLearning(windows[index]);
                }
            }

            if (learning)
            {
                EditorGUILayout.HelpBox("学習中: 「" + target.titleContent.text + "」の空欄にアバターをドラッグ&ドロップしてください。", MessageType.None);
                if (GUILayout.Button("キャンセル")) { learning = false; message = "キャンセルしました。"; }
            }

            if (pending != null && pending.Count > 0)
            {
                EditorGUILayout.LabelField("候補が複数見つかりました。アバターを入れた空欄を選んでください:", EditorStyles.wordWrappedLabel);
                foreach (var c in pending.ToList())
                {
                    var valueName = c.value != null ? c.value.name : "-";
                    if (GUILayout.Button(c.path + "  [" + c.type.Name + "]  = " + valueName))
                    {
                        Register(c);
                        GUIUtility.ExitGUI();
                    }
                }
            }

            if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.None);

            EditorGUILayout.Space(8);
            DrawRegisteredList();
        }

        // ---- 登録済みリスト(並べ替え・ドラッグ) ----
        private const float RowHeight = 24f;
        private int dragIndex = -1;
        private List<DropPinEntry> dragList;
        private float listTop;

        private void DrawRegisteredList()
        {
            // 見出し行: 左に「登録済み」、右端に並べ替えのプルダウン
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField("登録済み", EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                var mode = DropPinRegistry.SortMode;
                var newMode = EditorGUILayout.Popup(mode, DropPinRegistry.SortLabels, GUILayout.Width(100));
                if (newMode != mode) DropPinRegistry.SortMode = newMode;
            }

            var id = GUIUtility.GetControlID(FocusType.Passive);
            var list = dragList ?? DropPinRegistry.LoadSorted();

            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < list.Count; i++)
            {
                var entry = list[i];
                var row = GUILayoutUtility.GetRect(0f, RowHeight, GUILayout.ExpandWidth(true));
                if (i == 0 && Event.current.type != EventType.Layout) listTop = row.y;

                var handle = new Rect(row.x + 2f, row.y, 20f, row.height);
                var del = new Rect(row.xMax - 52f, row.y + 2f, 50f, row.height - 4f);
                var label = new Rect(handle.xMax + 4f, row.y, del.x - handle.xMax - 8f, row.height);

                if (Event.current.type == EventType.Repaint)
                {
                    if (i == dragIndex) EditorGUI.DrawRect(row, new Color(0.3f, 0.55f, 0.95f, 0.25f));
                    // 薄い横3本(ドラッグで並べ替えできる印)
                    var line = new Color(0.62f, 0.62f, 0.62f, 0.55f);
                    for (int k = 0; k < 3; k++)
                        EditorGUI.DrawRect(new Rect(handle.x + 4f, handle.y + 7f + k * 4f, 12f, 1.5f), line);
                }
                EditorGUIUtility.AddCursorRect(handle, MouseCursor.Pan);

                EditorGUI.LabelField(label, entry.displayName + "  →  " + entry.memberPath);

                if (GUI.Button(del, "削除"))
                {
                    DropPinRegistry.Remove(entry);
                    GUIUtility.ExitGUI();
                }

                // ドラッグ開始
                if (Event.current.type == EventType.MouseDown && Event.current.button == 0 && handle.Contains(Event.current.mousePosition))
                {
                    dragIndex = i;
                    dragList = new List<DropPinEntry>(list);
                    GUIUtility.hotControl = id;
                    Event.current.Use();
                }
            }
            EditorGUILayout.EndScrollView();

            if (dragIndex >= 0 && GUIUtility.hotControl == id)
            {
                var e = Event.current;
                if (e.type == EventType.MouseDrag)
                {
                    // マウスの位置に合わせて、つかんでいる行を入れ替える
                    var target = Mathf.Clamp(Mathf.FloorToInt((e.mousePosition.y - listTop) / RowHeight), 0, dragList.Count - 1);
                    if (target != dragIndex)
                    {
                        var moving = dragList[dragIndex];
                        dragList.RemoveAt(dragIndex);
                        dragList.Insert(target, moving);
                        dragIndex = target;
                    }
                    e.Use();
                    Repaint();
                }
                else if (e.type == EventType.MouseUp)
                {
                    var result = dragList;
                    dragIndex = -1;
                    dragList = null;
                    GUIUtility.hotControl = 0;
                    DropPinRegistry.SaveCustomOrder(result); // 並べ替えたらカスタム順に切り替わる
                    e.Use();
                    Repaint();
                }
            }
        }

        private void StartLearning(EditorWindow w)
        {
            var candidates = DropPinRegistry.Collect(w);
            if (candidates.Count == 0)
            {
                message = "このツールには、アバターを入れられる空欄(GameObject / コンポーネント型)が見つかりませんでした。";
                return;
            }

            target = w;
            before = candidates.ToDictionary(c => c.path, c => c.value);
            pending = null;
            message = null;
            learning = true;
            nextCheck = 0;
        }

        private void OnUpdate()
        {
            if (!learning || EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + 0.25;

            if (target == null)
            {
                learning = false;
                message = "ツールのウィンドウが閉じられました。";
                Repaint();
                return;
            }

            var changed = new List<DropPinCandidate>();
            foreach (var c in DropPinRegistry.Collect(target))
            {
                if (c.value == null) continue;
                UnityEngine.Object old;
                if (!before.TryGetValue(c.path, out old) || old != c.value) changed.Add(c);
            }
            if (changed.Count == 0) return;

            changed = changed.OrderByDescending(c => c.score).ToList();
            if (changed.Count == 1 || changed[0].score > changed[1].score)
            {
                Register(changed[0]);
            }
            else
            {
                learning = false;
                pending = changed;
                Repaint();
            }
        }

        private void Register(DropPinCandidate c)
        {
            DropPinRegistry.AddOrReplace(new DropPinEntry
            {
                displayName = string.IsNullOrWhiteSpace(displayName) ? target.GetType().Name : displayName,
                windowType = target.GetType().FullName,
                memberPath = c.path
            });
            message = "登録しました: " + displayName + "  →  " + c.path +
                (DropPinRegistry.UsesDynamicMenus ? "\n右クリックメニューに追加しました。" : "\n(再コンパイル後に右クリックメニューへ反映されます)");
            learning = false;
            pending = null;
            Repaint();
        }
    }
}
