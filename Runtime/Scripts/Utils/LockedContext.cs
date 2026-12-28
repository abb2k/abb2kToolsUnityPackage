using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Abb2kTools.Utils
{
    [System.Serializable]
    public abstract class ActionContext<V, A, T> : System.IDisposable
    {
        private V _value = default;

        private readonly System.Func<T, V> _getter;
        private LifetimeMonitor _lifetime;
        protected A[] setters;

        public ActionContext(System.Func<T, V> getter, params A[] setters)
        {
            _getter = getter;
            this.setters = setters;

            Subscribe();
        }

        protected abstract void Subscribe();

        protected abstract void Unsubscribe();

        protected void OnRecieved(T value)
        {
            _value = _getter(value);
        }

        protected void ResetValue()
        {
            _value = default;
        }

        public void BindGameobject(GameObject gameObject)
        {
            ReleaseGameobject();

            _lifetime = gameObject.AddComponent<LifetimeMonitor>();
            _lifetime.hideFlags = HideFlags.HideInInspector;
            _lifetime.OnDestroyEvent += Unsubscribe;
            _lifetime.OnEnableEvent += Subscribe;
            _lifetime.OnDisableEvent += Unsubscribe;

            if (gameObject.activeInHierarchy)
                Subscribe();
            else
                Unsubscribe();
        }

        public void Dispose()
        {
            ReleaseGameobject();
            Unsubscribe();
        }

        private void ReleaseGameobject()
        {
            if (_lifetime == null) return;

            _lifetime.OnDestroyEvent -= Unsubscribe;
            _lifetime.OnEnableEvent -= Subscribe;
            _lifetime.OnDisableEvent -= Unsubscribe;
            Object.Destroy(_lifetime);
            _lifetime = null;
        }

        public V Value => _value;
    }

    [System.Serializable]
    public sealed class LockedActionContext<V, T> : ActionContext<V, UnityEvent<T>, T>
    {
        public LockedActionContext(System.Func<T, V> getter, params UnityEvent<T>[] setters) : base(getter, setters) {}

        public LockedActionContext(GameObject gameObject, System.Func<T, V> getter, params UnityEvent<T>[] setters) : this(getter, setters)
        {
            BindGameobject(gameObject);
        }

        protected override void Subscribe()
        {
            for (var i = 0; i < setters.Length; i++)
            {
                setters[i]?.RemoveListener(OnRecieved);
                setters[i]?.AddListener(OnRecieved);
            }
        }

        protected override void Unsubscribe()
        {
            for (var i = 0; i < setters.Length; i++)
            {
                setters[i]?.RemoveListener(OnRecieved);
            }
        }
    }

    [System.Serializable]
    public sealed class LockedInputContext<V> : ActionContext<V, InputActionReference, InputAction.CallbackContext>
    {
        public LockedInputContext(System.Func<InputAction.CallbackContext, V> getter, params InputActionReference[] setters) : base(getter, setters)
        {
            for (var i = 0; i < setters.Length; i++)
            {
                if (setters[i] == null || setters[i].action == null)
                    Debug.LogWarning($"{nameof(LockedInputContext<V>)}: InputActionReference at index {i} is not assigned.");
            }
        }

        public LockedInputContext(GameObject gameObject, System.Func<InputAction.CallbackContext, V> getter, params InputActionReference[] setters) : this(getter, setters)
        {
            BindGameobject(gameObject);
        }

        protected override void Subscribe()
        {
            for (var i = 0; i < setters.Length; i++)
            {
                if (setters[i] == null || setters[i].action == null) continue;

                var action = setters[i].action;
                Remove(action);
                action.started += OnRecieved;
                action.performed += OnRecieved;
                action.canceled += OnRecieved;
            }
        }

        protected override void Unsubscribe()
        {
            for (var i = 0; i < setters.Length; i++)
            {
                if (setters[i] == null || setters[i].action == null) continue;

                Remove(setters[i].action);
            }

            ResetValue();
        }

        private void Remove(InputAction action)
        {
            action.started -= OnRecieved;
            action.performed -= OnRecieved;
            action.canceled -= OnRecieved;
        }
    }
}