using System;
using System.Collections.Generic;
using UnityEngine;

namespace VirtualLife.Persistence
{
    /// <summary>One persistent object's state. 'state' is opaque JSON owned by that object type.</summary>
    [Serializable]
    public sealed class PersistentObjectData
    {
        public string id;
        public string type;
        public string state;
    }

    [Serializable]
    public sealed class SceneWorldData
    {
        public string sceneName;
        public List<PersistentObjectData> objects = new();

        public PersistentObjectData Find(string id)
        {
            for (int i = 0; i < objects.Count; i++)
                if (objects[i] != null && objects[i].id == id) return objects[i];
            return null;
        }
    }

    /// <summary>World data is kept per scene, separate from player data (future server authority can own it).</summary>
    [Serializable]
    public sealed class WorldSaveData
    {
        public List<SceneWorldData> scenes = new();

        public SceneWorldData GetScene(string sceneName, bool create)
        {
            for (int i = 0; i < scenes.Count; i++)
                if (scenes[i] != null && scenes[i].sceneName == sceneName) return scenes[i];
            if (!create) return null;
            var s = new SceneWorldData { sceneName = sceneName };
            scenes.Add(s);
            return s;
        }

        public PersistentObjectData Find(string sceneName, string id) => GetScene(sceneName, false)?.Find(id);
    }

    [Serializable]
    public sealed class PlayerSaveData
    {
        public string sceneName;
        public bool hasPosition;
        public Vector3 position;
        public float yawDegrees;
        /// <summary>Accumulated application time for this profile (the only "progress" value that exists today).</summary>
        public long playTimeSeconds;
    }

    [Serializable]
    public sealed class SaveData
    {
        public const int CurrentVersion = 1;

        public int version = CurrentVersion;
        public string slotId = "default";
        /// <summary>Stable id for this player profile; future servers can key authority on it.</summary>
        public string playerId;
        public string createdUtc;
        public string savedUtc;
        public long saveCount;
        public PlayerSaveData player = new();
        public WorldSaveData world = new();
    }

    /// <summary>Tunable save behaviour. Serialized on GameBootstrapper.</summary>
    [Serializable]
    public sealed class SaveSettings
    {
        [Tooltip("Seconds between autosaves while in a world. 0 disables the timer.")]
        [Min(0f)] public float autosaveIntervalSeconds = 60f;
        [Tooltip("Minimum seconds between non-forced saves (debounces world-change saves).")]
        [Min(1f)] public float minSecondsBetweenSaves = 5f;
        public bool saveOnPause = true;
        public bool saveOnSceneChange = true;
    }
}
