using UnityEngine;

namespace LastDays
{
    public sealed class SearchableContainer : MonoBehaviour
    {
        public static SearchableContainer Nearby { get; private set; }
        private PickupType loot;
        private bool searched;
        private string persistenceKey;
        private string missionKey;
        private Renderer cachedRenderer;
        private Collider cachedCollider;
        private float nextAvailabilityRefreshAt;

        public string DisplayName => gameObject.name;

        public static void ClearNearby()
        {
            Nearby = null;
        }

        public void Initialize(PickupType containedLoot, string key, string objectiveKey = null)
        {
            loot = containedLoot;
            persistenceKey = key;
            missionKey = objectiveKey;
            cachedRenderer = GetComponent<Renderer>();
            cachedCollider = GetComponent<Collider>();
            RefreshMissionAvailability();
        }

        private bool IsAvailable(GameBootstrap game)
        {
            return string.IsNullOrEmpty(missionKey) || (game != null && game.CanSearchCampObjective(missionKey));
        }

        private void RefreshMissionAvailability()
        {
            if (string.IsNullOrEmpty(missionKey)) return;
            GameBootstrap game = GameBootstrap.Instance;
            bool available = IsAvailable(game);
            if (cachedRenderer != null && cachedRenderer.enabled != available) cachedRenderer.enabled = available;
            if (cachedCollider != null && cachedCollider.enabled != available) cachedCollider.enabled = available;
            if (!available && Nearby == this) Nearby = null;
        }

        private void Update()
        {
            if (string.IsNullOrEmpty(missionKey) || Time.unscaledTime < nextAvailabilityRefreshAt)
                return;

            // Mission-locked containers only change availability when an
            // objective advances. Avoid repeating renderer/collider checks
            // every frame across the whole mobile world.
            nextAvailabilityRefreshAt = Time.unscaledTime + 0.15f;
            RefreshMissionAvailability();
        }

        private void OnTriggerEnter(Collider other)
        {
            PlayerController player = other.GetComponent<PlayerController>();
            if (player != null) ConsiderAsNearby(player);
        }

        private void OnTriggerStay(Collider other)
        {
            PlayerController player = other.GetComponent<PlayerController>();
            if (player != null) ConsiderAsNearby(player);
        }

        private void ConsiderAsNearby(PlayerController player)
        {
            if (searched || player == null || !IsAvailable(GameBootstrap.Instance)) return;
            float candidateDistance = (player.transform.position - transform.position).sqrMagnitude;
            SearchableContainer current = Nearby;
            if (current == null || current.searched ||
                (player.transform.position - current.transform.position).sqrMagnitude > candidateDistance)
                Nearby = this;
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponent<PlayerController>() != null && Nearby == this)
                Nearby = null;
        }

        public static bool TrySearchNearby()
        {
            SearchableContainer container = Nearby;
            GameBootstrap game = GameBootstrap.Instance;
            if (container == null || container.searched || !container.isActiveAndEnabled ||
                !container.gameObject.activeInHierarchy || game == null || game.Player == null ||
                !container.IsAvailable(game))
                return false;
            if ((game.Player.transform.position - container.transform.position).sqrMagnitude > 3.4f * 3.4f)
            {
                Nearby = null;
                return false;
            }

            // Check supply capacity before staging persistence. The world flag is
            // then written before Collect/CompleteCampObjective flushes the save,
            // so mission progress, inventory and container removal stay in sync.
            bool isMissionObjective = !string.IsNullOrEmpty(container.missionKey);
            if (!isMissionObjective && !game.CanCollect(container.loot)) return false;

            container.searched = true;
            bool hasPersistenceKey = !string.IsNullOrEmpty(container.persistenceKey);
            if (hasPersistenceKey) PlayerPrefs.SetInt(container.persistenceKey, 1);

            bool completed = isMissionObjective
                ? game.CompleteCampObjective(container.missionKey)
                : game.Collect(container.loot);
            if (!completed)
            {
                container.searched = false;
                if (hasPersistenceKey) PlayerPrefs.DeleteKey(container.persistenceKey);
                Nearby = container;
                return false;
            }

            Nearby = null;
            Destroy(container.gameObject);
            return true;
        }

        private void OnDisable()
        {
            if (Nearby == this) Nearby = null;
        }

        private void OnDestroy()
        {
            if (Nearby == this) Nearby = null;
        }
    }
}
