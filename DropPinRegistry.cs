#if UNITY_EDITOR
// Unity 6000.0.67f1 / Assets/nur_ieren/DropPin/DropPinRegistry.cs
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace nur_ieren
{
    /// <summary>登録済みツール1件。ウィンドウのクラス名と「アバターを入れる空欄」の場所を保存する。</summary>
    [Serializable]
    public class DropPinEntry
    {
        public string displayName;
        public string windowType; // EditorWindow の FullName
        public string memberPath; // 空欄の場所。例: "avatar" / "TargetAvatarDescriptor" / "state.avatar"
        public long createdTicks; // 登録(更新)日時。最新順の並べ替えに使う
    }

    [Serializable]
    internal class DropPinRegistryData
    {
        public List<DropPinEntry> entries = new List<DropPinEntry>();
        public int sortMode; // 0:最新順 1:名前順
    }

    /// <summary>UI の言語(JP / EN)。EditorPrefs に保存される。</summary>
    public static class DropPinLang
    {
        private const string Key = "DropPin.Language";
        private static int cached = -1; // 0:JP 1:EN

        public static bool Japanese
        {
            get
            {
                if (cached < 0) cached = EditorPrefs.GetString(Key, "JP") == "EN" ? 1 : 0;
                return cached == 0;
            }
            set
            {
                cached = value ? 0 : 1;
                EditorPrefs.SetString(Key, value ? "JP" : "EN");
                // 右クリックメニュー等のラベルも切り替える(GUI 描画中を避けて次のタイミングで)
                EditorApplication.delayCall += () => DropPinRegistry.SyncMenus(DropPinRegistry.LoadSorted());
            }
        }

        public static string T(string jp, string en)
        {
            return Japanese ? jp : en;
        }
    }

    /// <summary>学習モードで見つかった「空欄」の候補。</summary>
    public sealed class DropPinCandidate
    {
        public string path;
        public Type type;
        public UnityEngine.Object value;
        public int score;
    }

    /// <summary>
    /// 登録データの保存・読み込みと、リフレクションによる空欄の検出・値の設定。
    /// 特定のツールへの参照は持ちません。
    /// </summary>
    public static class DropPinRegistry
    {
        private const string SavePath = "Assets/nur_ieren/DropPin/DropPinRegistry.json";
        private const string OldSavePath = "Assets/nur_ieren/DropPinRegistry.json"; // 旧配置からの引き継ぎ用
        private const BindingFlags Inst = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        #region 保存・読み込み・並べ替え

        public const int SortLatest = 0, SortName = 1;

        public static string[] SortLabels()
        {
            return new[] { DropPinLang.T("最新順", "Latest"), DropPinLang.T("名前順", "Name") };
        }

        private static DropPinRegistryData LoadData()
        {
            try
            {
                // 旧配置(Assets/nur_ieren 直下)の登録データがあれば引き継ぐ
                if (!File.Exists(SavePath) && File.Exists(OldSavePath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
                    File.Move(OldSavePath, SavePath);
                    if (File.Exists(OldSavePath + ".meta")) File.Delete(OldSavePath + ".meta");
                }
                if (File.Exists(SavePath))
                {
                    var data = JsonUtility.FromJson<DropPinRegistryData>(File.ReadAllText(SavePath));
                    if (data != null)
                    {
                        if (data.entries == null) data.entries = new List<DropPinEntry>();
                        if (data.sortMode != SortName) data.sortMode = SortLatest; // 以前のカスタム順は最新順として扱う
                        return data;
                    }
                }
            }
            catch (Exception e) { Debug.LogWarning("[DropPin] 登録データの読み込みに失敗: " + e.Message); }
            return new DropPinRegistryData();
        }

        private static void SaveData(DropPinRegistryData data)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
                File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DropPin] 登録データの保存に失敗: " + e.Message);
                return;
            }
            SyncMenus(Sorted(data.entries, data.sortMode)); // 右クリックメニューの並びも同じ順にする
        }

        /// <summary>保存されている並びのまま返す。</summary>
        public static List<DropPinEntry> Load()
        {
            return LoadData().entries;
        }

        public static int SortMode
        {
            get { return LoadData().sortMode; }
            set
            {
                var data = LoadData();
                if (data.sortMode == value) return;
                data.sortMode = value;
                SaveData(data);
            }
        }

        public static List<DropPinEntry> Sorted(List<DropPinEntry> list, int mode)
        {
            switch (mode)
            {
                case SortLatest: return list.OrderByDescending(e => e.createdTicks).ToList();
                case SortName: return list.OrderBy(e => e.displayName ?? "", StringComparer.CurrentCultureIgnoreCase).ToList();
                default: return list.OrderByDescending(e => e.createdTicks).ToList();
            }
        }

        /// <summary>現在の並べ替え方法で並べた登録済み一覧。</summary>
        public static List<DropPinEntry> LoadSorted()
        {
            var data = LoadData();
            return Sorted(data.entries, data.sortMode);
        }

        /// <summary>同じツール(ウィンドウ型)は1件だけ保持し、再登録で上書きする(位置は維持)。</summary>
        public static void AddOrReplace(DropPinEntry entry)
        {
            var data = LoadData();
            entry.createdTicks = DateTime.Now.Ticks;
            var i = data.entries.FindIndex(e => e.windowType == entry.windowType);
            if (i >= 0) data.entries[i] = entry;
            else data.entries.Add(entry);
            SaveData(data);
        }

        public static void Remove(DropPinEntry entry)
        {
            var data = LoadData();
            data.entries.RemoveAll(e => e.windowType == entry.windowType);
            SaveData(data);
        }

        #endregion

        #region 右クリックメニューの自動生成

        private const string MenuFilePath = "Assets/nur_ieren/DropPin/DropPinMenus.generated.cs";

        [InitializeOnLoadMethod]
        private static void SyncOnLoad()
        {
            EditorApplication.delayCall += () => SyncMenus(LoadSorted());
        }

        // 生成コードの文字列リテラル用エスケープ。改行等の制御文字が含まれても
        // 生成コードが壊れないよう、JSON を手編集した場合も含めて全てエスケープする
        private static string Esc(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (var ch in s)
            {
                switch (ch)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (ch < ' ') sb.Append("\\u").Append(((int)ch).ToString("x4"));
                        else sb.Append(ch);
                        break;
                }
            }
            return sb.ToString();
        }

        // MenuItem のパスで特別な意味を持つ文字(/ % # & _)を無害な文字に置き換える
        private static string MenuLabel(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) name = "(no name)";
            foreach (var ch in new[] { '/', '\\', '%', '#', '&', '_' })
                name = name.Replace(ch, '-');
            // 改行等の制御文字もメニューパスに入らないよう置き換える
            var sb = new StringBuilder(name.Length);
            foreach (var ch in name) sb.Append(char.IsControl(ch) ? '-' : ch);
            return sb.ToString().Trim();
        }

        // 表示名が登録用項目(「＋ ツールを登録...」/ "+ Register tool...")と同名でも
        // メニューパスが衝突しないよう、重複回避の使用済み集合に登録用ラベルを含める
        private static HashSet<string> NewUsedLabels()
        {
            return new HashSet<string>
            {
                MenuLabel("＋ ツールを登録..."),
                MenuLabel("+ Register tool...")
            };
        }

        /// <summary>動的メニューで追加できていれば true(再コンパイルなし)。</summary>
        public static bool UsesDynamicMenus { get; private set; }

        private static readonly List<string> dynamicPaths = new List<string>();
        private const BindingFlags StaticAny = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>
        /// 右クリックメニューを登録内容に合わせて更新する。
        /// まず Unity 内部の Menu.AddMenuItem で動的に追加(再コンパイル不要)し、
        /// 使えない場合だけスクリプト生成にフォールバックする。
        /// </summary>
        public static void SyncMenus(List<DropPinEntry> entries)
        {
            UsesDynamicMenus = TrySyncDynamic(entries);
            // 動的に追加できたときは、生成スクリプト側の項目が重複しないよう空にする
            WriteGeneratedMenus(UsesDynamicMenus ? new List<DropPinEntry>() : entries, !UsesDynamicMenus);
        }

        private static void RemoveDynamic(MethodInfo remove)
        {
            foreach (var path in dynamicPaths)
            {
                try { remove.Invoke(null, new object[] { path }); } catch { }
            }
            dynamicPaths.Clear();
        }

        /// <summary>登録ウィンドウを開く項目(右クリックの DropPin 内は言語に合わせたラベル、nur_ieren メニューは「DropPin」固定)。</summary>
        private static void AddRegisterItems(MethodInfo add)
        {
            Action open = () => DropPinRegisterWindow.Open();
            Func<bool> always = () => true;

            var contextPath = "GameObject/DropPin/" + DropPinLang.T("＋ ツールを登録...", "+ Register tool...");
            var menuPath = "nur_ieren/DropPin";

            add.Invoke(null, new object[] { contextPath, "", false, -900, open, always });
            dynamicPaths.Add(contextPath);
            // nur_ieren メニューをアルファベット順にするための priority（生成スクリプト経路と揃える）
            add.Invoke(null, new object[] { menuPath, "", false, 1031, open, always });
            dynamicPaths.Add(menuPath);
        }

        private static bool TrySyncDynamic(List<DropPinEntry> entries)
        {
            MethodInfo remove = null;
            try
            {
                var menuType = typeof(Menu);
                var add = menuType.GetMethods(StaticAny).FirstOrDefault(m => m.Name == "AddMenuItem" && m.GetParameters().Length == 6);
                remove = menuType.GetMethod("RemoveMenuItem", StaticAny, null, new[] { typeof(string) }, null);
                if (add == null || remove == null) return false;

                // 期待するシグネチャ: (string, string, bool, int, Action, Func<bool>)
                var ps = add.GetParameters();
                if (ps[0].ParameterType != typeof(string) || ps[1].ParameterType != typeof(string) ||
                    ps[2].ParameterType != typeof(bool) || ps[3].ParameterType != typeof(int) ||
                    ps[4].ParameterType != typeof(Action) || ps[5].ParameterType != typeof(Func<bool>)) return false;

                RemoveDynamic(remove);

                var used = NewUsedLabels();
                for (int i = 0; i < entries.Count; i++)
                {
                    var label = MenuLabel(entries[i].displayName);
                    var unique = label;
                    for (int n = 2; !used.Add(unique); n++) unique = label + " (" + n + ")";

                    var path = "GameObject/DropPin/" + unique;
                    var windowType = entries[i].windowType;
                    Action run = () => DropPinMenuBridge.Run(windowType);
                    Func<bool> canRun = () => DropPinMenuBridge.CanRun();

                    add.Invoke(null, new object[] { path, "", false, -998 + i, run, canRun });
                    dynamicPaths.Add(path);
                }

                AddRegisterItems(add);

                // メニューバー側にも反映させる(なければ次に開いたときに反映される)
                var update = typeof(EditorUtility).GetMethod("Internal_UpdateAllMenus", StaticAny);
                if (update != null) update.Invoke(null, null);
                return true;
            }
            catch
            {
                if (remove != null) RemoveDynamic(remove);
                return false;
            }
        }

        /// <summary>(予備)動的メニューが使えない場合のみ、ツールごとの項目を持つスクリプトを生成する。</summary>
        private static void WriteGeneratedMenus(List<DropPinEntry> entries, bool includeRegister)
        {
            var sb = new StringBuilder();
            sb.Append("// 自動生成ファイル(DropPin)。直接編集しないでください。\n");
            sb.Append("#if UNITY_EDITOR\nusing UnityEditor;\n\n");
            sb.Append("namespace nur_ieren\n{\n");
            sb.Append("    internal static class DropPinGeneratedMenus\n    {\n");

            var used = NewUsedLabels();
            for (int i = 0; i < entries.Count; i++)
            {
                var label = MenuLabel(entries[i].displayName);
                var unique = label;
                for (int n = 2; !used.Add(unique); n++) unique = label + " (" + n + ")";

                sb.Append("        [MenuItem(\"GameObject/DropPin/" + Esc(unique) + "\", false, " + (-998 + i) + ")]\n");
                sb.Append("        private static void Run" + i + "() { DropPinMenuBridge.Run(\"" + Esc(entries[i].windowType) + "\"); }\n\n");
                sb.Append("        [MenuItem(\"GameObject/DropPin/" + Esc(unique) + "\", true)]\n");
                sb.Append("        private static bool Validate" + i + "() { return DropPinMenuBridge.CanRun(); }\n\n");
            }
            if (includeRegister)
            {
                sb.Append("        [MenuItem(\"GameObject/DropPin/" + Esc(DropPinLang.T("＋ ツールを登録...", "+ Register tool...")) + "\", false, -900)]\n");
                sb.Append("        private static void OpenRegisterFromContext() { DropPinRegisterWindow.Open(); }\n\n");
                sb.Append("        [MenuItem(\"nur_ieren/" + Esc("DropPin") + "\", false, 1031)]\n");
                sb.Append("        private static void OpenRegisterFromMenu() { DropPinRegisterWindow.Open(); }\n\n");
            }
            sb.Append("    }\n}\n#endif\n");

            var text = sb.ToString();
            try
            {
                var old = File.Exists(MenuFilePath) ? File.ReadAllText(MenuFilePath) : null;
                if (old == text) return; // 変更がなければ再コンパイルを起こさない

                Directory.CreateDirectory(Path.GetDirectoryName(MenuFilePath));
                File.WriteAllText(MenuFilePath, text, new UTF8Encoding(true));
                AssetDatabase.ImportAsset(MenuFilePath);
            }
            catch (Exception e)
            {
                // 書き込めなくても登録処理全体は中断しない(動的メニューが使える環境では実害なし)
                Debug.LogWarning(DropPinLang.T(
                    "[DropPin] メニュー用スクリプトの書き込みに失敗: ",
                    "[DropPin] Failed to write the menu script: ") + e.Message);
            }
        }

        #endregion

        #region 空欄の検出(学習モード用)

        private static bool IsTarget(Type t)
        {
            return t == typeof(GameObject) || typeof(Component).IsAssignableFrom(t);
        }

        private static bool IsStopType(Type t)
        {
            return t == typeof(object) || t == typeof(EditorWindow) || t == typeof(ScriptableObject) || t == typeof(UnityEngine.Object);
        }

        private static bool CanRecurse(Type t)
        {
            if (!t.IsClass || t.IsArray || t == typeof(string)) return false;
            if (typeof(UnityEngine.Object).IsAssignableFrom(t)) return false;
            if (typeof(IEnumerable).IsAssignableFrom(t) || typeof(Delegate).IsAssignableFrom(t)) return false;
            var ns = t.Namespace ?? "";
            return !(ns.StartsWith("System") || ns.StartsWith("UnityEngine") || ns.StartsWith("UnityEditor") || ns.StartsWith("Unity."));
        }

        /// <summary>ウィンドウ内の GameObject / コンポーネント型の空欄(深さ2まで)を列挙する。</summary>
        public static List<DropPinCandidate> Collect(object root)
        {
            var dict = new Dictionary<string, DropPinCandidate>();
            CollectInternal(root, "", 0, dict);
            return dict.Values.OrderByDescending(c => c.score).ToList();
        }

        private static void CollectInternal(object obj, string prefix, int depth, Dictionary<string, DropPinCandidate> dict)
        {
            if (obj == null || depth > 2) return;

            for (var t = obj.GetType(); t != null && !IsStopType(t); t = t.BaseType)
            {
                foreach (var f in t.GetFields(Inst))
                {
                    if (f.Name.StartsWith("<")) continue; // 自動プロパティの裏フィールドは除外
                    var key = prefix + f.Name;
                    var ft = f.FieldType;

                    if (IsTarget(ft))
                    {
                        if (dict.ContainsKey(key)) continue;
                        UnityEngine.Object v = null;
                        try { v = f.GetValue(obj) as UnityEngine.Object; } catch { }
                        dict[key] = new DropPinCandidate { path = key, type = ft, value = v, score = (f.IsPublic ? 50 : 0) - depth * 10 };
                    }
                    else if (depth < 2 && CanRecurse(ft))
                    {
                        object child = null;
                        try { child = f.GetValue(obj); } catch { }
                        CollectInternal(child, key + ".", depth + 1, dict);
                    }
                }

                foreach (var p in t.GetProperties(Inst))
                {
                    if (p.GetIndexParameters().Length > 0 || !IsTarget(p.PropertyType)) continue;
                    var getter = p.GetGetMethod(true);
                    var setter = p.GetSetMethod(true);
                    if (getter == null || setter == null) continue;

                    var key = prefix + p.Name;
                    if (dict.ContainsKey(key)) continue;
                    UnityEngine.Object v = null;
                    try { v = getter.Invoke(obj, null) as UnityEngine.Object; } catch { }
                    // setter 付きのプロパティは「代入すると読み込み処理が走る」ことが多いので優先
                    dict[key] = new DropPinCandidate
                    {
                        path = key,
                        type = p.PropertyType,
                        value = v,
                        score = 100 + (getter.IsPublic && setter.IsPublic ? 50 : 0) - depth * 10
                    };
                }
            }
        }

        #endregion

        #region 空欄への代入

        private static FieldInfo FindField(Type t, string name)
        {
            for (; t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Inst);
                if (f != null) return f;
            }
            return null;
        }

        private static PropertyInfo FindProperty(Type t, string name)
        {
            for (; t != null; t = t.BaseType)
            {
                var p = t.GetProperty(name, Inst);
                if (p != null) return p;
            }
            return null;
        }

        private static bool Locate(object root, string path, out object parent, out FieldInfo field, out PropertyInfo prop, out Type memberType, out string error)
        {
            parent = root; field = null; prop = null; memberType = null; error = null;
            var names = (path ?? "").Split('.');

            for (int i = 0; i < names.Length; i++)
            {
                var f = FindField(parent.GetType(), names[i]);
                var p = f == null ? FindProperty(parent.GetType(), names[i]) : null;
                if (f == null && p == null) { error = "「" + names[i] + "」が見つかりません。"; return false; }

                if (i == names.Length - 1)
                {
                    field = f; prop = p;
                    memberType = f != null ? f.FieldType : p.PropertyType;
                    return true;
                }

                var next = f != null ? f.GetValue(parent) : p.GetValue(parent);
                if (next == null) { error = "「" + names[i] + "」がまだ初期化されていません。"; return false; }
                parent = next;
            }
            error = "空欄の場所が空です。";
            return false;
        }

        private static GameObject FindAvatarRoot(GameObject selected)
        {
            for (var t = selected.transform; t != null; t = t.parent)
            {
                foreach (var c in t.GetComponents<Component>())
                {
                    if (c == null) continue;
                    var n = c.GetType().Name;
                    if (n == "VRCAvatarDescriptor" || n == "VRC_AvatarDescriptor") return t.gameObject;
                }
            }
            return selected;
        }

        private static UnityEngine.Object ResolveValue(Type memberType, GameObject selected)
        {
            var root = FindAvatarRoot(selected);
            if (memberType == typeof(GameObject)) return root;
            if (memberType == typeof(Transform) || memberType == typeof(Component)) return root.transform;

            if (typeof(Component).IsAssignableFrom(memberType))
            {
                for (var t = selected.transform; t != null; t = t.parent)
                {
                    var c = t.GetComponent(memberType);
                    if (c != null) return c;
                }
                return root.GetComponentInChildren(memberType, true);
            }
            return null;
        }

        private static bool TrySet(EditorWindow window, string path, GameObject selected, out string error)
        {
            if (!Locate(window, path, out var parent, out var field, out var prop, out var memberType, out error)) return false;

            var value = ResolveValue(memberType, selected);
            if (value == null)
            {
                error = "選択したアバターに「" + memberType.Name + "」が見つかりませんでした。";
                return false;
            }

            if (field != null) field.SetValue(parent, value);
            else prop.SetValue(parent, value);
            return true;
        }

        #endregion

        #region 起動

        private static Type FindType(string fullName)
        {
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = asm.GetTypes(); }
                catch (ReflectionTypeLoadException e) { types = e.Types.Where(x => x != null).ToArray(); }

                var found = types.FirstOrDefault(x => x.FullName == fullName && typeof(EditorWindow).IsAssignableFrom(x));
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>登録済みツールを開き、保存した空欄に選択中のアバターを入れる。</summary>
        public static void Launch(DropPinEntry entry, GameObject selected)
        {
            if (selected == null) return;

            var windowType = FindType(entry.windowType);
            if (windowType == null)
            {
                EditorUtility.DisplayDialog("DropPin", DropPinLang.T("「" + entry.displayName + "」のウィンドウが見つかりません。導入されているか確認してください。", "Window for \"" + entry.displayName + "\" was not found. Make sure it is installed."), "OK");
                return;
            }

            var window = EditorWindow.GetWindow(windowType);
            window.Show();
            window.Focus();

            // ツール側の初期化(OnEnable / 初回 OnGUI)を待ってから代入する
            EditorApplication.delayCall += () =>
            {
                if (window == null) return;
                string error;
                try
                {
                    if (!TrySet(window, entry.memberPath, selected, out error))
                        EditorUtility.DisplayDialog("DropPin", DropPinLang.T("「" + entry.displayName + "」にアバターを入れられませんでした。\n", "Could not put the avatar into \"" + entry.displayName + "\".\n") + error, "OK");
                }
                catch (Exception e)
                {
                    EditorUtility.DisplayDialog("DropPin", DropPinLang.T("「" + entry.displayName + "」への代入中にエラーが出ました。\n", "An error occurred while setting the avatar for \"" + entry.displayName + "\".\n") + e.Message, "OK");
                }
                window.Repaint();
            };
        }

        #endregion
    }
}
#endif
