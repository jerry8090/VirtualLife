using System;
using UnityEngine;
using UnityEngine.Events;

namespace VirtualLife.Persistence
{
    /// <summary>
    /// Reference persistent object: a remembered on/off state (door open, switch on, item collected...).
    /// Call Set/Toggle from any interaction code or a UnityEvent. Optionally shows/hides a target object
    /// and raises onValueApplied(bool) both on change and on restore, so a door can animate or snap.
    /// </summary>
    public sealed class PersistentBoolState : PersistentObjectBase
    {
        [Serializable] private sealed class Dto { public bool value; }

        [SerializeField] private bool defaultValue;
        [Tooltip("Optional object whose active state follows the value. Must NOT be this component's own GameObject.")]
        [SerializeField] private GameObject target;
        [SerializeField] private bool targetActiveWhenTrue = true;
        [SerializeField] private UnityEvent<bool> onValueApplied;

        private bool value;

        public override string StateType => "bool";
        public bool Value => value;

        protected override void Awake() { base.Awake(); value = defaultValue; }

        protected override void Start()
        {
            base.Start();
            if (!WasRestored) Apply(value);
        }

        public void Set(bool newValue)
        {
            if (newValue == value) return;
            value = newValue;
            Apply(value);
            MarkDirty();
        }

        public void Toggle() => Set(!value);

        public override string CaptureState() => JsonUtility.ToJson(new Dto { value = value });

        protected override void ApplyState(string stateJson)
        {
            Dto d = string.IsNullOrEmpty(stateJson) ? null : JsonUtility.FromJson<Dto>(stateJson);
            if (d == null) return;
            value = d.value;
            Apply(value);
        }

        private void Apply(bool v)
        {
            if (target != null && target != gameObject) target.SetActive(v == targetActiveWhenTrue);
            onValueApplied?.Invoke(v);
        }
    }
}
