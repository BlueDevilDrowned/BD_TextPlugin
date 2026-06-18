using TMPro;
using UnityEngine;

[System.Serializable]
public class Wave : TextModule
{
    public int nums=10;
    public int Strength=2;
    public int Speed=1;
    private float time=0;
    public override void OnEnter(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
    }

    public override void OnUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        if(index<Start)return;

        time+=timer;
        for(int i=Start;i<Start+Length;i++)
        {
            player.OffsetAdd(i,1,Vector3.up*Strength*Mathf.Sin(time*Speed+360/nums*i));
        }


    }

    public override void OnExit(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
    }
}
