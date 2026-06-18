using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "TextConfig", menuName = "TextConfig")]
public class TextConfig : ScriptableObject
{
    public string context;
    public int Start;
    public int Length;
    public bool IsVisible = false;

    public List<TextModuleTrack> Tracks = new();
    [SerializeReference] public List<TextModule> Modules = new();
    [SerializeField] private List<TextRunActionBucket> runActionBuckets = new();

    [NonSerialized] public Dictionary<RunActionType, List<TextModule>> RunActions;

    public void UpdateRunActions()
    {
        SyncLengthWithText();
        EnsureDefaultTracks();
        RebuildFlatModules();
        RunActions = new();

        foreach (var module in Modules)
        {
            if (module == null)
                continue;

            module.Register(RunActions);
        }

        for (int i = 0; i < (int)RunActionType.Nums; i++)
        {
            if (RunActions.TryGetValue((RunActionType)i, out var actions))
                actions.Sort((a, b) => a.Start.CompareTo(b.Start));
        }

        SaveRunActions();
    }

    public bool LoadRunActions()
    {
        SyncLengthWithText();
        EnsureDefaultTracks();
        RebuildFlatModules();
        RunActions = new();

        if (runActionBuckets == null || runActionBuckets.Count == 0)
            return false;

        foreach (TextModule module in Modules)
            module?.RegisterAction();

        foreach (var bucket in runActionBuckets)
        {
            if (bucket == null)
                continue;

            var modules = new List<TextModule>();
            foreach (int moduleIndex in bucket.ModuleIndices)
            {
                if (moduleIndex < 0 || moduleIndex >= Modules.Count)
                    continue;

                TextModule module = Modules[moduleIndex];
                if (module != null && HasActionForType(module, bucket.Type))
                    modules.Add(module);
            }

            if (modules.Count > 0)
                RunActions[bucket.Type] = modules;
        }

        return RunActions.Count > 0;
    }

    private bool HasActionForType(TextModule module, RunActionType type)
    {
        return type switch
        {
            RunActionType.WaitUpdate => module.WaitUpdate != null,
            RunActionType.Enter => module.Enter != null,
            RunActionType.EnterUpdate => module.EnterUpdate != null,
            RunActionType.Update => module.Update != null,
            RunActionType.Exit => module.Exit != null,
            RunActionType.EndUpdate => module.EndUpdate != null,
            _ => false
        };
    }

    public void EnsureDefaultTracks()
    {
        Tracks ??= new List<TextModuleTrack>();
        bool hasTrackModules = false;
        foreach (TextModuleTrack track in Tracks)
        {
            if (track?.Modules != null && track.Modules.Count > 0)
            {
                hasTrackModules = true;
                break;
            }
        }

        EnsureTrack(TextTrackGroup.Style, "Style");
        EnsureTrack(TextTrackGroup.WaitEffect, "Wait");
        EnsureTrack(TextTrackGroup.EnterEffect, "Enter");
        EnsureTrack(TextTrackGroup.NormalEffect, "Update");
        EnsureTrack(TextTrackGroup.ExitEffect, "Exit");

        if (!hasTrackModules && Modules != null && Modules.Count > 0)
        {
            TextModuleTrack updateTrack = Tracks.Find(track => track != null && track.Group == TextTrackGroup.NormalEffect);
            if (updateTrack != null)
                updateTrack.Modules.AddRange(Modules);
        }
    }

    public void SyncLengthWithText()
    {
        Length = string.IsNullOrEmpty(context) ? 0 : context.Length;
    }

    public void RebuildFlatModules()
    {
        Modules ??= new List<TextModule>();

        if (Tracks == null || Tracks.Count == 0)
            return;

        Modules.Clear();
        foreach (TextModuleTrack track in Tracks)
        {
            if (track?.Modules == null || track.Group == TextTrackGroup.Style)
                continue;

            foreach (TextModule module in track.Modules)
            {
                if (module != null)
                    Modules.Add(module);
            }
        }
    }

    public IEnumerable<TextModule> GetStyleModules()
    {
        EnsureDefaultTracks();
        foreach (TextModuleTrack track in Tracks)
        {
            if (track?.Modules == null || track.Group != TextTrackGroup.Style)
                continue;

            foreach (TextModule module in track.Modules)
            {
                if (module != null)
                    yield return module;
            }
        }
    }

    private void EnsureTrack(TextTrackGroup group, string name)
    {
        foreach (TextModuleTrack track in Tracks)
        {
            if (track != null && track.Group == group)
                return;
        }

        Tracks.Add(new TextModuleTrack
        {
            Name = name,
            Group = group
        });
    }

    private void SaveRunActions()
    {
        runActionBuckets = new();

        if (RunActions == null || Modules == null)
            return;

        foreach (var pair in RunActions)
        {
            var bucket = new TextRunActionBucket
            {
                Type = pair.Key
            };

            foreach (TextModule module in pair.Value)
            {
                int index = Modules.IndexOf(module);
                if (index >= 0)
                    bucket.ModuleIndices.Add(index);
            }

            if (bucket.ModuleIndices.Count > 0)
                runActionBuckets.Add(bucket);
        }
    }
}

[Serializable]
public class TextModuleTrack
{
    public string Name;
    public TextTrackGroup Group;
    [SerializeReference] public List<TextModule> Modules = new();
}

[Serializable]
public class TextRunActionBucket
{
    public RunActionType Type;
    public List<int> ModuleIndices = new();
}

public enum TextTrackGroup
{
    EnterEffect,
    NormalEffect,
    ExitEffect,
    Style,
    WaitEffect,
}

public enum RunActionType
{
    WaitUpdate,
    Enter,
    EnterUpdate,
    Update,
    Exit,
    EndUpdate,
    Nums,
}
