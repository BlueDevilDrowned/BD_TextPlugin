using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class TextModuleScriptCreator
{
    private const string DefaultModuleFolder = "Assets/TextTimelineModules";

    [MenuItem("Assets/Create/Text Timeline/Wait Effect Module", priority = 79)]
    public static void CreateWaitFromAssetMenu()
    {
        CreateFromWindow(TextTrackGroup.WaitEffect);
    }

    [MenuItem("Assets/Create/Text Timeline/Enter Effect Module", priority = 80)]
    public static void CreateEnterFromAssetMenu()
    {
        CreateFromWindow(TextTrackGroup.EnterEffect);
    }

    [MenuItem("Assets/Create/Text Timeline/Normal Effect Module", priority = 81)]
    public static void CreateNormalFromAssetMenu()
    {
        CreateFromWindow(TextTrackGroup.NormalEffect);
    }

    [MenuItem("Assets/Create/Text Timeline/Exit Effect Module", priority = 82)]
    public static void CreateExitFromAssetMenu()
    {
        CreateFromWindow(TextTrackGroup.ExitEffect);
    }

    [MenuItem("Assets/Create/Text Timeline/Style Module", priority = 83)]
    public static void CreateStyleFromAssetMenu()
    {
        CreateFromWindow(TextTrackGroup.Style);
    }

    public static void CreateFromWindow(TextTrackGroup group)
    {
        string folder = GetSelectedFolderPath();
        string path = EditorUtility.SaveFilePanelInProject(
            $"Create {GetGroupTitle(group)} Module",
            $"New{GetFileNamePrefix(group)}Module",
            "cs",
            "Enter module script name",
            folder);

        if (string.IsNullOrEmpty(path))
            return;

        string scriptName = Path.GetFileNameWithoutExtension(path);
        if (string.IsNullOrWhiteSpace(scriptName))
            return;

        string content = BuildTemplate(group, scriptName);
        File.WriteAllText(path, content, new UTF8Encoding(false));
        AssetDatabase.Refresh();

        Object script = AssetDatabase.LoadAssetAtPath<Object>(path);
        if (script != null)
        {
            Selection.activeObject = script;
            EditorGUIUtility.PingObject(script);
        }
    }

    private static string BuildTemplate(TextTrackGroup group, string scriptName)
    {
        string methods = group switch
        {
            TextTrackGroup.WaitEffect => @"    public float Delay = 0.05f;
    private float time;

    public override void OnWaitUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        time += timer;

        if (time < Delay)
            return;

        time = 0f;
        player.WaitUpdateExit();
    }
",
            TextTrackGroup.EnterEffect => @"    public float Duration = 0.25f;

    public override void OnEnterUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        // Call this when the current character has finished entering.
        player.EnterUpdateExit();
    }
",
            TextTrackGroup.NormalEffect => @"    public override void OnEnter(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
    }

    public override void OnUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
    }

    public override void OnExit(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
    }
",
            TextTrackGroup.ExitEffect => @"    public float Duration = 0.25f;

    public override void OnEndUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        // Call this when the whole text exit has finished.
        player.End();
    }
",
            TextTrackGroup.Style => @"    public Color Color = Color.white;

    public override void OnStyle(TextPlayer player, TextMeshProUGUI text)
    {
        player.ColorSet(Start, Length, Color);
    }
",
            _ => string.Empty
        };

        return $@"using TMPro;
using UnityEngine;

[System.Serializable]
public class {scriptName} : TextModule
{{
{methods}}}
";
    }

    private static string GetFileNamePrefix(TextTrackGroup group)
    {
        return group switch
        {
            TextTrackGroup.WaitEffect => "WaitEffect",
            TextTrackGroup.EnterEffect => "EnterEffect",
            TextTrackGroup.NormalEffect => "NormalEffect",
            TextTrackGroup.ExitEffect => "ExitEffect",
            TextTrackGroup.Style => "Style",
            _ => "Text"
        };
    }

    private static string GetGroupTitle(TextTrackGroup group)
    {
        return group switch
        {
            TextTrackGroup.WaitEffect => "Wait Effect",
            TextTrackGroup.EnterEffect => "Enter Effect",
            TextTrackGroup.NormalEffect => "Normal Effect",
            TextTrackGroup.ExitEffect => "Exit Effect",
            TextTrackGroup.Style => "Style",
            _ => group.ToString()
        };
    }

    private static string GetSelectedFolderPath()
    {
        if (Selection.activeObject == null)
            return DefaultModuleFolder;

        string path = AssetDatabase.GetAssetPath(Selection.activeObject);
        if (string.IsNullOrEmpty(path))
            return DefaultModuleFolder;

        if (File.Exists(path))
            path = Path.GetDirectoryName(path)?.Replace("\\", "/");

        return string.IsNullOrEmpty(path) ? DefaultModuleFolder : path;
    }
}
