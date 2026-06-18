using TMPro;
using UnityEngine;

[System.Serializable]
public class FlyIn : TextModule
{
    public float One_Duration = 0.25f;
    public float offsetStrength = 12f;

    private int activeIndex = -1;
    private float time;

    public override void OnEnterUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        if (index >= Start + Length)
        {
            UnRegister(player, RunActionType.EnterUpdate);
            return;
        }

        if (activeIndex != index)
        {
            activeIndex = index;
            time = 0f;
        }

        float progress = One_Duration <= 0f ? 1f : Mathf.Clamp01(time / One_Duration);

        if (!player.IsVisible(index))
            player.ShowChar(index, 1);

        player.AlphaSet(index, 1, progress);
        player.OffsetAdd(index, 1, (1f - progress) * offsetStrength * new Vector3(1f, -1f, 0f));

        if (progress < 1f)
        {
            time += timer;
            return;
        }

        player.AlphaSet(index, 1, 1f);
        player.OffsetReset(index, 1);
        time = 0f;
        activeIndex = -1;
        player.EnterUpdateExit();
    }
}
