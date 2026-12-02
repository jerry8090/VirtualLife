using System;
using UnityEngine;
using VirtualLife.Core;

namespace VirtualLife.Persistence
{
    /// <summary>
    /// Base for persistent world objects. Registers for its whole lifetime (Awake..OnDestroy) so a
    /// deactivated object is still saved. Put it on an always-active GameObject.
    /// Derive and implement CaptureState/ApplyState; call MarkDirty() after a runtime change.
    /// </summary>
    public abstract class PersistentObjectBase : MonoBehaviour, IPersistentObject
    {
        [SerializeField] private string persistentId;

        private bool registered;

        public string PersistentId => persistentId;
        public string SceneName => gameObject.scene.name;
        public abstract string StateType { get; }
        protected bool IsRestoring { get; private set; }
        protected bool WasRestored { get; private set; }

        public abstract string CaptureState();
        protected abstract void ApplyState(string stateJson);

        public void RestoreState(string stateJson)
        {
            IsRestoring = true;
            try { ApplyState(stateJson); }
            finally { IsRestoring = false; }
        }

        protected virtual void Awake() => registered = PersistentRegistry.Register(this);

        // Restoring happens in Start so every other object has finished Awake (safe for UnityEvent targets).
        protected virtual void Start()
        {
            if (!registered) return;
            SaveManager saves = CoreServices.Saves;
            WasRestored = saves != null && saves.RestoreObject(this);
        }

        protected virtual void OnDestroy() { if (registered) PersistentRegistry.Unregister(this); }

        protected void MarkDirty()
        {
            if (!IsRestoring && registered) CoreServices.Saves?.RequestSave(name + " changed");
        }

        [ContextMenu("Regenerate Persistent ID")]
        private void RegenerateId()
        {
            persistentId = Guid.NewGuid().ToString("N");
#if UNITY_EDITOR
            UnityEditor.EditorUtility.SetDirty(this);
#endif
        }

#if UNITY_EDITOR
        private void Reset() => RegenerateId();

        private void OnValidate()
        {
            if (!string.IsNullOrEmpty(persistentId) || Application.isPlaying) return;
            if (UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this)) return; // ids belong to scene instances
            if (!gameObject.scene.IsValid() || string.IsNullOrEmpty(gameObject.scene.path)) return;
            persistentId = Guid.NewGuid().ToString("N");
            UnityEditor.EditorUtility.SetDirty(this);
            if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(this))
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
        }
#endif
    }
}
