using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public delegate void TextModuleAction(TextPlayer player, TextMeshProUGUI text, int index, float timer);

[Serializable]
public class TextModule
{
    public int Start;
    public int Length;

    public virtual void Register(Dictionary<RunActionType, List<TextModule>> runActions)
    {
        RegisterAction();
        AddAction(WaitUpdate, RunActionType.WaitUpdate, runActions);
        AddAction(Enter, RunActionType.Enter, runActions);
        AddAction(EnterUpdate, RunActionType.EnterUpdate, runActions);
        AddAction(Update, RunActionType.Update, runActions);
        AddAction(Exit, RunActionType.Exit, runActions);
        AddAction(EndUpdate, RunActionType.EndUpdate, runActions);
    }

    public void AddAction(TextModuleAction action, RunActionType runActionType, Dictionary<RunActionType, List<TextModule>> runActions)
    {
        if (action != null)
        {
            if (runActions.TryGetValue(runActionType, out var actions))
            {
                actions.Add(this);
            }
            else
            {
                runActions[runActionType] = new()
                {
                    this
                };
            }
        }
    }
    public void RegisterAction()
    {
        ClearActions();
        if (IsOverride(nameof(OnWaitUpdate))) WaitUpdate += OnWaitUpdate;
        if (IsOverride(nameof(OnEnter))) Enter += OnEnter;
        if (IsOverride(nameof(OnEnterUpdate))) EnterUpdate += OnEnterUpdate;
        if (IsOverride(nameof(OnUpdate))) Update += OnUpdate;
        if (IsOverride(nameof(OnExit))) Exit += OnExit;
        if (IsOverride(nameof(OnEndUpdate))) EndUpdate += OnEndUpdate;
    }
    public void UnRegister(TextPlayer player,RunActionType actionType)
    {
        player.Unregister(this,actionType);
    }

    public void ClearActions()
    {
        WaitUpdate = null;
        Enter = null;
        EnterUpdate = null;
        Update = null;
        Exit = null;
        EndUpdate = null;
    }

    private bool IsOverride(string Name)
    {
        Type type=GetType();
        var method=type.GetMethod(Name);
        return method!=null&&method.DeclaringType!=typeof(TextModule);
    }
    [NonSerialized]
    public TextModuleAction WaitUpdate;
    [NonSerialized]
    public TextModuleAction Enter;
    [NonSerialized]
    public TextModuleAction EnterUpdate;
    [NonSerialized]
    public TextModuleAction Update;
    [NonSerialized]
    public TextModuleAction Exit;
    [NonSerialized]
    public TextModuleAction EndUpdate;
    public virtual void OnWaitUpdate(TextPlayer player, TextMeshProUGUI text,int index,float timer)
    {
        
    }
    public virtual void OnEnter(TextPlayer player, TextMeshProUGUI text,int index,float timer)
    {
        
    }
    public virtual void OnEnterUpdate(TextPlayer player, TextMeshProUGUI text,int index,float timer)
    {
        
    }
    public virtual void OnUpdate(TextPlayer player, TextMeshProUGUI text,int index,float timer)
    {
        
    }
    public virtual void OnExit(TextPlayer player, TextMeshProUGUI text,int index,float timer)
    {
        
    }
    public virtual void OnEndUpdate(TextPlayer player, TextMeshProUGUI text,int index,float timer)
    {
        
    }

    public virtual void OnStyle(TextPlayer player, TextMeshProUGUI text)
    {
        
    }
}
