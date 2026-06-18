using TMPro;
using UnityEngine;

[System.Serializable]
public class ShowTextModule : TextModule
{
    public override void OnEnter(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        player.ShowChar(index, 1);
    }
}

[System.Serializable]
public class InstantEnterTextModule : TextModule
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

[System.Serializable]
public class DelayWaitTextModule : TextModule
{
    public float Delay = 0.05f;
    private float time;

    public override void OnWaitUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        if (index >= Start + Length)
        {
            time = 0f;
            UnRegister(player, RunActionType.WaitUpdate);
            return;
        }

        time += timer;

        if (time < Delay)
            return;

        time = 0f;
        player.WaitUpdateExit();
    }
}

[System.Serializable]
public class HideTextModule : TextModule
{
    public override void OnExit(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        player.HideChar(index, 1);
    }
}

[System.Serializable]
public class InstantEndTextModule : TextModule
{
    public override void OnEndUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        player.HideChar(Start, Length);
        UnRegister(player, RunActionType.EndUpdate);
        player.EndUpdateExit();
        Debug.Log("ModuleExit");
    }
}

[System.Serializable]
public class FadeOutEndTextModule : TextModule
{
    public float Duration = 0.2f;
    private float time;

    public override void OnEndUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        time += timer;
        float progress = Duration <= 0f ? 1f : Mathf.Clamp01(time / Duration);

        player.AlphaSet(Start, Length, 1f - progress);

        if (progress < 1f)
            return;

        player.HideChar(Start, Length);
        time = 0f;
        UnRegister(player, RunActionType.EndUpdate);
        player.EndUpdateExit();
        
    }
}

[System.Serializable]
public class OffsetTextModule : TextModule
{
    public Vector3 Offset = new(0f, 12f, 0f);

    public override void OnUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        if (index >= Start + Length)
        {
            UnRegister(player, RunActionType.Update);
            return;
        }

        player.OffsetAdd(Start, Length, Offset);
    }
}

[System.Serializable]
public class ColorTextModule : TextModule
{
    public Color Color = Color.white;

    public override void OnStyle(TextPlayer player, TextMeshProUGUI text)
    {
        player.ColorSet(Start, Length, Color);
    }
}
