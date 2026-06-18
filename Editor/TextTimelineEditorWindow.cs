using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public class TextTimelineEditorWindow : EditorWindow
{
    private const float HeaderHeight = 48f;
    private const float ToolbarHeight = 36f;
    private const float RulerHeight = 42f;
    private const float GroupHeaderHeight = 28f;
    private const float TrackHeight = 38f;
    private const float TrackGap = 6f;
    private const float LeftWidth = 174f;
    private const float InspectorWidth = 300f;
    private const float PixelsPerChar = 24f;
    private const float MinClipWidth = 18f;

    private readonly Color background = new(0.105f, 0.112f, 0.13f);
    private readonly Color header = new(0.075f, 0.083f, 0.098f);
    private readonly Color panel = new(0.15f, 0.16f, 0.185f);
    private readonly Color panelAlt = new(0.125f, 0.135f, 0.158f);
    private readonly Color line = new(0.25f, 0.27f, 0.31f);
    private readonly Color selected = new(0.95f, 0.62f, 0.22f);

    private TextConfig config;
    private SerializedObject serializedConfig;
    private SerializedProperty tracksProperty;
    private Vector2 timelineScroll;
    private Vector2 inspectorScroll;
    private GUIStyle headerLabel;
    private GUIStyle smallLabel;
    private GUIStyle groupLabel;
    private GUIStyle buttonStyle;

    private TextModule selectedModule;
    private int selectedTrackIndex = -1;
    private int selectedModuleIndex = -1;
    private int draggingTrackIndex = -1;
    private int draggingModuleIndex = -1;
    private DragMode dragMode;
    private float dragStartMouseX;
    private int dragStart;
    private int dragLength;
    private bool suppressAutoBuild;

    private enum DragMode
    {
        None,
        Move,
        ResizeLeft,
        ResizeRight
    }

    [MenuItem("Tools/Text Timeline/Window")]
    public static void Open()
    {
        GetWindow<TextTimelineEditorWindow>("Text Timeline");
    }

    private void OnEnable()
    {
        minSize = new Vector2(1080f, 600f);
    }

    private void OnGUI()
    {
        EnsureStyles();
        EditorGUI.DrawRect(new Rect(0, 0, position.width, position.height), background);
        DrawHeader();

        if (config == null)
        {
            DrawEmptyState();
            return;
        }

        EnsureSerializedConfig();
        ClampModulesToText();
        UpdateSerializedConfigIfSafe();

        EditorGUI.BeginChangeCheck();
        DrawToolbar();
        DrawBody();
        bool guiChanged = EditorGUI.EndChangeCheck();

        bool applied = serializedConfig.ApplyModifiedProperties();
        if (!suppressAutoBuild && (guiChanged || applied))
            AutoBuildRunActions();
    }

    private void EnsureStyles()
    {
        headerLabel ??= new GUIStyle(EditorStyles.boldLabel)
        {
            normal = { textColor = Color.white },
            fontSize = 18
        };

        smallLabel ??= new GUIStyle(EditorStyles.label)
        {
            normal = { textColor = new Color(0.76f, 0.79f, 0.84f) },
            fontSize = 11,
            clipping = TextClipping.Clip
        };

        groupLabel ??= new GUIStyle(EditorStyles.boldLabel)
        {
            normal = { textColor = new Color(0.88f, 0.91f, 0.96f) },
            fontSize = 12
        };

        buttonStyle ??= new GUIStyle(EditorStyles.miniButton)
        {
            fixedHeight = 24f,
            fontStyle = FontStyle.Bold
        };
    }

    private void DrawHeader()
    {
        EditorGUI.DrawRect(new Rect(0, 0, position.width, HeaderHeight), header);
        GUI.Label(new Rect(18, 11, 220, 26), "Text Timeline", headerLabel);

        TextConfig next = (TextConfig)EditorGUI.ObjectField(new Rect(250, 12, 390, 22), config, typeof(TextConfig), false);
        if (next != config)
        {
            config = next;
            selectedModule = null;
            selectedTrackIndex = -1;
            selectedModuleIndex = -1;
            serializedConfig = null;
        }

        if (GUI.Button(new Rect(position.width - 138, 12, 118, 24), "Create Config", buttonStyle))
            CreateConfigAsset();
    }

    private void DrawEmptyState()
    {
        Rect box = new(position.width * 0.5f - 230f, position.height * 0.5f - 66f, 460f, 132f);
        EditorGUI.DrawRect(box, panel);
        GUI.Label(new Rect(box.x + 24, box.y + 22, box.width - 48, 24), "Select or create a TextConfig", EditorStyles.boldLabel);
        GUI.Label(new Rect(box.x + 24, box.y + 52, box.width - 48, 18), "Track groups and module clips are edited here.", smallLabel);

        if (GUI.Button(new Rect(box.x + 24, box.y + 88, 132, 24), "Create Config", buttonStyle))
            CreateConfigAsset();
    }

    private void EnsureSerializedConfig()
    {
        if (serializedConfig != null && serializedConfig.targetObject == config)
            return;

        config.EnsureDefaultTracks();
        serializedConfig = new SerializedObject(config);
        tracksProperty = serializedConfig.FindProperty("Tracks");
    }

    private void UpdateSerializedConfigIfSafe()
    {
        if (EditorGUIUtility.editingTextField)
            return;

        serializedConfig.Update();
    }

    private void DrawToolbar()
    {
        Rect rect = new(0, HeaderHeight, position.width, ToolbarHeight);
        EditorGUI.DrawRect(rect, new Color(0.115f, 0.125f, 0.148f));

        EditorGUI.PropertyField(new Rect(14, rect.y + 8, 340, 20), serializedConfig.FindProperty("context"), GUIContent.none);
        GUI.Label(new Rect(366, rect.y + 9, 36, 18), "Start", smallLabel);
        EditorGUI.PropertyField(new Rect(404, rect.y + 8, 46, 20), serializedConfig.FindProperty("Start"), GUIContent.none);
        GUI.Label(new Rect(462, rect.y + 9, 46, 18), "Length", smallLabel);
        GUI.Label(new Rect(514, rect.y + 9, 52, 18), GetTextCharCount().ToString(), smallLabel);
        EditorGUI.PropertyField(new Rect(584, rect.y + 8, 88, 20), serializedConfig.FindProperty("IsVisible"), new GUIContent("Visible"));

        GUI.Label(new Rect(position.width - 350, rect.y + 9, 108, 18), "RunMap: Auto", smallLabel);

        if (GUI.Button(new Rect(position.width - 226, rect.y + 7, 96, 24), "New Script", buttonStyle))
            ShowCreateScriptMenu();

        if (GUI.Button(new Rect(position.width - 120, rect.y + 7, 100, 24), "Add Track", buttonStyle))
            ShowAddTrackMenu();
    }

    private void DrawBody()
    {
        Rect timeline = new(0, HeaderHeight + ToolbarHeight, position.width - InspectorWidth, position.height - HeaderHeight - ToolbarHeight);
        Rect inspector = new(position.width - InspectorWidth, HeaderHeight + ToolbarHeight, InspectorWidth, position.height - HeaderHeight - ToolbarHeight);
        DrawTimeline(timeline);
        DrawInspector(inspector);
    }

    private void DrawTimeline(Rect rect)
    {
        Rect left = new(rect.x, rect.y, LeftWidth, rect.height);
        Rect right = new(rect.x + LeftWidth, rect.y, rect.width - LeftWidth, rect.height);
        EditorGUI.DrawRect(left, new Color(0.095f, 0.102f, 0.122f));
        EditorGUI.DrawRect(right, background);

        DrawRuler(new Rect(right.x, right.y, right.width, RulerHeight));

        float contentHeight = GetTimelineContentHeight();
        Rect scrollView = new(right.x, right.y + RulerHeight, right.width, right.height - RulerHeight);
        Rect scrollContent = new(0, 0, Mathf.Max(right.width - 16f, GetTimelineLength() * PixelsPerChar + 160f), contentHeight);

        timelineScroll = GUI.BeginScrollView(scrollView, timelineScroll, scrollContent);
        DrawTrackContent(scrollContent);
        HandleDrag(Event.current);
        GUI.EndScrollView();

        DrawTrackLabels(new Rect(left.x, left.y + RulerHeight, left.width, left.height - RulerHeight), contentHeight);
    }

    private void DrawRuler(Rect rect)
    {
        EditorGUI.DrawRect(rect, new Color(0.13f, 0.142f, 0.17f));
        string text = config?.context ?? string.Empty;
        int length = GetTextCharCount();
        for (int i = 0; i < length; i++)
        {
            float x = rect.x + i * PixelsPerChar - timelineScroll.x;
            if (x + PixelsPerChar < rect.x || x > rect.xMax)
                continue;

            bool major = i % 5 == 0;
            EditorGUI.DrawRect(new Rect(x, rect.y, 1f, rect.height), major ? new Color(0.40f, 0.44f, 0.50f) : line);
            EditorGUI.DrawRect(new Rect(x, rect.yMax - (major ? 14f : 8f), 1f, major ? 14f : 8f), major ? new Color(0.55f, 0.59f, 0.66f) : line);
            string charLabel = i < text.Length ? text[i].ToString() : string.Empty;
            GUI.Label(new Rect(x + 2f, rect.y + 3f, PixelsPerChar - 4f, 16f), charLabel, smallLabel);
            if (major)
                GUI.Label(new Rect(x + 3, rect.y + 21, 40, 16), i.ToString(), smallLabel);
        }

        float endX = rect.x + length * PixelsPerChar - timelineScroll.x;
        if (endX >= rect.x && endX <= rect.xMax)
            EditorGUI.DrawRect(new Rect(endX, rect.y, 1f, rect.height), new Color(0.40f, 0.44f, 0.50f));
    }

    private void DrawTrackContent(Rect rect)
    {
        float y = TrackGap;
        int rowIndex = 0;
        foreach (TextTrackGroup groupType in GetOrderedTrackGroups())
        {
            bool drewHeader = false;
            for (int i = 0; i < tracksProperty.arraySize; i++)
            {
                SerializedProperty trackProperty = tracksProperty.GetArrayElementAtIndex(i);
                TextModuleTrack track = GetTrack(i);
                if (track == null || track.Group != groupType)
                    continue;

                if (!drewHeader)
                {
                    Rect group = new(0, y, rect.width, GroupHeaderHeight);
                    DrawGroupHeader(group, track, i);
                    y += GroupHeaderHeight;
                    drewHeader = true;
                }

                Rect row = new(0, y, rect.width, TrackHeight);
                EditorGUI.DrawRect(row, rowIndex % 2 == 0 ? panel : panelAlt);
                HandleTrackContext(row, i);

                SerializedProperty moduleList = trackProperty.FindPropertyRelative("Modules");
                for (int j = 0; j < moduleList.arraySize; j++)
                {
                    TextModule module = GetModule(i, j);
                    if (module == null)
                        continue;

                    Rect clip = ModuleToRect(module, row.y);
                    EditorGUI.DrawRect(clip, IsSelected(i, j) ? selected : GetGroupColor(track.Group));
                    EditorGUI.DrawRect(new Rect(clip.x, clip.y, 4f, clip.height), new Color(1f, 1f, 1f, 0.28f));
                    GUI.Label(new Rect(clip.x + 8, clip.y + 7, clip.width - 16, 18), module.GetType().Name, EditorStyles.whiteMiniLabel);
                    DrawResizeHandles(clip);
                    HandleClipMouse(clip, i, j);
                }

                y += TrackHeight + TrackGap;
                rowIndex++;
            }
        }
    }

    private void DrawGroupHeader(Rect rect, TextModuleTrack track, int trackIndex)
    {
        EditorGUI.DrawRect(rect, GetGroupHeaderColor(track.Group));
        GUI.Label(new Rect(rect.x + 12, rect.y + 6, 110, 18), GetGroupTitle(track.Group), groupLabel);
        GUI.Label(new Rect(rect.x + 126, rect.y + 6, 220, 18), string.IsNullOrEmpty(track.Name) ? "Track" : track.Name, smallLabel);
        HandleGroupContext(rect, trackIndex);
    }

    private void DrawTrackLabels(Rect rect, float contentHeight)
    {
        GUI.BeginGroup(rect);

        float y = TrackGap - timelineScroll.y;
        int rowIndex = 0;
        foreach (TextTrackGroup groupType in GetOrderedTrackGroups())
        {
            bool drewHeader = false;
            for (int i = 0; i < tracksProperty.arraySize; i++)
            {
                TextModuleTrack track = GetTrack(i);
                if (track == null || track.Group != groupType)
                    continue;

                if (!drewHeader)
                {
                    Rect group = new(0, y, rect.width, GroupHeaderHeight);
                    if (group.yMax >= 0f && group.y <= rect.height)
                    {
                        EditorGUI.DrawRect(group, GetGroupHeaderColor(track.Group));
                        GUI.Label(new Rect(group.x + 12, group.y + 6, group.width - 24, 18), GetGroupTitle(track.Group), groupLabel);
                        HandleGroupContext(group, i);
                    }

                    y += GroupHeaderHeight;
                    drewHeader = true;
                }

                Rect row = new(0, y, rect.width, TrackHeight);
                if (row.yMax >= 0f && row.y <= rect.height)
                {
                    EditorGUI.DrawRect(row, rowIndex % 2 == 0 ? panelAlt : panel);
                    GUI.Label(new Rect(row.x + 12, row.y + 6, row.width - 24, 16), string.IsNullOrEmpty(track.Name) ? "Track" : track.Name, EditorStyles.boldLabel);
                    GUI.Label(new Rect(row.x + 12, row.y + 22, row.width - 24, 14), $"{track.Modules?.Count ?? 0} clips", smallLabel);
                    HandleTrackContext(row, i);
                }

                y += TrackHeight + TrackGap;
                rowIndex++;
            }
        }

        GUI.EndGroup();
    }

    private void DrawInspector(Rect rect)
    {
        EditorGUI.DrawRect(rect, panel);
        GUILayout.BeginArea(rect);
        inspectorScroll = EditorGUILayout.BeginScrollView(inspectorScroll);
        GUILayout.Space(12);
        GUILayout.Label("Inspector", headerLabel);
        GUILayout.Space(8);

        if (selectedModule == null || selectedTrackIndex < 0 || selectedModuleIndex < 0)
        {
            EditorGUILayout.LabelField("No clip selected.", smallLabel);
            EditorGUILayout.EndScrollView();
            GUILayout.EndArea();
            return;
        }

        SerializedProperty moduleProperty = GetModuleProperty(selectedTrackIndex, selectedModuleIndex);
        if (moduleProperty != null)
        {
            EditorGUILayout.LabelField(selectedModule.GetType().Name, EditorStyles.boldLabel);
            DrawSerializedChildren(moduleProperty);
        }

        GUILayout.Space(12);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Duplicate", GUILayout.Height(24)))
                DuplicateSelectedClip();

            if (GUILayout.Button("Delete", GUILayout.Height(24)))
                DeleteSelectedClip();
        }

        EditorGUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawSerializedChildren(SerializedProperty property)
    {
        SerializedProperty iterator = property.Copy();
        SerializedProperty end = iterator.GetEndProperty();
        bool enterChildren = true;

        while (iterator.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iterator, end))
        {
            enterChildren = false;
            if (iterator.name is "WaitUpdate" or "Enter" or "EnterUpdate" or "Update" or "Exit" or "EndUpdate")
                continue;

            EditorGUILayout.PropertyField(iterator, true);
        }
    }

    private void HandleGroupContext(Rect rect, int trackIndex)
    {
        Event evt = Event.current;
        if (evt.type != EventType.ContextClick || !rect.Contains(evt.mousePosition))
            return;

        GenericMenu menu = new();
        TextModuleTrack track = GetTrack(trackIndex);
        menu.AddItem(new GUIContent("Add Track Here"), false, () => AddTrack(track.Group));
        menu.AddItem(new GUIContent("Delete Track"), false, () => DeleteTrack(trackIndex));
        menu.ShowAsContext();
        evt.Use();
    }

    private void HandleTrackContext(Rect rect, int trackIndex)
    {
        Event evt = Event.current;
        if (evt.type != EventType.ContextClick || !rect.Contains(evt.mousePosition))
            return;

        int start = MouseXToChar(evt.mousePosition.x);
        GenericMenu menu = new();
        var moduleTypes = GetModuleTypesForTrack(GetTrack(trackIndex).Group).ToList();
        foreach (Type type in moduleTypes)
        {
            Type captured = type;
            menu.AddItem(new GUIContent($"Create Clip/{captured.Name}"), false, () => AddClip(trackIndex, captured, start));
        }

        if (moduleTypes.Count == 0)
            menu.AddDisabledItem(new GUIContent("Create Clip/No matching module"));

        menu.AddSeparator("");
        menu.AddItem(new GUIContent("Add Track"), false, () => AddTrack(GetTrack(trackIndex).Group));
        menu.AddItem(new GUIContent("Delete Track"), false, () => DeleteTrack(trackIndex));
        TextTrackGroup group = GetTrack(trackIndex).Group;
        menu.AddItem(new GUIContent($"New Module Script/{GetGroupTitle(group)}"), false, () => TextModuleScriptCreator.CreateFromWindow(group));
        menu.AddItem(new GUIContent("New Module Script/Wait Effect"), false, () => TextModuleScriptCreator.CreateFromWindow(TextTrackGroup.WaitEffect));
        menu.AddItem(new GUIContent("New Module Script/Enter Effect"), false, () => TextModuleScriptCreator.CreateFromWindow(TextTrackGroup.EnterEffect));
        menu.AddItem(new GUIContent("New Module Script/Normal Effect"), false, () => TextModuleScriptCreator.CreateFromWindow(TextTrackGroup.NormalEffect));
        menu.AddItem(new GUIContent("New Module Script/Exit Effect"), false, () => TextModuleScriptCreator.CreateFromWindow(TextTrackGroup.ExitEffect));
        menu.AddItem(new GUIContent("New Module Script/Style"), false, () => TextModuleScriptCreator.CreateFromWindow(TextTrackGroup.Style));
        menu.ShowAsContext();
        evt.Use();
    }

    private void HandleClipMouse(Rect clip, int trackIndex, int moduleIndex)
    {
        Event evt = Event.current;
        if (!clip.Contains(evt.mousePosition))
            return;

        if (evt.type == EventType.ContextClick)
        {
            SelectClip(trackIndex, moduleIndex);
            GenericMenu menu = new();
            menu.AddItem(new GUIContent("Duplicate"), false, DuplicateSelectedClip);
            menu.AddItem(new GUIContent("Delete"), false, DeleteSelectedClip);
            menu.ShowAsContext();
            evt.Use();
            return;
        }

        if (evt.type != EventType.MouseDown || evt.button != 0)
            return;

        SelectClip(trackIndex, moduleIndex);
        draggingTrackIndex = trackIndex;
        draggingModuleIndex = moduleIndex;
        dragStartMouseX = evt.mousePosition.x;
        dragStart = selectedModule.Start;
        dragLength = selectedModule.Length;

        if (evt.mousePosition.x <= clip.x + 7)
            dragMode = DragMode.ResizeLeft;
        else if (evt.mousePosition.x >= clip.xMax - 7)
            dragMode = DragMode.ResizeRight;
        else
            dragMode = DragMode.Move;

        evt.Use();
    }

    private void HandleDrag(Event evt)
    {
        if (draggingTrackIndex < 0 || draggingModuleIndex < 0 || selectedModule == null)
            return;

        if (evt.type == EventType.MouseDrag)
        {
            int delta = Mathf.RoundToInt((evt.mousePosition.x - dragStartMouseX) / PixelsPerChar);
            int maxChars = Mathf.Max(1, GetTextCharCount());
            switch (dragMode)
            {
                case DragMode.Move:
                    selectedModule.Start = Mathf.Clamp(dragStart + delta, 0, Mathf.Max(0, maxChars - selectedModule.Length));
                    break;
                case DragMode.ResizeLeft:
                    int end = dragStart + dragLength;
                    selectedModule.Start = Mathf.Clamp(dragStart + delta, 0, Mathf.Min(end - 1, maxChars - 1));
                    selectedModule.Length = Mathf.Max(1, end - selectedModule.Start);
                    break;
                case DragMode.ResizeRight:
                    selectedModule.Length = Mathf.Clamp(dragLength + delta, 1, maxChars - selectedModule.Start);
                    break;
            }

            serializedConfig.Update();
            EditorUtility.SetDirty(config);
            AutoBuildRunActions();
            Repaint();
            evt.Use();
        }

        if (evt.type == EventType.MouseUp)
        {
            draggingTrackIndex = -1;
            draggingModuleIndex = -1;
            dragMode = DragMode.None;
            evt.Use();
        }
    }

    private Rect ModuleToRect(TextModule module, float y)
    {
        return new Rect(module.Start * PixelsPerChar, y + 5, Mathf.Max(MinClipWidth, Mathf.Max(1, module.Length) * PixelsPerChar), TrackHeight - 10);
    }

    private int MouseXToChar(float mouseX)
    {
        return Mathf.Clamp(Mathf.FloorToInt(mouseX / PixelsPerChar), 0, Mathf.Max(0, GetTextCharCount() - 1));
    }

    private void DrawResizeHandles(Rect clip)
    {
        EditorGUI.DrawRect(new Rect(clip.x, clip.y, 4, clip.height), new Color(0f, 0f, 0f, 0.25f));
        EditorGUI.DrawRect(new Rect(clip.xMax - 4, clip.y, 4, clip.height), new Color(0f, 0f, 0f, 0.25f));
    }

    private void ShowAddTrackMenu()
    {
        GenericMenu menu = new();
        menu.AddItem(new GUIContent("Wait Effect"), false, () => AddTrack(TextTrackGroup.WaitEffect));
        menu.AddItem(new GUIContent("Enter Effect"), false, () => AddTrack(TextTrackGroup.EnterEffect));
        menu.AddItem(new GUIContent("Normal Effect"), false, () => AddTrack(TextTrackGroup.NormalEffect));
        menu.AddItem(new GUIContent("Exit Effect"), false, () => AddTrack(TextTrackGroup.ExitEffect));
        menu.AddItem(new GUIContent("Style"), false, () => AddTrack(TextTrackGroup.Style));
        menu.ShowAsContext();
    }

    private void AddTrack(TextTrackGroup group)
    {
        serializedConfig.Update();
        tracksProperty.InsertArrayElementAtIndex(tracksProperty.arraySize);
        SerializedProperty track = tracksProperty.GetArrayElementAtIndex(tracksProperty.arraySize - 1);
        track.FindPropertyRelative("Name").stringValue = GetGroupTitle(group);
        track.FindPropertyRelative("Group").enumValueIndex = (int)group;
        serializedConfig.ApplyModifiedProperties();
        EditorUtility.SetDirty(config);
        AutoBuildRunActions();
    }

    private void DeleteTrack(int trackIndex)
    {
        if (trackIndex < 0 || trackIndex >= tracksProperty.arraySize)
            return;

        serializedConfig.Update();
        tracksProperty.DeleteArrayElementAtIndex(trackIndex);
        serializedConfig.ApplyModifiedProperties();
        selectedTrackIndex = -1;
        selectedModuleIndex = -1;
        selectedModule = null;
        EditorUtility.SetDirty(config);
        AutoBuildRunActions();
    }

    private void AddClip(int trackIndex, Type type, int start)
    {
        SerializedProperty moduleList = GetTrackModulesProperty(trackIndex);
        if (moduleList == null)
            return;

        serializedConfig.Update();
        moduleList.InsertArrayElementAtIndex(moduleList.arraySize);
        SerializedProperty item = moduleList.GetArrayElementAtIndex(moduleList.arraySize - 1);
        TextModule module = (TextModule)Activator.CreateInstance(type);
        module.Start = Mathf.Clamp(start, 0, Mathf.Max(0, GetTextCharCount() - 1));
        module.Length = 1;
        item.managedReferenceValue = module;
        serializedConfig.ApplyModifiedProperties();
        SelectClip(trackIndex, moduleList.arraySize - 1);
        EditorUtility.SetDirty(config);
        AutoBuildRunActions();
    }

    private void DuplicateSelectedClip()
    {
        if (selectedModule == null || selectedTrackIndex < 0 || selectedModuleIndex < 0)
            return;

        SerializedProperty moduleList = GetTrackModulesProperty(selectedTrackIndex);
        if (moduleList == null)
            return;

        serializedConfig.Update();
        moduleList.InsertArrayElementAtIndex(selectedModuleIndex + 1);
        SerializedProperty item = moduleList.GetArrayElementAtIndex(selectedModuleIndex + 1);
        item.managedReferenceValue = CloneModule(selectedModule);
        serializedConfig.ApplyModifiedProperties();
        SelectClip(selectedTrackIndex, selectedModuleIndex + 1);
        EditorUtility.SetDirty(config);
        AutoBuildRunActions();
    }

    private void DeleteSelectedClip()
    {
        if (selectedTrackIndex < 0 || selectedModuleIndex < 0)
            return;

        SerializedProperty moduleList = GetTrackModulesProperty(selectedTrackIndex);
        if (moduleList == null)
            return;

        serializedConfig.Update();
        moduleList.DeleteArrayElementAtIndex(selectedModuleIndex);
        serializedConfig.ApplyModifiedProperties();
        selectedModule = null;
        selectedTrackIndex = -1;
        selectedModuleIndex = -1;
        EditorUtility.SetDirty(config);
        AutoBuildRunActions();
    }

    private TextModule CloneModule(TextModule module)
    {
        string json = JsonUtility.ToJson(module);
        TextModule copy = (TextModule)Activator.CreateInstance(module.GetType());
        JsonUtility.FromJsonOverwrite(json, copy);
        return copy;
    }

    private void SelectClip(int trackIndex, int moduleIndex)
    {
        CommitPendingInspectorEdits();
        selectedTrackIndex = trackIndex;
        selectedModuleIndex = moduleIndex;
        selectedModule = GetModule(trackIndex, moduleIndex);
        GUIUtility.keyboardControl = 0;
        GUIUtility.hotControl = 0;
        Repaint();
    }

    private void CommitPendingInspectorEdits()
    {
        if (serializedConfig == null || config == null)
            return;

        serializedConfig.ApplyModifiedProperties();
        AutoBuildRunActions();
        EditorUtility.SetDirty(config);
    }

    private bool IsSelected(int trackIndex, int moduleIndex)
    {
        return selectedTrackIndex == trackIndex && selectedModuleIndex == moduleIndex;
    }

    private SerializedProperty GetTrackModulesProperty(int trackIndex)
    {
        if (trackIndex < 0 || trackIndex >= tracksProperty.arraySize)
            return null;

        return tracksProperty.GetArrayElementAtIndex(trackIndex).FindPropertyRelative("Modules");
    }

    private SerializedProperty GetModuleProperty(int trackIndex, int moduleIndex)
    {
        SerializedProperty moduleList = GetTrackModulesProperty(trackIndex);
        if (moduleList == null || moduleIndex < 0 || moduleIndex >= moduleList.arraySize)
            return null;

        return moduleList.GetArrayElementAtIndex(moduleIndex);
    }

    private TextModuleTrack GetTrack(int index)
    {
        if (config?.Tracks == null || index < 0 || index >= config.Tracks.Count)
            return null;

        return config.Tracks[index];
    }

    private TextModule GetModule(int trackIndex, int moduleIndex)
    {
        TextModuleTrack track = GetTrack(trackIndex);
        if (track?.Modules == null || moduleIndex < 0 || moduleIndex >= track.Modules.Count)
            return null;

        return track.Modules[moduleIndex];
    }

    private IEnumerable<Type> GetModuleTypesForTrack(TextTrackGroup group)
    {
        IEnumerable<Type> types = TypeCache.GetTypesDerivedFrom<TextModule>()
            .Where(type => !type.IsAbstract && type.GetConstructor(Type.EmptyTypes) != null);

        return group switch
        {
            TextTrackGroup.WaitEffect => types.Where(type => OverridesAny(type, nameof(TextModule.OnWaitUpdate))).OrderBy(type => type.Name),
            TextTrackGroup.EnterEffect => types.Where(type => OverridesAny(type, nameof(TextModule.OnEnter), nameof(TextModule.OnEnterUpdate))).OrderBy(type => type.Name),
            TextTrackGroup.NormalEffect => types.Where(type => OverridesAny(type, nameof(TextModule.OnEnter), nameof(TextModule.OnUpdate), nameof(TextModule.OnExit))).OrderBy(type => type.Name),
            TextTrackGroup.ExitEffect => types.Where(type => OverridesAny(type, nameof(TextModule.OnEndUpdate))).OrderBy(type => type.Name),
            TextTrackGroup.Style => types.Where(type => OverridesAny(type, nameof(TextModule.OnStyle))).OrderBy(type => type.Name),
            _ => Enumerable.Empty<Type>()
        };
    }

    private bool OverridesAny(Type type, params string[] methodNames)
    {
        foreach (string methodName in methodNames)
        {
            var method = type.GetMethod(methodName);
            if (method != null && method.DeclaringType != typeof(TextModule))
                return true;
        }

        return false;
    }

    private float GetTimelineContentHeight()
    {
        int groupCount = GetVisibleGroupCount();
        return Mathf.Max(120f, groupCount * GroupHeaderHeight + tracksProperty.arraySize * (TrackHeight + TrackGap) + TrackGap);
    }

    private int GetVisibleGroupCount()
    {
        int count = 0;
        foreach (TextTrackGroup groupType in GetOrderedTrackGroups())
        {
            for (int i = 0; i < tracksProperty.arraySize; i++)
            {
                TextModuleTrack track = GetTrack(i);
                if (track == null || track.Group != groupType)
                    continue;

                count++;
                break;
            }
        }

        return count;
    }

    private IEnumerable<TextTrackGroup> GetOrderedTrackGroups()
    {
        yield return TextTrackGroup.Style;
        yield return TextTrackGroup.WaitEffect;
        yield return TextTrackGroup.EnterEffect;
        yield return TextTrackGroup.NormalEffect;
        yield return TextTrackGroup.ExitEffect;
    }

    private int GetTimelineLength()
    {
        return GetTextCharCount();
    }

    private int GetTextCharCount()
    {
        if (!string.IsNullOrEmpty(config?.context))
            return config.context.Length;

        return Mathf.Max(1, config?.Length ?? 1);
    }

    private string GetGroupTitle(TextTrackGroup group)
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

    private Color GetGroupColor(TextTrackGroup group)
    {
        return group switch
        {
            TextTrackGroup.WaitEffect => new Color(0.26f, 0.48f, 0.72f),
            TextTrackGroup.EnterEffect => new Color(0.18f, 0.50f, 0.78f),
            TextTrackGroup.NormalEffect => new Color(0.35f, 0.56f, 0.34f),
            TextTrackGroup.ExitEffect => new Color(0.72f, 0.36f, 0.30f),
            TextTrackGroup.Style => new Color(0.62f, 0.48f, 0.23f),
            _ => new Color(0.42f, 0.45f, 0.50f)
        };
    }

    private Color GetGroupHeaderColor(TextTrackGroup group)
    {
        Color color = GetGroupColor(group);
        return new Color(color.r * 0.48f, color.g * 0.48f, color.b * 0.48f, 1f);
    }

    private void AutoBuildRunActions()
    {
        if (config == null)
            return;

        suppressAutoBuild = true;
        serializedConfig?.ApplyModifiedProperties();
        ClampModulesToText();
        config.UpdateRunActions();
        EditorUtility.SetDirty(config);
        suppressAutoBuild = false;
    }

    private void ShowCreateScriptMenu()
    {
        GenericMenu menu = new();
        menu.AddItem(new GUIContent("Wait Effect"), false, () => TextModuleScriptCreator.CreateFromWindow(TextTrackGroup.WaitEffect));
        menu.AddItem(new GUIContent("Enter Effect"), false, () => TextModuleScriptCreator.CreateFromWindow(TextTrackGroup.EnterEffect));
        menu.AddItem(new GUIContent("Normal Effect"), false, () => TextModuleScriptCreator.CreateFromWindow(TextTrackGroup.NormalEffect));
        menu.AddItem(new GUIContent("Exit Effect"), false, () => TextModuleScriptCreator.CreateFromWindow(TextTrackGroup.ExitEffect));
        menu.AddItem(new GUIContent("Style"), false, () => TextModuleScriptCreator.CreateFromWindow(TextTrackGroup.Style));
        menu.ShowAsContext();
    }

    private void ClampModulesToText()
    {
        int maxChars = Mathf.Max(1, GetTextCharCount());
        bool changed = false;

        if (config?.Tracks == null)
            return;

        foreach (TextModuleTrack track in config.Tracks)
        {
            if (track?.Modules == null)
                continue;

            foreach (TextModule module in track.Modules)
            {
                if (module == null)
                    continue;

                int start = Mathf.Clamp(module.Start, 0, maxChars - 1);
                int length = Mathf.Clamp(Mathf.Max(1, module.Length), 1, maxChars - start);
                if (module.Start != start || module.Length != length)
                {
                    module.Start = start;
                    module.Length = length;
                    changed = true;
                }
            }
        }

        if (changed)
            EditorUtility.SetDirty(config);
    }

    private void CreateConfigAsset()
    {
        string path = EditorUtility.SaveFilePanelInProject("Create TextConfig", "TextConfig", "asset", "Create text config asset");
        if (string.IsNullOrEmpty(path))
            return;

        TextConfig asset = CreateInstance<TextConfig>();
        asset.EnsureDefaultTracks();
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();
        config = asset;
        serializedConfig = null;
        EditorGUIUtility.PingObject(asset);
    }
}
