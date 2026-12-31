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

            // Ordinary supply containers must remain searchable when the
            // corresponding inventory stack is full. Mission objectives have
            // their own progression path and do not consume inventory space.
            if (string.IsNullOrEmpty(container.missionKey))
            {
                if (!game.Collect(container.loot)) return false;
            }
            else
            {
                game.CompleteCampObjective(container.missionKey);
            }

            container.searched = true;
            if (!string.IsNullOrEmpty(container.persistenceKey))
            {
                PlayerPrefs.SetInt(container.persistenceKey, 1);
                PlayerPrefs.Save();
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
