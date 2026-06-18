using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class TextPlayer : MonoBehaviour
{
    public TextConfig textConfig;
    public TextMeshProUGUI text;

    private int currentIndex;
    private RunActionType currentType;

    private Dictionary<RunActionType, List<TextModule>> pendingModules;
    private bool isPlaying;
    public bool IsPlaying => isPlaying;
//生命周期Action
    private TextModuleAction actionWaitUpdate;
    private TextModuleAction actionEnter;
    private TextModuleAction actionEnterUpdate;
    private TextModuleAction actionUpdate;
    private TextModuleAction actionExit;
    private TextModuleAction actionEndUpdate;
//模组中切换状态所调用的action（不过提供了api）
    private Action typeExit;
//文本展示完全结束回调
    public Action OnEndUpdateFinish;
//完成最后一个字符的update后在exit时的回调
    public Action OnAllCharFinish;


    private TMP_MeshInfo[] originalMesh;//初始网格
    private TMP_MeshInfo[] baseMesh;//基础网格（所有set都是直接改basemesh；add是暂时的，不会改basemesh，而是叠加成workmesh，然后提交）
    //所以注意，在add之后，如果下一帧没有对这个子网格更新，他表现会保持上一帧的状态
    private TMP_MeshInfo[] workMesh;

    private readonly Dictionary<int, FourVector3> offsets = new();//每帧偏移
    private readonly Dictionary<int, meshChangeType> currentSet = new();//每帧set
    private readonly Dictionary<int, meshChangeType> currentAdd = new();//每帧add
    private readonly HashSet<int> currentAddChars = new();


    #region Runtime Flow

    public void Play()
    {
        if (textConfig == null || text == null)
            return;
            textConfig=Instantiate(textConfig);

        if (string.IsNullOrEmpty(textConfig.context))
            return;

        ResetRuntimeState();
        if (!BuildRunActionMap())
            return;
        gameObject.SetActive(true);
        ResetTextMesh();
        ApplyBaseMeshToTextMesh();
        isPlaying = true;
        
    }

    private void Update()
    {
        if (!isPlaying)
            return;

        UpdateActions();
        RunCurrentActions();
    }

    private void LateUpdate()
    {
        if (!isPlaying)
            return;

        ApplyCurrentSet();
        ApplyCurrentAdd();
        typeExit?.Invoke();
    }

    private void UpdateActions()
    {
        switch (currentType)
        {
            case RunActionType.WaitUpdate:
                RegisterByStart(RunActionType.WaitUpdate);
                RegisterByStart(RunActionType.Enter);
                break;

            case RunActionType.Enter:
                RegisterEnterPhaseActions();
                break;
        }
    }

    private void RunCurrentActions()
    {
        switch (currentType)
        {
            case RunActionType.WaitUpdate:
                if (actionWaitUpdate != null)
                {
                    actionWaitUpdate.Invoke(this,text,currentIndex,Time.deltaTime);
                }
                else
                {
                    currentType = RunActionType.Enter;
                    goto case RunActionType.Enter;
                }
                break;

            case RunActionType.Enter:
                RegisterEnterPhaseActions();
                actionEnter?.Invoke(this,text,currentIndex,Time.deltaTime);
                currentType = RunActionType.EnterUpdate;
                if (actionEnterUpdate != null)
                {
                    actionEnterUpdate.Invoke(this,text,currentIndex,Time.deltaTime);
                }
                else
                {
                    currentType = RunActionType.Exit;
                    goto case RunActionType.Exit;
                }
                break;

            case RunActionType.EnterUpdate:
                if (actionEnterUpdate != null)
                {
                    actionEnterUpdate.Invoke(this,text,currentIndex,Time.deltaTime);
                }
                else
                {
                    currentType = RunActionType.Exit;
                    goto case RunActionType.Exit;
                }
                break;

            case RunActionType.Update:
                break;

            case RunActionType.Exit:
                actionExit?.Invoke(this,text,currentIndex,Time.deltaTime);
                if (currentIndex < textConfig.Length - 1)
                {
                    currentIndex++;
                    currentType = RunActionType.WaitUpdate;
                }
                else
                {
                    //所有文字播放完成
                    
                    currentType = RunActionType.Update;
                    OnAllCharFinish?.Invoke();
                    OnAllCharFinish=null;
                }
                break;

            case RunActionType.EndUpdate:
                actionEndUpdate?.Invoke(this,text,currentIndex,Time.deltaTime);
                if (actionEndUpdate == null)
                    EndUpdateExit();
                break;
        }

        actionUpdate?.Invoke(this,text,currentIndex,Time.deltaTime);
    }

    public void WaitUpdateExit()
    {
        typeExit += ToEnter;
    }

    public void EnterUpdateExit()
    {
        typeExit += ToExit;
    }

    public bool End()
    {
        if (!isPlaying)
            return false;

        typeExit += ToEnd;
        return true;
    }

    public void EndUpdateExit()
    {
        typeExit += ToEndUpdateExit;
    }

    public void ChangeType(RunActionType type)
    {
        currentType = type;
    }

    #endregion

    #region Module API

    #region Lifecycle

    public void Unregister(TextModule module, RunActionType type)
    {
        if (module == null)
            return;

        switch (type)
        {
            case RunActionType.WaitUpdate:
                actionWaitUpdate -= module.WaitUpdate;
                break;

            case RunActionType.Enter:
                actionEnter -= module.Enter;
                break;

            case RunActionType.EnterUpdate:
                actionEnterUpdate -= module.EnterUpdate;
                break;

            case RunActionType.Update:
                actionUpdate -= module.Update;
                break;

            case RunActionType.Exit:
                actionExit -= module.Exit;
                break;

            case RunActionType.EndUpdate:
                actionEndUpdate -= module.EndUpdate;
                break;
        }
    }

    #endregion

    #region Visibility

    public bool IsVisible(int index)
    {
        if (!IsValidCharIndex(index))
            return false;

        int materialIndex = GetMeterialIndex(index);
        int vertexIndex = GetVertexIndex(index);
        return baseMesh[materialIndex].colors32[vertexIndex].a > 0;
    }

    public void HideChar(int start, int length)
    {
        for (int i = start; i < start + length; i++)
        {
            if (!IsValidCharIndex(i))
                continue;

            int materialIndex = GetMeterialIndex(i);
            int vertexIndex = GetVertexIndex(i);
            Color32[] colors = baseMesh[materialIndex].colors32;
            colors[vertexIndex + 0].a = 0;
            colors[vertexIndex + 1].a = 0;
            colors[vertexIndex + 2].a = 0;
            colors[vertexIndex + 3].a = 0;
            PublishSet(i, meshChangeType.colors);
        }
    }

    public void ShowChar(int start, int length)
    {
        for (int i = start; i < start + length; i++)
        {
            if (!IsValidCharIndex(i))
                continue;

            int materialIndex = GetMeterialIndex(i);
            int vertexIndex = GetVertexIndex(i);
            Color32[] colors = baseMesh[materialIndex].colors32;
            colors[vertexIndex + 0].a = 255;
            colors[vertexIndex + 1].a = 255;
            colors[vertexIndex + 2].a = 255;
            colors[vertexIndex + 3].a = 255;
            PublishSet(i, meshChangeType.colors);
        }
    }

    #endregion

    #region Transform

    public void OffsetAdd(int start, int length, Vector3 offset)
    {
        for (int i = start; i < start + length; i++)
        {
            if (!IsValidCharIndex(i))
                continue;

            if (!IsVisible(i))
                continue;

            if (!offsets.TryGetValue(i, out var value))
            {
                value = new FourVector3();
                offsets[i] = value;
            }

            value.AllAdd(offset);
            PublishAdd(i, meshChangeType.vertices);
        }
    }

    public void OffsetReset(int start, int length)
    {
        for (int i = start; i < start + length; i++)
        {
            if (!IsValidCharIndex(i))
                continue;

            int materialIndex = GetMeterialIndex(i);
            currentAddChars.Add(i);
            MergeMeshChange(currentAdd, materialIndex, meshChangeType.vertices);
        }
    }

    public void OffsetAdd(int start, int length, int vertexOffsetIndex, Vector3 offset)
    {
        for (int i = start; i < start + length; i++)
        {
            if (!IsValidCharIndex(i))
                continue;

            if (!IsVisible(i))
                continue;

            if (!offsets.TryGetValue(i, out var value))
            {
                value = new FourVector3();
                offsets[i] = value;
            }

            value.Add(vertexOffsetIndex, offset);
            PublishAdd(i, meshChangeType.vertices);
        }
    }

    #endregion

    #region Color

    public void AlphaSet(int start,int length,float a)
    {
        for (int i = start; i < start + length; i++)
        {
            if (!IsValidCharIndex(i))
                continue;

            int materialIndex = GetMeterialIndex(i);
            int vertexIndex = GetVertexIndex(i);
            Color32[] colors = baseMesh[materialIndex].colors32;
            byte ap=128;
            colors[vertexIndex + 0].a = (byte)(ap*a);
            colors[vertexIndex + 1].a = (byte)(ap*a);
            colors[vertexIndex + 2].a = (byte)(ap*a);
            colors[vertexIndex + 3].a = (byte)(ap*a);
            PublishSet(i, meshChangeType.colors);
        }
    }

    public void ColorSet(int start, int length, Color32 color)
    {
        for (int i = start; i < start + length; i++)
        {
            if (!IsValidCharIndex(i))
                continue;

            int materialIndex = GetMeterialIndex(i);
            int vertexIndex = GetVertexIndex(i);
            Color32[] colors = baseMesh[materialIndex].colors32;
            color.a = colors[vertexIndex].a;
            colors[vertexIndex + 0] = color;
            colors[vertexIndex + 1] = color;
            colors[vertexIndex + 2] = color;
            colors[vertexIndex + 3] = color;
            PublishSet(i, meshChangeType.colors);
        }
    }

    public void ColorSet(int start, int length, int vertexOffsetIndex, Color32 color)
    {
        for (int i = start; i < start + length; i++)
        {
            if (!IsValidCharIndex(i))
                continue;

            int materialIndex = GetMeterialIndex(i);
            int vertexIndex = GetVertexIndex(i);
            Color32[] colors = baseMesh[materialIndex].colors32;
            color.a = colors[vertexIndex + vertexOffsetIndex].a;
            colors[vertexIndex + vertexOffsetIndex] = color;
            PublishSet(i, meshChangeType.colors);
        }
    }

    #endregion

    #region Mesh Index

    public int GetMeterialIndex(int charIndex)
    {
        return text.textInfo.characterInfo[charIndex].materialReferenceIndex;
    }

    public int GetVertexIndex(int charIndex)
    {
        return text.textInfo.characterInfo[charIndex].vertexIndex;
    }

    #endregion

    #endregion

    #region Internal Helpers

    private void ResetRuntimeState()
    {
        isPlaying = false;
        currentIndex = 0;
        currentType = RunActionType.WaitUpdate;
        offsets.Clear();
        currentSet.Clear();
        currentAdd.Clear();
        currentAddChars.Clear();
        typeExit = null;
        actionWaitUpdate = null;
        actionEnter = null;
        actionEnterUpdate = null;
        actionUpdate = null;
        actionExit = null;
        actionEndUpdate = null;
    }

    private bool BuildRunActionMap()
    {
        if (textConfig.RunActions == null && !textConfig.LoadRunActions())
        {
            Debug.LogError("TextConfig.RunActions has not been prepared by editor.");
            pendingModules = new();
            return false;
        }

        pendingModules = new();
        foreach (var pair in textConfig.RunActions)
            pendingModules[pair.Key] = new List<TextModule>(pair.Value);

        RegisterAll(RunActionType.EndUpdate);
        return true;
    }

    private void ResetTextMesh()
    {
        text.text = textConfig.context;
        text.ForceMeshUpdate(true, true);

        TMP_TextInfo textInfo = text.textInfo;
        if (textInfo == null || textInfo.meshInfo == null || textInfo.meshInfo.Length == 0)
        {
            originalMesh = null;
            baseMesh = null;
            workMesh = null;
            return;
        }

        originalMesh = CopyMeshInfo(textInfo.meshInfo);
        baseMesh = CopyMeshInfo(textInfo.meshInfo);
        workMesh = CopyMeshInfo(textInfo.meshInfo);

        ApplyStyleModules();

        if (!textConfig.IsVisible)
            SetBaseAlpha(0, textConfig.Length, 0);
    }

    private void RegisterEnterPhaseActions()
    {
        RegisterByStart(RunActionType.EnterUpdate);
        RegisterByStart(RunActionType.Update);
        RegisterByStart(RunActionType.Exit);
    }

    private void RegisterByStart(RunActionType type)
    {
        if (pendingModules == null)
            return;

        if (!pendingModules.TryGetValue(type, out var modules))
            return;

        for (int i = modules.Count - 1; i >= 0; i--)
        {
            TextModule module = modules[i];
            if (module == null)
            {
                modules.RemoveAt(i);
                continue;
            }

            if (currentIndex < module.Start)
                continue;

            RegisterModuleAction(module, type);
            modules.RemoveAt(i);
        }
    }

    private void RegisterAll(RunActionType type)
    {
        if (pendingModules == null)
            return;

        if (!pendingModules.TryGetValue(type, out var modules))
            return;

        for (int i = modules.Count - 1; i >= 0; i--)
        {
            if (modules[i] != null)
                RegisterModuleAction(modules[i], type);
        }

        modules.Clear();
    }

    private void RegisterModuleAction(TextModule module, RunActionType type)
    {
        switch (type)
        {
            case RunActionType.WaitUpdate:
                actionWaitUpdate += module.WaitUpdate;
                break;
            case RunActionType.Enter:
                actionEnter += module.Enter;
                break;
            case RunActionType.EnterUpdate:
                actionEnterUpdate += module.EnterUpdate;
                break;
            case RunActionType.Update:
                actionUpdate += module.Update;
                break;
            case RunActionType.Exit:
                actionExit += module.Exit;
                break;
            case RunActionType.EndUpdate:
                actionEndUpdate += module.EndUpdate;
                break;
        }
    }

    private void ApplyAll()
    {
        text.UpdateVertexData(TMP_VertexDataUpdateFlags.All);
    }

    private void ApplyBaseMeshToTextMesh()
    {
        if (baseMesh == null || text == null || text.textInfo == null)
            return;

        for (int materialIndex = 0; materialIndex < baseMesh.Length && materialIndex < text.textInfo.meshInfo.Length; materialIndex++)
        {
            var sourceMeshInfo = baseMesh[materialIndex];
            var targetMeshInfo = text.textInfo.meshInfo[materialIndex];
            if (targetMeshInfo.mesh == null || targetMeshInfo.vertices == null || targetMeshInfo.colors32 == null)
                continue;

            Array.Copy(sourceMeshInfo.vertices, targetMeshInfo.vertices, Mathf.Min(sourceMeshInfo.vertices.Length, targetMeshInfo.vertices.Length));
            Array.Copy(sourceMeshInfo.colors32, targetMeshInfo.colors32, Mathf.Min(sourceMeshInfo.colors32.Length, targetMeshInfo.colors32.Length));
            targetMeshInfo.mesh.vertices = targetMeshInfo.vertices;
            targetMeshInfo.mesh.colors32 = targetMeshInfo.colors32;
            text.UpdateGeometry(targetMeshInfo.mesh, materialIndex);
        }

        CopyBaseToWork();
        currentSet.Clear();
        currentAdd.Clear();
        currentAddChars.Clear();
        offsets.Clear();
    }

    private TMP_MeshInfo[] CopyMeshInfo(TMP_MeshInfo[] source)
    {
        if (source == null)
            return null;

        TMP_MeshInfo[] copy = new TMP_MeshInfo[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            copy[i] = source[i];
            copy[i].vertices = source[i].vertices != null ? (Vector3[])source[i].vertices.Clone() : null;
            copy[i].colors32 = source[i].colors32 != null ? (Color32[])source[i].colors32.Clone() : null;
            copy[i].uvs0 = source[i].uvs0 != null ? (Vector4[])source[i].uvs0.Clone() : null;
            copy[i].uvs2 = source[i].uvs2 != null ? (Vector2[])source[i].uvs2.Clone() : null;
            copy[i].normals = source[i].normals != null ? (Vector3[])source[i].normals.Clone() : null;
            copy[i].tangents = source[i].tangents != null ? (Vector4[])source[i].tangents.Clone() : null;
            copy[i].triangles = source[i].triangles != null ? (int[])source[i].triangles.Clone() : null;
        }

        return copy;
    }

    private void SetBaseAlpha(int start, int length, byte alpha)
    {
        for (int i = start; i < start + length; i++)
        {
            if (!IsValidCharIndex(i))
                continue;

            int materialIndex = GetMeterialIndex(i);
            int vertexIndex = GetVertexIndex(i);
            Color32[] colors = baseMesh[materialIndex].colors32;
            colors[vertexIndex + 0].a = alpha;
            colors[vertexIndex + 1].a = alpha;
            colors[vertexIndex + 2].a = alpha;
            colors[vertexIndex + 3].a = alpha;
        }
    }

    private void ApplyCurrentSet()
    {
        foreach (var pair in currentSet)
        {
            int materialIndex = pair.Key;
            if (!IsValidMaterialIndex(materialIndex))
                continue;

            meshChangeType type = pair.Value;
            var meshInfo = baseMesh[materialIndex];
            var targetMeshInfo = text.textInfo.meshInfo[materialIndex];
            if (targetMeshInfo.mesh == null || targetMeshInfo.vertices == null || targetMeshInfo.colors32 == null)
                continue;

            if (type == meshChangeType.vertices || type == meshChangeType.all)
            {
                Array.Copy(meshInfo.vertices, targetMeshInfo.vertices, Mathf.Min(meshInfo.vertices.Length, targetMeshInfo.vertices.Length));
                targetMeshInfo.mesh.vertices = targetMeshInfo.vertices;
            }

            if (type == meshChangeType.colors || type == meshChangeType.all)
            {
                Array.Copy(meshInfo.colors32, targetMeshInfo.colors32, Mathf.Min(meshInfo.colors32.Length, targetMeshInfo.colors32.Length));
                targetMeshInfo.mesh.colors32 = targetMeshInfo.colors32;
            }

            CopyBaseMaterialToWork(materialIndex);
            text.UpdateGeometry(targetMeshInfo.mesh, materialIndex);
        }

        currentSet.Clear();
    }

    private void ApplyCurrentAdd()
    {
        foreach (int charIndex in currentAddChars)
            CopyBaseCharToWork(charIndex);

        ApplyOffsets();

        foreach (var pair in currentAdd)
        {
            int materialIndex = pair.Key;
            if (!IsValidMaterialIndex(materialIndex))
                continue;

            meshChangeType type = pair.Value;
            var meshInfo = workMesh[materialIndex];
            var targetMeshInfo = text.textInfo.meshInfo[materialIndex];
            if (targetMeshInfo.mesh == null || targetMeshInfo.vertices == null || targetMeshInfo.colors32 == null)
                continue;

            CopyDirtyAddCharsToTarget(materialIndex, type, meshInfo, targetMeshInfo);

            text.UpdateGeometry(targetMeshInfo.mesh, materialIndex);
        }

        currentAdd.Clear();
        currentAddChars.Clear();
        offsets.Clear();
    }

    private void CopyBaseCharToWork(int charIndex)
    {
        if (!IsValidCharIndex(charIndex))
            return;

        int materialIndex = GetMeterialIndex(charIndex);
        int vertexIndex = GetVertexIndex(charIndex);

        Array.Copy(baseMesh[materialIndex].vertices, vertexIndex, workMesh[materialIndex].vertices, vertexIndex, 4);
        Array.Copy(baseMesh[materialIndex].colors32, vertexIndex, workMesh[materialIndex].colors32, vertexIndex, 4);
    }

    private void CopyDirtyAddCharsToTarget(int materialIndex, meshChangeType type, TMP_MeshInfo meshInfo, TMP_MeshInfo targetMeshInfo)
    {
        foreach (int charIndex in currentAddChars)
        {
            if (!IsValidCharIndex(charIndex) || GetMeterialIndex(charIndex) != materialIndex)
                continue;

            int vertexIndex = GetVertexIndex(charIndex);

            if (type == meshChangeType.vertices || type == meshChangeType.all)
                Array.Copy(meshInfo.vertices, vertexIndex, targetMeshInfo.vertices, vertexIndex, 4);

            if (type == meshChangeType.colors || type == meshChangeType.all)
                Array.Copy(meshInfo.colors32, vertexIndex, targetMeshInfo.colors32, vertexIndex, 4);
        }

        if (type == meshChangeType.vertices || type == meshChangeType.all)
            targetMeshInfo.mesh.vertices = targetMeshInfo.vertices;

        if (type == meshChangeType.colors || type == meshChangeType.all)
            targetMeshInfo.mesh.colors32 = targetMeshInfo.colors32;
    }

    private void CopyBaseMaterialToWork(int materialIndex)
    {
        if (!IsValidMaterialIndex(materialIndex))
            return;

        CopyArray(baseMesh[materialIndex].vertices, workMesh[materialIndex].vertices);
        CopyArray(baseMesh[materialIndex].colors32, workMesh[materialIndex].colors32);
    }

    private void CopyBaseToWork()
    {
        if (baseMesh == null || workMesh == null)
            return;

        for (int i = 0; i < Mathf.Min(baseMesh.Length, workMesh.Length); i++)
        {
            CopyArray(baseMesh[i].vertices, workMesh[i].vertices);
            CopyArray(baseMesh[i].colors32, workMesh[i].colors32);
        }
    }

    private void CopyArray<T>(T[] source, T[] target)
    {
        if (source == null || target == null)
            return;

        Array.Copy(source, target, Mathf.Min(source.Length, target.Length));
    }

    private bool IsValidMaterialIndex(int materialIndex)
    {
        return materialIndex >= 0 &&
               text != null &&
               text.textInfo != null &&
               materialIndex < text.textInfo.meshInfo.Length &&
               baseMesh != null &&
               materialIndex < baseMesh.Length &&
               workMesh != null &&
               materialIndex < workMesh.Length;
    }

    private void ApplyOffsets()
    {
        foreach (var pair in offsets)
        {
            int charIndex = pair.Key;
            if (!IsValidCharIndex(charIndex))
                continue;

            FourVector3 change = pair.Value;
            int materialIndex = GetMeterialIndex(charIndex);
            int vertexIndex = GetVertexIndex(charIndex);

            Vector3[] vertices = workMesh[materialIndex].vertices;
            Vector3[] original = baseMesh[materialIndex].vertices;

            vertices[vertexIndex + 0] = original[vertexIndex + 0] + change.Get(0);
            vertices[vertexIndex + 1] = original[vertexIndex + 1] + change.Get(1);
            vertices[vertexIndex + 2] = original[vertexIndex + 2] + change.Get(2);
            vertices[vertexIndex + 3] = original[vertexIndex + 3] + change.Get(3);
        }
    }

    private void ApplyStyleModules()
    {
        foreach (TextModule module in textConfig.GetStyleModules())
        {
            module.OnStyle(this, text);
        }
    }

    public void PublishSet(int charIndex, meshChangeType type)
    {
        if (!IsValidCharIndex(charIndex))
            return;

        int materialIndex = GetMeterialIndex(charIndex);
        if (currentAdd.TryGetValue(materialIndex, out var addType))
        {
            currentAddChars.Add(charIndex);
            MergeMeshChange(currentAdd, materialIndex, addType == type ? type : meshChangeType.all);
            return;
        }

        MergeMeshChange(currentSet, materialIndex, type);
    }

    public void PublishAdd(int charIndex, meshChangeType type)
    {
        if (!IsValidCharIndex(charIndex))
            return;

        int materialIndex = GetMeterialIndex(charIndex);
        currentAddChars.Add(charIndex);
        if (currentSet.TryGetValue(materialIndex, out var setType))
        {
            MergeMeshChange(currentAdd, materialIndex, setType == type ? type : meshChangeType.all);
            currentSet.Remove(materialIndex);
            return;
        }

        MergeMeshChange(currentAdd, materialIndex, type);
    }

    private void MergeMeshChange(Dictionary<int, meshChangeType> changes, int materialIndex, meshChangeType type)
    {
        if (changes.TryGetValue(materialIndex, out var currentType))
        {
            changes[materialIndex] = currentType == type ? type : meshChangeType.all;
        }
        else
        {
            changes[materialIndex] = type;
        }
    }

    private bool IsValidCharIndex(int charIndex)
    {
        if (text == null || text.textInfo == null || charIndex < 0 || charIndex >= text.textInfo.characterCount)
            return false;

        TMP_CharacterInfo charInfo = text.textInfo.characterInfo[charIndex];
        if (!charInfo.isVisible)
            return false;

        int materialIndex = charInfo.materialReferenceIndex;
        int vertexIndex = charInfo.vertexIndex;
        if (!IsValidMaterialIndex(materialIndex))
            return false;

        return baseMesh[materialIndex].colors32 != null &&
               workMesh[materialIndex].vertices != null &&
               vertexIndex >= 0 &&
               vertexIndex + 3 < baseMesh[materialIndex].colors32.Length &&
               vertexIndex + 3 < baseMesh[materialIndex].vertices.Length &&
               vertexIndex + 3 < workMesh[materialIndex].vertices.Length;
    }

    private void ToEnter()
    {
        ChangeType(RunActionType.Enter);
        typeExit -= ToEnter;
    }

    private void ToExit()
    {
        ChangeType(RunActionType.Exit);
        typeExit -= ToExit;
    }

    private void ToEnd()
    {
        ChangeType(RunActionType.EndUpdate);
        typeExit -= ToEnd;
    }

    private void ToEndUpdateExit()
    {
        print("textEnd");
        isPlaying = false;
        typeExit -= ToEndUpdateExit;
        OnEndUpdateFinish?.Invoke();
        OnEndUpdateFinish = null;
    }

    #endregion
}

public enum meshChangeType
{
    vertices,
    colors,
    all,
}

public class FourVector3
{
    private readonly List<Vector3> vector3s = new()
    {
        Vector3.zero,
        Vector3.zero,
        Vector3.zero,
        Vector3.zero
    };

    public Vector3 Get(int i)
    {
        return vector3s[i];
    }

    public void Add(int index, Vector3 offset)
    {
        vector3s[index] += offset;
    }

    public void AllAdd(Vector3 offset)
    {
        for (int i = 0; i < 4; i++)
            vector3s[i] += offset;
    }
}
