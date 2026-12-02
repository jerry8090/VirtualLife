namespace VirtualLife.Persistence
{
    /// <summary>Anything that wants its state saved. Only explicitly registered objects are ever serialized.</summary>
    public interface IPersistentObject
    {
        /// <summary>Stable, unique id (GUID string) that survives restarts.</summary>
        string PersistentId { get; }
        string SceneName { get; }
        /// <summary>Short type tag stored next to the state (diagnostics / future migration).</summary>
        string StateType { get; }
        string CaptureState();
        void RestoreState(string stateJson);
    }
}
