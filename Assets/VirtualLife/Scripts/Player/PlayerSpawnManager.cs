using UnityEngine;
using VirtualLife.CameraRig;
using VirtualLife.Core;
using VirtualLife.Persistence;
using VirtualLife.UI;
using VirtualLife.World;

namespace VirtualLife.Player
{
    /// <summary>
    /// Scene-level spawner (lives in CommunityOne, not DontDestroyOnLoad, so nothing outlives the
    /// scene). Spawns exactly one player, wires the camera and mobile controls, restores the saved
    /// position when it is valid (otherwise uses the SpawnPoint), and handles respawns.
    /// </summary>
    public sealed class PlayerSpawnManager : MonoBehaviour
    {
        [SerializeField] private PlayerController playerPrefab;
        [SerializeField] private SpawnPoint spawnPoint;
        [SerializeField] private ThirdPersonCameraController cameraRig;
        [SerializeField] private MobileControlsUI mobileControls; // optional

        private PlayerController player;

        private void Start() => Spawn();

        private void OnDestroy()
        {
            if (player != null) player.FellOutOfWorld -= Respawn;
        }

        private void Spawn()
        {
            if (player != null) return;
            if (spawnPoint == null) { Debug.LogError("[Spawn] No SpawnPoint assigned; using this object's transform.", this); }
            if (cameraRig == null) { Debug.LogError("[Spawn] No camera rig assigned.", this); return; }

            // Adopt an existing player instead of ever creating a duplicate.
            player = FindAnyObjectByType<PlayerController>();
            if (player == null)
            {
                if (playerPrefab == null) { Debug.LogError("[Spawn] No player prefab assigned.", this); return; }
                player = Instantiate(playerPrefab);
                player.name = "Player";
            }

            ResolvePlacement(out Vector3 position, out float yaw);
            Place(position, yaw);
            cameraRig.SetTarget(player.CameraTarget, player.InputSource);
            cameraRig.Snap(yaw);
            player.SetCameraTransform(cameraRig.transform);
            if (mobileControls != null) mobileControls.Bind(player.VirtualSink);
            player.FellOutOfWorld += Respawn;

            // Player and scene are ready: saving/restoring of world state starts here.
            CoreServices.Saves?.AttachPlayer(player, gameObject.scene.name, position, yaw);
        }

        private Transform SpawnTransform => spawnPoint != null ? spawnPoint.transform : transform;
        private Vector3 DefaultPosition => SpawnTransform.position + Vector3.up * 0.05f;
        private float DefaultYaw => SpawnTransform.eulerAngles.y;

        /// <summary>Saved position if it passes validation against the live scene, else the default spawn.</summary>
        private void ResolvePlacement(out Vector3 position, out float yaw)
        {
            position = DefaultPosition; yaw = DefaultYaw;
            SaveManager saves = CoreServices.Saves;
            if (saves == null || !saves.TryGetSavedPlacement(gameObject.scene.name, out Vector3 savedPos, out float savedYaw)) return;

            if (SpawnValidator.TryValidate(savedPos, DefaultPosition, player.transform, out Vector3 safe, out string reason))
            {
                position = safe; yaw = savedYaw;
                Debug.Log($"[Spawn] Restored saved position {safe} yaw {savedYaw:0}.");
            }
            else Debug.LogWarning($"[Spawn] Saved position rejected ({reason}); using the default spawn.");
        }

        private void Place(Vector3 position, float yaw)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false; // required to teleport a CharacterController
            player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
            player.Movement.ResetMotion();
        }

        private void Respawn()
        {
            if (player == null) return;
            Place(DefaultPosition, DefaultYaw);
            cameraRig.Snap(DefaultYaw);
        }
    }
}
