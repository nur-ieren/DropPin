#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace nur_ieren
{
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
                EditorUtility.DisplayDialog("DropPin", DropPinLang.T("登録データが見つかりませんでした。", "Registration data was not found."), "OK");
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
        // メニュー項目は DropPinRegistry が動的に追加する
        public static void Open()
        {
            var w = GetWindow<DropPinRegisterWindow>("DropPin");
            w.minSize = new Vector2(400f, 320f);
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
            // 除外するのは DropPin 自身の登録ウィンドウだけ。
            // nur_ieren 名前空間の自作ツール（Armatch / Defaulter / lilTune 等）も登録できるようにする
            return t != typeof(DropPinRegisterWindow);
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
            // 上段: 左に更新ボタン(短め)、右端に言語切り替え
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(DropPinLang.T("一覧を更新", "Refresh"), GUILayout.Width(90))) RefreshWindows();
                GUILayout.FlexibleSpace();
                var lang = GUILayout.Toolbar(DropPinLang.Japanese ? 1 : 0, new[] { "EN", "JP" }, GUILayout.Width(70));
                if ((lang == 1) != DropPinLang.Japanese) DropPinLang.Japanese = lang == 1;
            }

            if (windows.Count == 0)
            {
                EditorGUILayout.HelpBox(DropPinLang.T("登録できるツールのウィンドウが開かれていません。", "No tool windows are open to register."), MessageType.Warning);
            }
            else
            {
                using (new EditorGUI.DisabledScope(learning))
                {
                    var newIndex = EditorGUILayout.Popup(DropPinLang.T("ツール", "Tool"), Mathf.Max(index, 0), labels);
                    if (newIndex != index || string.IsNullOrEmpty(displayName))
                    {
                        index = newIndex;
                        displayName = windows[index].titleContent.text;
                    }
                    displayName = EditorGUILayout.TextField(DropPinLang.T("表示名", "Display name"), displayName);

                    if (GUILayout.Button(DropPinLang.T("学習開始", "Start learning"), GUILayout.Height(28))) StartLearning(windows[index]);
                }
            }

            if (learning)
            {
                string targetName = target != null ? target.titleContent.text : "(closed)";
                EditorGUILayout.HelpBox(DropPinLang.T(
                    "学習中: 「" + targetName + "」の空欄にアバターをドラッグ&ドロップしてください。",
                    "Learning: drag & drop the avatar into the field of \"" + targetName + "\"."), MessageType.None);
                if (GUILayout.Button(DropPinLang.T("キャンセル", "Cancel"))) { learning = false; message = DropPinLang.T("キャンセルしました。", "Cancelled."); }
            }

            if (pending != null && pending.Count > 0)
            {
                EditorGUILayout.LabelField(DropPinLang.T("候補が複数見つかりました。アバターを入れた空欄を選んでください:", "Multiple candidates found. Select the field you put the avatar in:"), EditorStyles.wordWrappedLabel);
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

        // ---- 登録済みリスト ----
        private void DrawRegisteredList()
        {
            // 見出し行: 左に「登録済み」、右端に並べ替えのプルダウン(最新順 / 名前順)
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(DropPinLang.T("登録済み", "Registered"), EditorStyles.boldLabel);
                GUILayout.FlexibleSpace();
                var mode = DropPinRegistry.SortMode;
                var newMode = EditorGUILayout.Popup(mode, DropPinRegistry.SortLabels(), GUILayout.Width(100));
                if (newMode != mode) DropPinRegistry.SortMode = newMode;
            }

            scroll = EditorGUILayout.BeginScrollView(scroll);
            foreach (var entry in DropPinRegistry.LoadSorted())
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(entry.displayName + "  →  " + entry.memberPath);
                    if (GUILayout.Button(DropPinLang.T("削除", "Delete"), GUILayout.Width(50)))
                    {
                        DropPinRegistry.Remove(entry);
                        GUIUtility.ExitGUI();
                    }
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private void StartLearning(EditorWindow w)
        {
            var candidates = DropPinRegistry.Collect(w);
            if (candidates.Count == 0)
            {
                message = DropPinLang.T(
                    "このツールには、アバターを入れられる空欄(GameObject / コンポーネント型)が見つかりませんでした。",
                    "No field that can hold an avatar (GameObject / component type) was found in this tool.");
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
                message = DropPinLang.T("ツールのウィンドウが閉じられました。", "The tool window was closed.");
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
            if (target == null)
            {
                learning = false;
                pending = null;
                message = DropPinLang.T("ツールのウィンドウが閉じられました。", "The tool window was closed.");
                Repaint();
                return;
            }

            // 表示名が空白の場合はウィンドウ型名で保存されるため、完了メッセージも保存名に合わせる
            var savedName = string.IsNullOrWhiteSpace(displayName) ? target.GetType().Name : displayName;
            DropPinRegistry.AddOrReplace(new DropPinEntry
            {
                displayName = savedName,
                windowType = target.GetType().FullName,
                memberPath = c.path
            });
            message = DropPinLang.T("登録しました: ", "Registered: ") + savedName + "  →  " + c.path +
                (DropPinRegistry.UsesDynamicMenus
                    ? DropPinLang.T("\n右クリックメニューに追加しました。", "\nAdded to the right-click menu.")
                    : DropPinLang.T("\n(再コンパイル後に右クリックメニューへ反映されます)", "\n(Will appear in the right-click menu after recompiling.)"));
            learning = false;
            pending = null;
            Repaint();
        }
    }
}
#endif
