using UnityEngine;

namespace LastDays
{
    /// <summary>
    /// Opens a residential door for survivors and infected, and keeps it open
    /// until every tracked character has left the doorway.
    /// </summary>
    public sealed class BuildingDoor : MonoBehaviour
    {
        [SerializeField] private float openAngle = -105f;
        [SerializeField] private float turnSpeed = 8f;

        private bool wantsOpen;
        private Quaternion closedRotation;
        private Quaternion openRotation;
        // One actor can contribute multiple colliders (body, limb or child
        // hitboxes). Keep collider references so destroyed actors can be pruned.
        private readonly System.Collections.Generic.Dictionary<int,
            System.Collections.Generic.HashSet<Collider>> actorCollidersInside =
                new System.Collections.Generic.Dictionary<int, System.Collections.Generic.HashSet<Collider>>();
        private readonly System.Collections.Generic.List<int> actorsToRemove =
            new System.Collections.Generic.List<int>();
        private float nextOccupantRefreshAt;

        private void Awake()
        {
            if (float.IsNaN(openAngle) || float.IsInfinity(openAngle))
                openAngle = -105f;
            openAngle = Mathf.Clamp(openAngle, -170f, 170f);
            if (float.IsNaN(turnSpeed) || float.IsInfinity(turnSpeed))
                turnSpeed = 8f;
            turnSpeed = Mathf.Clamp(turnSpeed, 0.1f, 30f);

            closedRotation = transform.localRotation;
            openRotation = closedRotation * Quaternion.Euler(0f, openAngle, 0f);
        }

        private void Update()
        {
            // Doorway occupancy changes rarely. Check stale colliders on a short
            // unscaled interval instead of scanning every actor on every frame.
            if (Time.unscaledTime >= nextOccupantRefreshAt)
            {
                nextOccupantRefreshAt = Time.unscaledTime + 0.15f;
                RefreshOccupants();
            }

            float frameDelta = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            Quaternion target = wantsOpen ? openRotation : closedRotation;
            transform.localRotation = Quaternion.Slerp(
                transform.localRotation, target, 1f - Mathf.Exp(-turnSpeed * frameDelta));
        }

        private void RefreshOccupants()
        {
            actorsToRemove.Clear();
            foreach (var entry in actorCollidersInside)
            {
                entry.Value.RemoveWhere(collider =>
                    collider == null || !collider.enabled || !collider.gameObject.activeInHierarchy);
                if (entry.Value.Count == 0) actorsToRemove.Add(entry.Key);
            }

            for (int i = 0; i < actorsToRemove.Count; i++)
                actorCollidersInside.Remove(actorsToRemove[i]);
            wantsOpen = actorCollidersInside.Count > 0;
        }

        private static bool TryGetActorId(Collider other, out int actorId)
        {
            PlayerController survivor = other.GetComponentInParent<PlayerController>();
            if (survivor != null)
            {
                actorId = survivor.GetInstanceID();
                return true;
            }

            ZombieAI infected = other.GetComponentInParent<ZombieAI>();
            if (infected != null)
            {
                actorId = infected.GetInstanceID();
                return true;
            }

            actorId = 0;
            return false;
        }

        private void TrackActor(Collider other)
        {
            if (!TryGetActorId(other, out int actorId)) return;
            if (!actorCollidersInside.TryGetValue(actorId, out var colliders))
            {
                colliders = new System.Collections.Generic.HashSet<Collider>();
                actorCollidersInside.Add(actorId, colliders);
            }
            colliders.Add(other);
            wantsOpen = actorCollidersInside.Count > 0;
        }

        private void OnTriggerEnter(Collider other)
        {
            TrackActor(other);
        }

        private void OnTriggerStay(Collider other)
        {
            // Recover from a missed enter callback without double-counting actors.
            TrackActor(other);
        }

        private void OnTriggerExit(Collider other)
        {
            if (TryGetActorId(other, out int actorId) &&
                actorCollidersInside.TryGetValue(actorId, out var colliders))
            {
                colliders.Remove(other);
                if (colliders.Count == 0)
                    actorCollidersInside.Remove(actorId);
            }
            wantsOpen = actorCollidersInside.Count > 0;
        }

        private void OnDisable()
        {
            actorCollidersInside.Clear();
            wantsOpen = false;
        }
    }
}