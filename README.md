# BD Text Plugin 使用说明

这是一个基于 TextMeshPro 的文字 Timeline 系统。它用 `TextConfig` 描述文本和效果模块，用 `TextPlayer` 按字符推进播放流程，并通过修改 TMP 字符顶点和颜色实现显隐、淡入、偏移、震动、波浪等效果。

## 目录结构

```text
BD_TextPlugin/
  Runtime/
    TextConfig.cs
    TextPlayer.cs
    TextModule.cs
    BuiltinTextModules.cs
    Modules/
  Editor/
    TextTimelineEditorWindow.cs
    TextModuleScriptCreator.cs
  Samples/
    Text/
```

- `Runtime/`：运行时代码，包含播放器、配置、模块基类和内置模块。
- `Editor/`：编辑器窗口和模块脚本创建工具。
- `Samples/Text/`：示例 `TextConfig` 资源。

## 基本使用

1. 在场景里创建一个带 `TextMeshProUGUI` 的对象。
2. 给对象或控制对象挂上 `TextPlayer`。
3. 给 `TextPlayer.text` 赋值为目标 `TextMeshProUGUI`。
4. 创建或选择一个 `TextConfig`，赋给 `TextPlayer.textConfig`。
5. 调用 `TextPlayer.Play()` 开始播放。

编辑器窗口入口：

```text
Tools/Text Timeline/Window
```

模块脚本创建入口：

```text
Assets/Create/Text Timeline
```

新建模块脚本默认生成到：

```text
Assets/TextTimelineModules
```

## 工作流程

`TextConfig` 保存文本内容和模块轨道：

- `context`：要播放的文本。
- `Tracks`：按轨道保存模块。
- `Modules`：运行时使用的扁平模块列表。
- `runActionBuckets`：编辑器预构建的运行阶段索引。

`TextPlayer.Play()` 的主要流程：

1. 检查 `textConfig` 和 `TextMeshProUGUI` 是否存在。
2. 实例化一份 `TextConfig`，避免运行时修改原始资源。
3. 重置运行状态。
4. 加载或构建 `RunActions`。
5. 设置 TMP 文本内容并强制刷新网格。
6. 复制 TMP 网格数据到 `originalMesh`、`baseMesh`、`workMesh`。
7. 执行 Style 模块。
8. 根据 `IsVisible` 决定初始是否隐藏文字。
9. 开始播放。

播放时 `currentIndex` 表示当前字符索引，`currentType` 表示当前阶段。每个字符按下面的生命周期推进：

```text
WaitUpdate -> Enter -> EnterUpdate -> Exit
```

所有字符播放完成后进入：

```text
Update
```

外部调用 `End()` 后进入：

```text
EndUpdate
```

`WaitUpdate`、`EnterUpdate`、`EndUpdate` 可以持续多帧。`Enter` 和 `Exit` 通常是一次性阶段。

如果某个阶段没有对应模块，系统会在同一帧跳过空阶段，保证播放连贯。

## 模块注册机制

模块继承自 `TextModule`。系统会检查模块重写了哪些函数，并注册到对应阶段：

```csharp
OnWaitUpdate  -> RunActionType.WaitUpdate
OnEnter       -> RunActionType.Enter
OnEnterUpdate -> RunActionType.EnterUpdate
OnUpdate      -> RunActionType.Update
OnExit        -> RunActionType.Exit
OnEndUpdate   -> RunActionType.EndUpdate
OnStyle       -> Style 模块，播放初始化时执行
```

模块有两个基础字段：

```csharp
public int Start;
public int Length;
```

`Start` 表示模块从哪个字符索引开始生效。`Length` 表示模块控制的字符长度。

运行时，`TextPlayer` 会在 `currentIndex >= module.Start` 时把模块注册进对应阶段。注册后模块会持续存在，直到模块自己调用：

```csharp
UnRegister(player, RunActionType.EnterUpdate);
```

注意：`WaitUpdateExit()`、`EnterUpdateExit()`、`EndUpdateExit()` 只表示当前生命周期阶段可以继续往下走，不等于把模块从回调列表里移除。只要模块仍然注册在某个阶段里，后续字符进入同一阶段时它还会继续执行。因此持续阶段模块通常需要在完成后，或者 `index >= Start + Length` 时，主动调用 `UnRegister()` 注销自己。

## 脏区更新机制

系统不在模块 API 里直接提交 TMP 网格，而是先记录脏区，再在 `LateUpdate()` 统一提交。

内部维护三份网格：

- `originalMesh`：TMP 初始网格备份。
- `baseMesh`：基础网格，保存持久状态，比如显示、隐藏、颜色、透明度。
- `workMesh`：工作网格，保存当帧临时叠加效果，比如偏移、震动、波浪。

脏区分两类：

```csharp
currentSet
currentAdd
currentAddChars
offsets
```

### Set 类修改

Set 表示持久修改，会写入 `baseMesh`。

例如：

```csharp
ShowChar()
HideChar()
AlphaSet()
ColorSet()
```

这些 API 修改 `baseMesh` 后调用内部的 `PublishSet()` 标记脏区。真正写回 TMP 发生在：

```csharp
LateUpdate() -> ApplyCurrentSet()
```

适合用 Set 的效果：

- 字符显示/隐藏
- 基础颜色
- 基础透明度
- 需要保留到后续帧的状态

### Add 类修改

Add 表示临时叠加修改，不会改变 `baseMesh`，而是写入 `workMesh`。

例如：

```csharp
OffsetAdd()
OffsetReset()
```

这些 API 会记录本帧偏移和脏字符。真正写回 TMP 发生在：

```csharp
LateUpdate() -> ApplyCurrentAdd()
```

每帧提交后会清空：

```csharp
currentAdd
currentAddChars
offsets
```

适合用 Add 的效果：

- 震动
- 波浪
- 飘动
- 单帧偏移叠加

注意：如果某一帧对字符做了 Add 偏移，下一帧没有继续 Add 或 Reset，它在 TMP 上可能会保持上一帧视觉状态，直到该字符再次被更新。

## 模块可用 API

### 生命周期

```csharp
player.WaitUpdateExit();
player.EnterUpdateExit();
player.End();
player.EndUpdateExit();
UnRegister(player, RunActionType.EnterUpdate);
```

- `WaitUpdateExit()`：请求从 `WaitUpdate` 进入 `Enter`。
- `EnterUpdateExit()`：请求从 `EnterUpdate` 进入 `Exit`。
- `End()`：请求进入整体结束阶段 `EndUpdate`。
- `EndUpdateExit()`：结束 `EndUpdate`，停止播放器。
- `UnRegister()`：注销当前模块在指定阶段的回调。

### 可见性

```csharp
player.IsVisible(index);
player.ShowChar(start, length);
player.HideChar(start, length);
```

`ShowChar()` 和 `HideChar()` 本质是修改字符四个顶点的 alpha，并标记颜色脏区。它们属于持久 Set 类修改。

### 变换

```csharp
player.OffsetAdd(start, length, offset);
player.OffsetAdd(start, length, vertexOffsetIndex, offset);
player.OffsetReset(start, length);
```

`OffsetAdd()` 属于临时 Add 类修改。它不会改变 `baseMesh`。

`vertexOffsetIndex` 用于只移动某个顶点：

```text
0, 1, 2, 3
```

分别对应一个 TMP 字符四边形的四个顶点。

### 颜色和透明度

```csharp
player.AlphaSet(start, length, alpha);
player.ColorSet(start, length, color);
player.ColorSet(start, length, vertexOffsetIndex, color);
```

这些属于持久 Set 类修改。

当前 `AlphaSet()` 内部使用的最大 alpha 基准是 `128`：

```csharp
byte ap = 128;
```

所以 `AlphaSet(start, length, 1f)` 的结果是半透明上限。如果希望完全不透明，可以把基准改为 `255`。

### 网格索引

```csharp
player.GetMeterialIndex(charIndex);
player.GetVertexIndex(charIndex);
```

用于获取 TMP 字符所在材质索引和顶点索引。一般模块不需要直接调用，除非要写更底层的网格效果。

## 如何写一个模块

模块必须：

1. 继承 `TextModule`。
2. 加 `[System.Serializable]`。
3. 重写需要的生命周期函数。
4. 在持续阶段完成后主动注销或调用退出 API。
5. 如果模块只控制 `Start, Length` 范围，超过范围时必须注销自己。

### 示例：逐字立即显示

```csharp
using TMPro;
using UnityEngine;

[System.Serializable]
public class MyInstantEnter : TextModule
{
    public override void OnEnterUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        if (index >= Start + Length)
        {
            UnRegister(player, RunActionType.EnterUpdate);
            return;
        }

        player.ShowChar(index, 1);
        player.EnterUpdateExit();
    }
}
```

这个模块放在 Enter Effect 轨道中。当前字符显示后立刻进入 `Exit`。

### 示例：一段文字淡入

```csharp
using TMPro;
using UnityEngine;

[System.Serializable]
public class SegmentFadeIn : TextModule
{
    public float Duration = 0.3f;
    private float time;

    public override void OnEnterUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        if (index >= Start + Length)
        {
            time = 0f;
            UnRegister(player, RunActionType.EnterUpdate);
            return;
        }

        time += timer;
        float progress = Duration <= 0f ? 1f : Mathf.Clamp01(time / Duration);

        player.ShowChar(Start, Length);
        player.AlphaSet(Start, Length, progress);

        if (progress < 1f)
            return;

        time = 0f;
        UnRegister(player, RunActionType.EnterUpdate);
        player.EnterUpdateExit();
    }
}
```

这个模块会让 `Start` 到 `Start + Length - 1` 的字符一起淡入。

完成后注销自己，否则它会继续留在 `EnterUpdate` 阶段，影响后续字符。

### 示例：持续波浪

```csharp
using TMPro;
using UnityEngine;

[System.Serializable]
public class SimpleWave : TextModule
{
    public float Strength = 4f;
    public float Speed = 8f;
    private float time;

    public override void OnUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        if (index < Start)
            return;

        time += timer;

        for (int i = Start; i < Start + Length; i++)
        {
            float y = Mathf.Sin(time * Speed + i) * Strength;
            player.OffsetAdd(i, 1, Vector3.up * y);
        }
    }
}
```

这个模块放在 Normal Effect 轨道中。只要文本播放到 `Start` 之后，它会持续执行。

## 编写模块时的注意事项

- `OnEnterUpdate()`、`OnWaitUpdate()`、`OnEndUpdate()` 如果用于等待动画完成，完成后要调用对应退出 API。
- 退出 API 不会自动注销模块；模块不再需要时，应调用 `UnRegister()` 注销。
- 范围型模块建议在函数开头判断 `index >= Start + Length`，超过持续字符后立即注销。
- 整段式模块可以一次处理 `Start, Length` 范围内的字符。
- `currentIndex` 仍然按字符推进；如果整段模块完成后注销，后续空阶段会在同一帧快速跳过。
- 空格、换行等 TMP 不可见字符不会被网格 API 修改，因为 `IsValidCharIndex()` 会跳过不可见字符。
- 不建议模块直接修改 TMP 网格数组，应优先使用 `TextPlayer` 提供的 API。

## 打包说明

当前插件保持全局命名空间，并且没有使用 asmdef。这样可以兼容现有 `TextConfig` 和 `[SerializeReference]` 模块资源中的 `Assembly-CSharp` 类型记录。

如果要导出 `.unitypackage`，选择：

```text
Assets/BD_TextPlugin
```

如果以后要改成正式 UPM 包，需要再处理：

- namespace
- asmdef
- `package.json`
- 已有 ScriptableObject 资源的类型迁移
