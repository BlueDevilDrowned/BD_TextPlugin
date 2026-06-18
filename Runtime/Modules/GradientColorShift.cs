using TMPro;
using UnityEngine;

[System.Serializable]
public class GradientColorShift : TextModule
{
    public Color StartColor = Color.white;
    public float Speed = 0.2f;
    public float GradientLength = 8f;

    private float time;

    public override void OnUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        if (index < Start)
            return;

        time += timer;

        Color.RGBToHSV(StartColor, out float baseHue, out float saturation, out float value);
        float animatedHue = Mathf.Repeat(baseHue + time * Speed, 1f);
        float length = Mathf.Max(0.0001f, GradientLength);

        for (int i = 0; i < Length; i++)
        {
            float hue = Mathf.Repeat(animatedHue + i / length, 1f);
            Color color = Color.HSVToRGB(hue, saturation, value);
            color.a = StartColor.a;
            player.ColorSet(Start + i, 1, color);
        }
    }
}
