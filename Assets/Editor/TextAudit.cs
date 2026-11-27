using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Finds UI texts that do not fit their box on phones and tablets, and fixes them.
///   Unity -batchmode -nographics -quit -projectPath . -executeMethod TextAudit.Run   (report: Builds/text-audit.tsv)
///   Unity -batchmode -nographics -quit -projectPath . -executeMethod TextAudit.Fix   (fix, save scenes, report again)
/// Each root canvas is laid out at the size it gets on the screens below, and every Text (active or not) is
/// measured in every language with Unity's text generator. Texts set from code are checked with their placeholder.
/// </summary>
public static class TextAudit
{
    static readonly (string name, int w, int h)[] Screens = { ("phone 20:9", 2400, 1080), ("tablet 4:3", 2048, 1536) };
    static readonly string[] Languages = { "EN", "DE", "VN" };
    const float Tolerance = 0.5f;
    const string Report = "Builds/text-audit.tsv";

    public class Problem
    {
        public string screen, scene, path, lang, kind, font, size, text;
        public GlobalObjectId id;
        public Rect box;
        public float need;
        public bool singleLine, inScrollContent;
    }

    public static void Run()
    {
        WriteReport(Collect());
        EditorApplication.Exit(0);
    }

    public static void Fix()
    {
        var problems = Collect();
        var byScene = problems.GroupBy(p => p.scene);
        int fixedCount = 0;
        foreach (var group in byScene)
        {
            string scenePath = EditorBuildSettings.scenes.First(s => Path.GetFileNameWithoutExtension(s.path) == group.Key).path;
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single); // fresh copy, no audit changes
            var done = new HashSet<GlobalObjectId>();
            foreach (var p in group)
            {
                if (!done.Add(p.id)) continue;
                var text = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(p.id) as Text;
                if (!text) { Debug.LogWarning("[TextAudit] not found: " + p.path); continue; }
                var all = group.Where(q => q.id.Equals(p.id)).ToList();
                string how = ApplyFix(text, all);
                Debug.Log($"[TextAudit] {p.scene} {p.path}: {how}");
                fixedCount++;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        Debug.Log($"[TextAudit] fixed {fixedCount} texts");
        WriteReport(Collect());
        EditorApplication.Exit(0);
    }

    static string ApplyFix(Text text, List<Problem> problems)
    {
        Undo.RecordObject(text, "fix text");
        // Long text in a scroll view: let the content grow with the text.
        if (problems.Any(p => p.inScrollContent))
        {
            var content = (RectTransform)text.transform.parent;
            var textRt = text.rectTransform;
            int top = Mathf.RoundToInt(-(textRt.offsetMax.y)), bottom = Mathf.RoundToInt(textRt.offsetMin.y);
            var group = content.GetComponent<VerticalLayoutGroup>();
            if (!group) group = content.gameObject.AddComponent<VerticalLayoutGroup>();
            group.padding = new RectOffset(Mathf.RoundToInt(textRt.offsetMin.x), Mathf.RoundToInt(-textRt.offsetMax.x), top, bottom);
            group.childControlWidth = true; group.childControlHeight = true;
            group.childForceExpandWidth = true; group.childForceExpandHeight = false;
            var fitter = content.GetComponent<ContentSizeFitter>();
            if (!fitter) fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            EditorUtility.SetDirty(content.gameObject);
            return "scroll content now sizes to the text";
        }
        // One line that is only a little taller than its box: draw it anyway (it stays centred).
        if (problems.All(p => p.singleLine && p.kind.StartsWith("too tall")))
        {
            text.verticalOverflow = VerticalWrapMode.Overflow;
            EditorUtility.SetDirty(text);
            return "single line: vertical overflow allowed";
        }
        // Everything else: shrink the font only as much as needed.
        int max = text.resizeTextForBestFit ? text.resizeTextMaxSize : text.fontSize;
        text.resizeTextForBestFit = true;
        text.resizeTextMaxSize = max;
        text.resizeTextMinSize = Mathf.Max(8, Mathf.FloorToInt(max * 0.6f));
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        EditorUtility.SetDirty(text);
        return $"best fit {text.resizeTextMinSize}..{max}";
    }


    // Texts that code fills in: (component type, field) -> text IDs it can show, with an optional suffix (e.g. a number).
    static Dictionary<string, (int[] ids, string suffix)> Dynamic;

    static Dictionary<string, (int[] ids, string suffix)> BuildDynamicTable()
    {
        int[] Range(int from, int to, int step = 1) { var l = new List<int>(); for (int i = from; i <= to; i += step) l.Add(i); return l.ToArray(); }
        var gc = File.ReadAllText("Assets/Scripts/GameController.cs");
        var titles = new List<int>(); var messages = new List<int>();
        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(gc,
                     @"Show(?:Info|YesNo)Dialog\(Localization\.GetText\((\d+)\),\s*Localization\.GetText\((\d+)\)"))
        { titles.Add(int.Parse(m.Groups[1].Value)); messages.Add(int.Parse(m.Groups[2].Value)); }
        int[] skillNames = { 1182, 1190, 1196, 1200, 1204, 1209, 1214, 1219, 1225, 1230, 1236, 1240, 1245, 1250, 1255, 1259, 1264, 1269, 1274 };
        int[] skillDescriptions = { 1184, 1192, 1197, 1201, 1206, 1210, 1215, 1221, 1226, 1232, 1237, 1242, 1246, 1251, 1256, 1261, 1266, 1271, 1276 };
        int[] effectTitles = { 1187, 1198, 1212, 1217, 1223, 1228, 1234, 1248, 1253, 1278 };
        return new Dictionary<string, (int[], string)>
        {
            ["GameController.infoDialogTitle"] = (titles.Distinct().ToArray(), ""),
            ["GameController.infoDialogMessage"] = (messages.Distinct().ToArray(), ""),
            ["GameController.yesnoDialogTitle"] = (titles.Distinct().ToArray(), ""),
            ["GameController.yesnoDialogMessage"] = (messages.Distinct().ToArray(), ""),
            ["BookScreenController.bookTitle"] = (new[] { 1363, 1364, 1367, 1368 }, ""),
            ["BookScreenController.bookContent"] = (new[] { 1375, 1377, 1379, 1381 }, ""),
            ["CharacterMonitor.charname"] = (Range(3000, 3034), ""),
            ["PlayerMonitor.charname"] = (new[] { 3012 }, ""), // the player, "Sinjid"
            ["CombatActionButtonController.skillname"] = (skillNames, ""),
            ["ItemDescriptionPanelController.itemname"] = (Range(3100, 3262, 2), ""),
            ["ItemDescriptionPanelController.descriptiontext"] = (Range(3101, 3263, 2), ""),
            ["SkillTreeButtonController.descriptionTitle"] = (skillNames, ""),
            ["SkillTreeButtonController.description"] = (skillDescriptions, ""),
            ["SkillTreeButtonController.effectTitle"] = (effectTitles, ""),
            ["CombatEndScreenController.title"] = (new[] { 2153, 2251 }, ""),
            ["CombatEndScreenController.expgained"] = (new[] { 2157 }, "99999"),
            ["CombatController.expGain"] = (new[] { 2133 }, "99999"),
            ["FoodScreenController.gold"] = (new[] { 1296 }, "99999"),
            ["PotionScreenController.gold"] = (new[] { 1296 }, "99999"),
            ["RestScreenController.gold"] = (new[] { 1296 }, "99999"),
            ["HealScreenController.gold"] = (new[] { 1296 }, "99999"),
        };
    }

    // Which code fields point at each Text in the open scene.
    static Dictionary<Text, List<string>> FieldBindings()
    {
        var map = new Dictionary<Text, List<string>>();
        foreach (var mb in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
        {
            if (!mb || EditorUtility.IsPersistent(mb) || mb is Graphic) continue;
            var so = new SerializedObject(mb);
            var it = so.GetIterator();
            while (it.NextVisible(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is Text t)
                {
                    if (!map.TryGetValue(t, out var l)) map[t] = l = new List<string>();
                    l.Add(mb.GetType().Name + "." + it.name);
                }
        }
        return map;
    }


    /// Pairs of graphics that are close together at the design size (600x460) but move apart on a wide phone.
    public static void Layout()
    {
        var rows = new List<string> { "scene\tscreen\ta\tb\tshift" };
        foreach (var scenePath in EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path))
            foreach (var p in DriftPairs(scenePath))
                rows.Add($"{Path.GetFileNameWithoutExtension(scenePath)}\t{p.screen}\t{p.a}\t{p.b}\t{p.shift:0}");
        File.WriteAllLines("Builds/layout-audit.tsv", rows, new UTF8Encoding(false));
        Debug.Log($"[TextAudit] {rows.Count - 1} layout pairs written to Builds/layout-audit.tsv");
        EditorApplication.Exit(0);
    }

    // Canvas-space rects of all visible graphics, keyed "screen|path" (screen = first child of the root canvas).
    static Dictionary<string, Rect> Snapshot(string scenePath, int sw, int sh)
    {
        var result = new Dictionary<string, Rect>();
        var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        foreach (var root in scene.GetRootGameObjects())
        foreach (var canvas in root.GetComponentsInChildren<Canvas>(true).Where(c => c.isRootCanvas))
        {
            PrepareCanvas(canvas, sw, sh);
            var croot = (RectTransform)canvas.transform;
            foreach (var g in canvas.GetComponentsInChildren<Graphic>(true))
            {
                if (g.transform == croot || g.transform.parent == null) continue;
                var t = g.transform; while (t.parent != croot && t.parent != null) t = t.parent;
                var corners = new Vector3[4]; g.rectTransform.GetWorldCorners(corners);
                Vector2 min = croot.InverseTransformPoint(corners[0]), max = croot.InverseTransformPoint(corners[2]);
                string key = t.name + "|" + PathOf(g.transform).Substring(PathOf(t).Length).TrimStart('/');
                if (string.IsNullOrEmpty(key.Split('|')[1])) key += t.name;
                result[key + "#" + g.GetType().Name] = new Rect(min, max - min);
            }
        }
        return result;
    }


    /// Keeps the design layout (600x460) on wide screens for the UI parts that drift apart (see Layout()).
    /// Full-screen menus get an AspectRatioFitter; other parts keep their background, and their non-stretched
    /// children are anchored to the centre at their design position.
    public static void FixLayout()
    {
        foreach (var scenePath in EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path))
        {
            var drifting = DriftingScreens(scenePath);
            if (drifting.Count == 0) continue;

            // Design-size positions of the children of the parts that are not full-screen.
            var design = new Dictionary<GlobalObjectId, (float x, float w)>();
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var targets = TopLevel(scene).Where(t => drifting.Contains(t.name)).ToList();
            var ids = targets.SelectMany(t => t.Cast<Transform>()).ToDictionary(c => c, c => GlobalObjectId.GetGlobalObjectIdSlow(c));
            foreach (var canvas in targets.Select(t => t.GetComponentInParent<Canvas>(true).rootCanvas).Distinct()) PrepareCanvas(canvas, 600, 460);
            foreach (var t in targets.Where(t => !FullScreen((RectTransform)t)))
                foreach (RectTransform c in t)
                    if (Mathf.Approximately(c.anchorMin.x, c.anchorMax.x))
                    {
                        Rect pr = ((RectTransform)t).rect, cr = c.rect;
                        float centre = c.localPosition.x + (0.5f - c.pivot.x) * cr.width - (pr.center.x);
                        design[ids[c]] = (centre, cr.width);
                    }

            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single); // fresh copy
            foreach (var t in TopLevel(scene).Where(t => drifting.Contains(t.name)))
            {
                var rt = (RectTransform)t;
                if (FullScreen(rt))
                {
                    var fitter = rt.GetComponent<AspectRatioFitter>();
                    if (!fitter) fitter = rt.gameObject.AddComponent<AspectRatioFitter>();
                    fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                    fitter.aspectRatio = 600f / 460f;
                    Debug.Log($"[TextAudit] {scene.name}/{t.name}: kept at the 600:460 design shape");
                }
                else
                {
                    foreach (RectTransform c in t)
                    {
                        if (!design.TryGetValue(GlobalObjectId.GetGlobalObjectIdSlow(c), out var d)) continue;
                        Vector2 size = c.sizeDelta, pos = c.anchoredPosition;
                        c.anchorMin = new Vector2(0.5f, c.anchorMin.y);
                        c.anchorMax = new Vector2(0.5f, c.anchorMax.y);
                        c.sizeDelta = new Vector2(d.w, size.y);
                        c.anchoredPosition = new Vector2(d.x - (0.5f - c.pivot.x) * d.w, pos.y);
                        EditorUtility.SetDirty(c);
                    }
                    Debug.Log($"[TextAudit] {scene.name}/{t.name}: children anchored to the centre at their design position");
                }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        Layout();
    }


    // Parts of the UI that belong to the real screen edges, not to the 600x460 design area.
    static readonly HashSet<string> EdgeParts = new HashSet<string>
        { "BottomView", "Minimap", "LeftTouchPad", "InteractButton", "Top", "BottomMenu", "TrainingInfo", "MarkerButton1", "MarkerButton2", "Test" };

    /// Gives every full-screen menu the 600:460 design shape (the only shape the original was made and tested for).
    public static void FitAllMenus()
    {
        foreach (var scenePath in EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path))
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            int added = 0;
            foreach (var t in TopLevel(scene))
            {
                var rt = t as RectTransform;
                if (!rt || EdgeParts.Contains(t.name) || !FullScreen(rt) || rt.GetComponent<AspectRatioFitter>()) continue;
                var fitter = rt.gameObject.AddComponent<AspectRatioFitter>();
                fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                fitter.aspectRatio = 600f / 460f;
                Debug.Log($"[TextAudit] {scene.name}/{t.name}: kept at the 600:460 design shape");
                added++;
            }
            if (added == 0) continue;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        Layout();
    }


    /// Label/value pairs that touch: a right-aligned label whose box ends where a left-aligned value starts
    /// ("Cost:15"). Measured at the design size; moves the value right to leave about one space.
    public static void FixLabelGaps()
    {
        foreach (var scenePath in EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path))
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var texts = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Text>(true)).ToList();
            var ids = texts.ToDictionary(t => t, t => GlobalObjectId.GetGlobalObjectIdSlow(t));
            foreach (var c in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true)).Where(c => c.isRootCanvas))
                PrepareCanvas(c, 600, 460);
            Rect R(Text t) { var w = new Vector3[4]; t.rectTransform.GetWorldCorners(w); return new Rect(w[0], w[2] - w[0]); }
            var shifts = new Dictionary<GlobalObjectId, (float dx, string label, string path)>();
            foreach (var label in texts.Where(t => IsRight(t.alignment)))
            foreach (var value in texts.Where(t => t != label && IsLeft(t.alignment)
                         && (t.transform.parent == label.transform.parent || t.transform.parent == label.transform)))
            {
                Rect a = R(label), b = R(value);
                float gap = b.xMin - a.xMax;
                bool sameRow = Mathf.Abs(a.center.y - b.center.y) < Mathf.Min(a.height, b.height) / 2;
                float want = Mathf.Max(4f, 0.3f * Mathf.Max(label.fontSize, value.fontSize)); // about one space
                if (!sameRow || gap < -3 || gap >= want - 0.5f) continue;
                shifts[ids[value]] = (want - gap, label.text, PathOf(value.transform));
            }

            scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single); // fresh copy
            foreach (var kv in shifts)
            {
                var value = GlobalObjectId.GlobalObjectIdentifierToObjectSlow(kv.Key) as Text;
                if (!value) continue;
                var row = value.transform.parent ? value.transform.parent.GetComponent<HorizontalLayoutGroup>() : null;
                if (row)
                {
                    // the layout group places the children: widen its spacing instead
                    row.spacing += kv.Value.dx;
                    EditorUtility.SetDirty(row);
                    Debug.Log($"[TextAudit] {scene.name} {kv.Value.path}: row spacing +{kv.Value.dx:0.#}, after \"{kv.Value.label}\"");
                    continue;
                }
                value.rectTransform.anchoredPosition += new Vector2(kv.Value.dx, 0);
                EditorUtility.SetDirty(value.rectTransform);
                Debug.Log($"[TextAudit] {scene.name} {kv.Value.path}: moved {kv.Value.dx:0.#} right, after \"{kv.Value.label}\"");
            }
            if (shifts.Count == 0) continue;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        EditorApplication.Exit(0);
    }

    static bool IsRight(TextAnchor a) => a == TextAnchor.UpperRight || a == TextAnchor.MiddleRight || a == TextAnchor.LowerRight;
    static bool IsLeft(TextAnchor a) => a == TextAnchor.UpperLeft || a == TextAnchor.MiddleLeft || a == TextAnchor.LowerLeft;

    static bool FullScreen(RectTransform rt) => rt.anchorMin == Vector2.zero && rt.anchorMax == Vector2.one;

    static IEnumerable<Transform> TopLevel(UnityEngine.SceneManagement.Scene scene) =>
        scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Canvas>(true)).Where(c => c.isRootCanvas)
             .SelectMany(c => c.transform.Cast<Transform>());

    static HashSet<string> DriftingScreens(string scenePath) =>
        new HashSet<string>(DriftPairs(scenePath).Select(p => p.screen));

    static List<(string screen, string a, string b, float shift)> DriftPairs(string scenePath)
    {
        var list = new List<(string, string, string, float)>();
        var reference = Snapshot(scenePath, 600, 460);
        var phone = Snapshot(scenePath, 2400, 1080);
        foreach (var screen in reference.Keys.Select(k => k.Split('|')[0]).Distinct())
        {
            var items = reference.Where(kv => kv.Key.StartsWith(screen + "|") && phone.ContainsKey(kv.Key)).ToList();
            var seen = new HashSet<string>();
            for (int i = 0; i < items.Count; i++)
            for (int j = i + 1; j < items.Count; j++)
            {
                Rect a = items[i].Value, b = items[j].Value;
                if (a.width > 500 || b.width > 500) continue;               // full-screen frames
                var grown = new Rect(a.x - 8, a.y - 8, a.width + 16, a.height + 16);
                if (!grown.Overlaps(b)) continue;                          // only neighbours at the design size
                // all scenes match the canvas height (460), so both layouts use the same units
                Vector2 before = b.center - a.center;
                Vector2 after = phone[items[j].Key].center - phone[items[i].Key].center;
                float shift = (after - before).magnitude;
                if (shift < 3) continue;
                string ka = items[i].Key.Split('|')[1], kb = items[j].Key.Split('|')[1];
                if (seen.Add(ka + kb)) list.Add((screen, ka, kb, shift));
            }
        }
        return list;
    }



    static List<Problem> Collect()
    {
        var langs = Languages.Select(LoadLanguage).ToArray();
        Dynamic = BuildDynamicTable();
        var problems = new List<Problem>();
        foreach (var (screenName, sw, sh) in Screens)
        foreach (var scenePath in EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path))
        {
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            foreach (var root in scene.GetRootGameObjects())
            foreach (var canvas in root.GetComponentsInChildren<Canvas>(true).Where(c => c.isRootCanvas))
            {
                var texts = canvas.GetComponentsInChildren<Text>(true);
                var ids = texts.ToDictionary(t => t, t => GlobalObjectId.GetGlobalObjectIdSlow(t)); // before changing the scene
                var bindings = FieldBindings();
                PrepareCanvas(canvas, sw, sh);
                foreach (var text in texts)
                    Check(text, ids[text], bindings.TryGetValue(text, out var b) ? b : null, langs, screenName, Path.GetFileNameWithoutExtension(scenePath), problems);
            }
        }
        return problems;
    }

    static void WriteReport(List<Problem> problems)
    {
        var rows = new List<string> { "screen\tscene\tpath\tlanguage\tproblem\tfont\tsize\tbox\tneeded\ttext" };
        rows.AddRange(problems.Select(p => string.Join("\t", p.screen, p.scene, p.path, p.lang, p.kind, p.font, p.size,
            $"{p.box.width:0}x{p.box.height:0}", p.need.ToString("0"), p.text)));
        Directory.CreateDirectory("Builds");
        File.WriteAllLines(Report, rows, new UTF8Encoding(false));
        Debug.Log($"[TextAudit] {problems.Count} problems written to {Report}");
    }

    static Dictionary<int, string> LoadLanguage(string lang)
    {
        var d = new Dictionary<int, string>();
        foreach (var f in Directory.GetFiles("Assets/Resources/Texts/" + lang, "*.txt"))
            if (int.TryParse(Path.GetFileNameWithoutExtension(f), out int id))
                d[id] = File.ReadAllText(f);
        return d;
    }

    static void PrepareCanvas(Canvas canvas, int sw, int sh)
    {
        // Canvas size as CanvasScaler (Scale With Screen Size, Match Width Or Height) would make it.
        var scaler = canvas.GetComponent<CanvasScaler>();
        float scale = 1f;
        if (scaler && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
        {
            float lw = Mathf.Log(sw / scaler.referenceResolution.x, 2), lh = Mathf.Log(sh / scaler.referenceResolution.y, 2);
            scale = Mathf.Pow(2, Mathf.Lerp(lw, lh, scaler.matchWidthOrHeight));
        }
        if (scaler) scaler.enabled = false;
        canvas.renderMode = RenderMode.WorldSpace;
        var rt = (RectTransform)canvas.transform;
        rt.localScale = Vector3.one;
        rt.sizeDelta = new Vector2(sw / scale, sh / scale);
        foreach (var t in canvas.GetComponentsInChildren<Transform>(true)) t.gameObject.SetActive(true);
        Canvas.ForceUpdateCanvases();
        foreach (var f in canvas.GetComponentsInChildren<AspectRatioFitter>(true))
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)f.transform);
        foreach (var g in canvas.GetComponentsInChildren<LayoutGroup>(true))
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)g.transform);
        Canvas.ForceUpdateCanvases();
    }

    static void Check(Text text, GlobalObjectId id, List<string> fields, Dictionary<int, string>[] langs, string screen, string scene, List<Problem> problems)
    {
        Rect r = text.rectTransform.rect;
        if (r.width < 1 || r.height < 1) return;
        var parent = text.transform.parent;
        bool inScrollContent = parent && parent.GetComponentInParent<ScrollRect>(true) is ScrollRect sr && sr.content == parent;
        if (inScrollContent && parent.GetComponent<ContentSizeFitter>()) return; // already sized to the text
        if (text.GetComponent<ContentSizeFitter>()) return;

        var candidates = new List<(string lang, string s)>();
        var loc = text.GetComponent<LocalizedText>();
        if (loc)
        {
            int textId = new SerializedObject(loc).FindProperty("id").intValue;
            for (int i = 0; i < langs.Length; i++)
                if (langs[i].TryGetValue(textId, out var s)) candidates.Add((Languages[i], s));
        }
        else
        {
            var dyn = fields?.Where(f => Dynamic.ContainsKey(f)).Select(f => Dynamic[f]).ToList();
            if (dyn != null && dyn.Count > 0)
            {
                foreach (var (ids, suffix) in dyn)
                foreach (var textId in ids)
                    for (int i = 0; i < langs.Length; i++)
                        if (langs[i].TryGetValue(textId, out var s)) candidates.Add((Languages[i] + " #" + textId, s + suffix));
            }
            else candidates.Add(("-", text.text));
        }

        foreach (var (lang, s) in candidates)
        {
            if (string.IsNullOrWhiteSpace(s)) continue;
            var settings = text.GetGenerationSettings(r.size);
            settings.scaleFactor = 1f;
            if (text.resizeTextForBestFit)
            {
                settings.resizeTextForBestFit = false;
                settings.fontSize = text.resizeTextMinSize;
            }
            var gen = new TextGenerator();
            float needH = gen.GetPreferredHeight(s, settings);
            var noWrap = settings; noWrap.horizontalOverflow = HorizontalWrapMode.Overflow;
            float needW = gen.GetPreferredWidth(s, noWrap);
            float longestWord = s.Split(' ', '\n').Where(w => w.Length > 0).Select(w => gen.GetPreferredWidth(w, noWrap)).DefaultIfEmpty(0).Max();
            bool singleLine = !s.TrimEnd().Contains('\n') && needW <= r.width + Tolerance;

            string kind = null;
            float need = 0;
            if (text.horizontalOverflow == HorizontalWrapMode.Overflow && needW > r.width + Tolerance) { kind = "too wide (spills sideways)"; need = needW; }
            else if (text.horizontalOverflow == HorizontalWrapMode.Wrap && longestWord > r.width + Tolerance) { kind = "word wider than box"; need = longestWord; }
            else if (needH > r.height + Tolerance)
            {
                if (text.verticalOverflow == VerticalWrapMode.Overflow && singleLine) continue; // drawn in full, centred
                kind = text.verticalOverflow == VerticalWrapMode.Truncate ? "too tall (lines cut off)" : "too tall (spills out)";
                need = needH;
            }
            if (kind == null) continue;

            problems.Add(new Problem
            {
                screen = screen, scene = scene, path = PathOf(text.transform), lang = lang, kind = kind, id = id, box = r, need = need,
                singleLine = singleLine, inScrollContent = inScrollContent,
                font = text.font ? text.font.name : "-",
                size = text.resizeTextForBestFit ? $"bestfit min {text.resizeTextMinSize}" : text.fontSize.ToString(),
                text = s.Replace("\n", "\\n").Replace("\r", "").Replace("\t", " ").Substring(0, Mathf.Min(60, s.Length)),
            });
        }
    }

    static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (; t != null; t = t.parent) parts.Add(t.name);
        parts.Reverse();
        return string.Join("/", parts);
    }
}
