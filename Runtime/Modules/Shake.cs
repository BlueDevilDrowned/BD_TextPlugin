using System.Numerics;
using TMPro;
using UnityEngine;
using Vector3 = UnityEngine.Vector3;

[System.Serializable]
public class Shake : TextModule
{
    public float Strength=1;
    public float refreshRate=0.05f;
    private float time=0;
    public override void OnEnter(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
    }

    public override void OnUpdate(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
        if(index<Start)return;

        int end=Start+Length;
        time+=timer;
        if(time>=refreshRate)
        {
            for(int i=Start;i<end;i++)
            {
                player.OffsetAdd(i,1,Strength*RandomShake());
            }
            time=0;
        }
        

    }
    private Vector3 RandomShake()
    {
        return new Vector3(Random.Range(-1,2),Random.Range(-1,2),0);
    }

    public override void OnExit(TextPlayer player, TextMeshProUGUI text, int index, float timer)
    {
    }
}
