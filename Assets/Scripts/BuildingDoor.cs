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
        private readonly System.Collections.Generic.HashSet<int> actorsInside =
            new System.Collections.Generic.HashSet<int>();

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
            Quaternion target = wantsOpen ? openRotation : closedRotation;
            transform.localRotation = Quaternion.Slerp(
                transform.localRotation, target, 1f - Mathf.Exp(-turnSpeed * Time.deltaTime));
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
            actorsInside.Add(actorId);
            wantsOpen = actorsInside.Count > 0;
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
            if (TryGetActorId(other, out int actorId))
                actorsInside.Remove(actorId);
            wantsOpen = actorsInside.Count > 0;
        }

        private void OnDisable()
        {
            actorsInside.Clear();
            wantsOpen = false;
        }
    }
}