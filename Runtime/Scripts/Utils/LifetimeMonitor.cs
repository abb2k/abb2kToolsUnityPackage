using UnityEngine;
using UnityEngine.Events;

public class LifetimeMonitor : MonoBehaviour
{
    public event UnityAction OnDestroyEvent;
    public event UnityAction OnEnableEvent;
    public event UnityAction OnDisableEvent;

    private void OnDestroy()
    {
        OnDestroyEvent?.Invoke();
    }

    void OnEnable()
    {
        OnEnableEvent?.Invoke();
    }

    void OnDisable()
    {
        OnDisableEvent?.Invoke();
    }
}