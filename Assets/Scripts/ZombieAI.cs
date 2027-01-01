using UnityEngine;

namespace LastDays
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class ZombieAI : MonoBehaviour
    {
        [SerializeField] private float health = 70f;
        [SerializeField] private float moveSpeed = 1.35f;
        [SerializeField] private float detectionRange = 19f;
        private CharacterController controller;
        private Transform target;
        private Renderer[] visualRenderers;
        private MaterialPropertyBlock propertyBlock;
        private Color[] originalColors;
        private int[] colorProperties;
        private Vector3 spawnPosition;
        private Vector3 wanderTarget;
        private float nextWanderTime;
        private float attackTimer;
        private float alertUntil;
        private float provokedUntil;
        private float hurtUntil;
        private float staggerUntil;
        private Vector3 knockbackVelocity;
        private float verticalVelocity;
        private Collider[] nearbyInfected = new Collider[12];
        private ZombieAI[] nearbyInfectedActors = new ZombieAI[12];
        private RaycastHit[] obstacleHits = new RaycastHit[8];
        private RaycastHit[] visionHits = new RaycastHit[8];
        // Shared candidate angles avoid allocating an array for every infected.
        private static readonly float[] SteeringAngles = { 0f, -30f, 30f, -60f, 60f, -90f, 90f, 145f, -145f };
        private Transform[] animatedArms;
        private Transform[] animatedLegs;
        private Transform infectedHead;
        private Renderer threatRingRenderer;
        private float animationPhase;
        private Vector3 lastHeardNoisePosition;
        private float lastNoiseHeardAt = -1000f;
        private float nextVisionCheckAt;
        private float nextProgressCheckAt;
        // Mobile-friendly navigation cadence: physics steering is refreshed at
        // roughly 7-10 Hz while lightweight pose animation remains frame-based.
        private float nextSteeringUpdateAt;
        private Vector3 cachedSteeringDirection;
        private bool cachedSteeringWasStuck;
        private float stuckUntil;
        private Vector3 lastProgressPosition;
        private bool canSeePlayer;
        private int spawnId = -1;

        public void SetSpawnId(int id)
        {
            spawnId = id;
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            SanitizeInfectedSettings();
            // The root capsule renderer is intentionally hidden; the visible
            // infected body is built from child renderers at runtime.
            visualRenderers = GetComponentsInChildren<Renderer>(true);
            propertyBlock = new MaterialPropertyBlock();
            int legacyColor = Shader.PropertyToID("_Color");
            int srpColor = Shader.PropertyToID("_BaseColor");
            originalColors = new Color[visualRenderers.Length];
            colorProperties = new int[visualRenderers.Length];
            for (int i = 0; i < visualRenderers.Length; i++)
            {
                Material material = visualRenderers[i] != null ? visualRenderers[i].sharedMaterial : null;
                colorProperties[i] = material != null && material.HasProperty(srpColor)
                    ? srpColor : legacyColor;
                originalColors[i] = material != null && material.HasProperty(colorProperties[i])
                    ? material.GetColor(colorProperties[i]) : new Color(0.28f, 0.36f, 0.25f);
            }

            spawnPosition = transform.position;
            lastProgressPosition = transform.position;

            // Spread the first expensive AI checks across frames. Without an
            // initial offset, every infected performs vision, steering and
            // stuck-detection work together on the same few frames after spawn.
            nextVisionCheckAt = Time.time + Random.Range(0f, 0.26f);
            nextProgressCheckAt = Time.time + Random.Range(0.35f, 0.8f);
            nextSteeringUpdateAt = Time.time + Random.Range(0f, 0.16f);
            cachedSteeringDirection = transform.forward;
            cachedSteeringDirection.y = 0f;
            if (cachedSteeringDirection.sqrMagnitude < 0.0001f)
                cachedSteeringDirection = Vector3.forward;
            else
                cachedSteeringDirection.Normalize();

            ChooseWanderTarget();
            CacheInfectedRig();
            Transform ring = transform.Find("Isometric Threat Ring");
            if (ring != null) threatRingRenderer = ring.GetComponent<Renderer>();
        }

        // Serialized prefab values can be corrupted or overridden by scripts.
        // Keep core AI values finite and bounded before any physics or damage work.
        private void SanitizeInfectedSettings()
        {
            health = SafeFiniteClamp(health, 1f, 500f, 70f);
            moveSpeed = SafeFiniteClamp(moveSpeed, 0.1f, 5f, 1.35f);
            detectionRange = SafeFiniteClamp(detectionRange, 1f, 60f, 19f);
        }

        private static float SafeFiniteClamp(float value, float min, float max, float fallback)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return fallback;
            return Mathf.Clamp(value, min, max);
        }

        private bool applicationPaused;
        private bool applicationUnfocused;
        private int resumeGraceFrames;

        private void OnApplicationPause(bool paused)
        {
            applicationPaused = paused;
            if (!paused) resumeGraceFrames = 2;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            applicationUnfocused = !hasFocus;
            if (hasFocus) resumeGraceFrames = 2;
        }

        private void Update()
        {
            // Android can report pause and focus changes in either order. Keep
            // both lifecycle signals so one callback cannot resume AI while the
            // other still says the app is backgrounded.
            if (applicationPaused || applicationUnfocused) return;
            if (resumeGraceFrames > 0)
            {
                // Do not call SimpleMove here, even with zero velocity: it applies
                // built-in gravity using the raw frame delta and can still move a
                // CharacterController after a long Android suspension.
                resumeGraceFrames--;
                return;
            }

            // Clamp visual and steering time after mobile resume so a delayed frame
            // cannot snap infected rotations or limbs across the scene.
            float frameDelta = Mathf.Clamp(Time.deltaTime, 0f, 0.05f);
            GameBootstrap game = GameBootstrap.Instance;
            if (game == null || game.IsGameOver) return;
            if (target == null && game.Player != null)
                target = game.Player.transform;
            if (target == null || controller == null) return;
            if (threatRingRenderer != null)
                threatRingRenderer.enabled = game.Player != null && game.Player.IsIsometric;

            Vector3 toPlayer = target.position - transform.position;
            toPlayer.y = 0f;
            float playerDistance = toPlayer.magnitude;
            float effectiveDetectionRange = game.Player != null && game.Player.IsSneaking
                ? detectionRange * 0.55f : detectionRange;
            if (Time.time >= nextVisionCheckAt)
            {
                // Stagger vision checks to keep the mobile physics workload bounded.
                nextVisionCheckAt = Time.time + Random.Range(0.18f, 0.26f);
                canSeePlayer = playerDistance < effectiveDetectionRange && HasLineOfSight(target);
            }
            bool seesPlayer = canSeePlayer;
            if (seesPlayer)
            {
                alertUntil = Time.time + 4f;
                lastHeardNoisePosition = target.position;
                lastNoiseHeardAt = Time.time;
            }

            // Sprinting and melee attacks can be heard through nearby buildings.
            if (game.TryGetActiveNoise(out Vector3 noisePosition, out float noiseRadius))
            {
                Vector3 toNoise = noisePosition - transform.position;
                toNoise.y = 0f;
                if (toNoise.sqrMagnitude <= noiseRadius * noiseRadius)
                {
                    lastHeardNoisePosition = noisePosition;
                    lastNoiseHeardAt = Time.time;
                    alertUntil = Time.time + 3.8f;
                }
            }

            bool hasFreshSoundTarget = Time.time - lastNoiseHeardAt <= 4.5f;
            bool chasing = seesPlayer || Time.time < provokedUntil ||
                (hasFreshSoundTarget && Time.time < alertUntil);
            Vector3 pursuitTarget = seesPlayer ? target.position : lastHeardNoisePosition;
            Vector3 flat = pursuitTarget - transform.position;
            flat.y = 0f;
            float distance = flat.magnitude;

            if (Time.time < staggerUntil)
            {
                // Use CharacterController movement so knockback still respects
                // walls and other colliders instead of teleporting the infected.
                MoveInfected(knockbackVelocity, frameDelta);
                knockbackVelocity = Vector3.Lerp(knockbackVelocity, Vector3.zero,
                    Mathf.Clamp01(frameDelta * 7f));
            }
            else if (chasing && distance > 1.3f)
            {
                Vector3 desiredDirection = flat.normalized;
                if (Time.time < stuckUntil)
                {
                    float turn = (GetInstanceID() & 1) == 0 ? 75f : -75f;
                    desiredDirection = Quaternion.Euler(0f, turn, 0f) * desiredDirection;
                }
                Vector3 direction = GetSteeredDirection(desiredDirection);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, Quaternion.LookRotation(direction), 5f * frameDelta);
                MoveInfected(direction * moveSpeed, frameDelta);
            }
            else if (!chasing)
            {
                Wander(frameDelta);
            }
            else
            {
                MoveInfected(Vector3.zero, frameDelta);
            }

            // Detect stalled movement and briefly force a lateral escape on the
            // next pursuit update instead of letting the infected push forever.
            if (Time.time >= nextProgressCheckAt)
            {
                Vector3 progress = transform.position - lastProgressPosition;
                progress.y = 0f;
                if (progress.sqrMagnitude < 0.025f && chasing && distance > 1.8f)
                    stuckUntil = Time.time + 0.65f;
                lastProgressPosition = transform.position;
                nextProgressCheckAt = Time.time + 0.8f;
            }

            // Sound investigation may lead an infected around obstacles, but
            // melee damage is only allowed when the player is currently visible.
            // This prevents attacks through walls, closed doors and other blockers.
            if (seesPlayer && playerDistance <= 1.45f && Time.time >= attackTimer &&
                game.PlayerStats != null && HasLineOfSight(target))
            {
                attackTimer = Time.time + 1.65f;
                game.PlayerStats.TakeDamage(7f);
            }

            UpdateInfectedAnimation(chasing, distance, frameDelta);
            if (hurtUntil > 0f && Time.time >= hurtUntil)
            {
                RestoreOriginalColors();
                hurtUntil = 0f;
            }
        }

        private bool HasLineOfSight(Transform candidate)
        {
            if (candidate == null) return false;
            Vector3 origin = transform.position + Vector3.up * 1.12f;
            Vector3 destination = candidate.position + Vector3.up * 0.9f;
            Vector3 ray = destination - origin;
            float distance = ray.magnitude;
            if (distance <= 0.01f) return true;

            // Ignore this infected's own body and hitboxes. Multi-part rigs may
            // otherwise return a self-hit before the player or a real blocker.
            int hitCount = Physics.RaycastNonAlloc(origin, ray / distance, visionHits,
                distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            while (hitCount == visionHits.Length && visionHits.Length < 64)
            {
                System.Array.Resize(ref visionHits, visionHits.Length * 2);
                hitCount = Physics.RaycastNonAlloc(origin, ray / distance, visionHits,
                    distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }
            // If even the maximum buffer is saturated, the hit list may have
            // omitted a wall or closed door. Fail closed rather than granting
            // vision (and potentially melee damage) through an unknown blocker.
            if (hitCount == visionHits.Length && visionHits.Length >= 64)
                return false;

            float nearestDistance = float.PositiveInfinity;
            Transform nearestTransform = null;
            for (int i = 0; i < hitCount; i++)
            {
                RaycastHit hit = visionHits[i];
                if (hit.collider == null) continue;
                Transform hitTransform = hit.transform;
                if (hitTransform == transform || hitTransform.IsChildOf(transform)) continue;
                if (hit.distance < nearestDistance)
                {
                    nearestDistance = hit.distance;
                    nearestTransform = hitTransform;
                }
            }

            // No world collider blocks the ray, or the first real hit belongs
            // to the survivor. Closed doors and walls still correctly block sight.
            return nearestTransform == null || nearestTransform == candidate ||
                nearestTransform.IsChildOf(candidate);
        }

        private void CacheInfectedRig()
        {
            System.Collections.Generic.List<Transform> arms = new System.Collections.Generic.List<Transform>();
            System.Collections.Generic.List<Transform> legs = new System.Collections.Generic.List<Transform>();
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform part = transform.GetChild(i);
                if (part.name == "Animated Infected Arm" || part.name == "Infected arm") arms.Add(part);
                if (part.name == "Animated Infected Leg" || part.name == "Infected leg") legs.Add(part);
                if (part.name == "Infected head") infectedHead = part;
            }
            animatedArms = arms.ToArray();
            animatedLegs = legs.ToArray();
        }

        private void UpdateInfectedAnimation(bool chasing, float distance, float frameDelta)
        {
            bool moving = chasing ? distance > 1.3f : (wanderTarget - transform.position).sqrMagnitude > 0.5f;
            float speed = chasing ? 8.5f : 4.2f;
            if (moving) animationPhase += frameDelta * speed;
            else animationPhase = Mathf.MoveTowards(animationPhase, 0f, frameDelta * 4f);

            float amount = moving ? 1f : 0.15f;
            float swing = Mathf.Sin(animationPhase) * (chasing ? 30f : 18f) * amount;
            float stagger = Time.time < staggerUntil
                ? Mathf.Clamp01((staggerUntil - Time.time) / 0.24f) : 0f;
            if (animatedArms != null)
                for (int i = 0; i < animatedArms.Length; i++)
                    if (animatedArms[i] != null)
                    {
                        float side = i == 0 ? -1f : 1f;
                        float armSwing = i == 0 ? -swing : swing;
                        animatedArms[i].localRotation = Quaternion.Euler(
                            armSwing - stagger * 22f, 0f, side * (12f + stagger * 28f));
                    }
            if (animatedLegs != null)
                for (int i = 0; i < animatedLegs.Length; i++)
                    if (animatedLegs[i] != null)
                        animatedLegs[i].localRotation = Quaternion.Euler(i == 0 ? swing : -swing, 0f, 0f);
            if (infectedHead != null)
                infectedHead.localRotation = Quaternion.Euler(
                    Mathf.Sin(animationPhase * 0.5f) * 5f + stagger * 12f, 0f,
                    Mathf.Sin(animationPhase * 0.7f) * 7f + stagger * 10f);
        }

        // CharacterController.SimpleMove uses Time.deltaTime internally. Move
        // all infected through this explicit capped step so a slow frame cannot
        // create a large physics displacement during pursuit, wandering or recoil.
        private void MoveInfected(Vector3 horizontalVelocity, float frameDelta)
        {
            if (controller == null || !controller.enabled) return;
            float delta = Mathf.Clamp(frameDelta, 0f, 0.05f);
            if (delta <= 0f) return;

            if (float.IsNaN(verticalVelocity) || float.IsInfinity(verticalVelocity))
                verticalVelocity = 0f;
            verticalVelocity = Mathf.Clamp(verticalVelocity, -25f, 10f);
            if (controller.isGrounded && verticalVelocity < 0f)
                verticalVelocity = -2f;
            verticalVelocity += Physics.gravity.y * delta;

            horizontalVelocity.y = 0f;
            Vector3 movement = horizontalVelocity;
            movement.y = verticalVelocity;
            controller.Move(movement * delta);
        }

        private void Wander(float frameDelta)
        {
            if (Time.time >= nextWanderTime ||
                (wanderTarget - transform.position).sqrMagnitude < 0.5f)
                ChooseWanderTarget();

            Vector3 direction = wanderTarget - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude > 0.1f)
            {
                direction.Normalize();
                direction = GetSteeredDirection(direction);
                transform.rotation = Quaternion.Slerp(
                    transform.rotation, Quaternion.LookRotation(direction), 2.5f * frameDelta);
                MoveInfected(direction * 0.52f, frameDelta);
            }
            else
            {
                MoveInfected(Vector3.zero, frameDelta);
            }
        }

        private Vector3 GetSteeredDirection(Vector3 desiredDirection)
        {
            desiredDirection.y = 0f;
            if (desiredDirection.sqrMagnitude < 0.0001f) return Vector3.zero;

            Vector3 normalizedDesired = desiredDirection.normalized;
            // A cached detour is useful only while it still broadly points toward
            // the current goal. Refresh immediately if the target has moved around
            // a corner or the survivor has changed direction sharply.
            bool currentlyStuck = Time.time < stuckUntil;
            bool stuckStateChanged = currentlyStuck != cachedSteeringWasStuck;
            bool cachedDirectionIsStale = cachedSteeringDirection.sqrMagnitude > 0.0001f &&
                Vector3.Dot(cachedSteeringDirection.normalized, normalizedDesired) < 0.35f;
            if (Time.time >= nextSteeringUpdateAt ||
                cachedSteeringDirection.sqrMagnitude < 0.0001f ||
                cachedDirectionIsStale || stuckStateChanged)
            {
                nextSteeringUpdateAt = Time.time + Random.Range(0.10f, 0.16f);
                cachedSteeringWasStuck = currentlyStuck;
                cachedSteeringDirection = AvoidObstacles(
                    ApplyCrowdSeparation(normalizedDesired));
                if (cachedSteeringDirection.sqrMagnitude > 0.0001f)
                    cachedSteeringDirection.Normalize();
            }

            return cachedSteeringDirection;
        }

        private int CollectNearbyInfected(Vector3 center, float radius)
        {
            int count = Physics.OverlapSphereNonAlloc(center, radius, nearbyInfected,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

            // A dense horde can contain more neighbours than the initial
            // allocation. Expand only on saturation and reuse the buffer.
            while (count == nearbyInfected.Length && nearbyInfected.Length < 256)
            {
                System.Array.Resize(ref nearbyInfected, nearbyInfected.Length * 2);
                count = Physics.OverlapSphereNonAlloc(center, radius, nearbyInfected,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }
            return count;
        }

        private Vector3 ApplyCrowdSeparation(Vector3 desiredDirection)
        {
            int count = CollectNearbyInfected(
                transform.position + Vector3.up * 0.8f, 1.35f);
            if (nearbyInfectedActors.Length < count)
                System.Array.Resize(ref nearbyInfectedActors, count);

            Vector3 separation = Vector3.zero;
            int neighbours = 0;
            int uniqueActors = 0;
            for (int i = 0; i < count; i++)
            {
                Collider nearby = nearbyInfected[i];
                if (nearby == null) continue;
                ZombieAI other = nearby.GetComponentInParent<ZombieAI>();
                if (other == null || other == this || !other.isActiveAndEnabled ||
                    !other.gameObject.activeInHierarchy) continue;

                // Resolve each collider to its actor once, then compare against
                // the compact unique-actor list. Multi-part rigs no longer trigger
                // repeated GetComponentInParent calls for every earlier collider.
                bool alreadyCounted = false;
                for (int previousIndex = 0; previousIndex < uniqueActors; previousIndex++)
                {
                    if (nearbyInfectedActors[previousIndex] == other)
                    {
                        alreadyCounted = true;
                        break;
                    }
                }
                if (alreadyCounted) continue;
                nearbyInfectedActors[uniqueActors++] = other;

                Vector3 away = transform.position - other.transform.position;
                away.y = 0f;
                float distanceSqr = away.sqrMagnitude;
                if (distanceSqr < 0.0001f) continue;
                separation += away.normalized / Mathf.Max(0.25f, distanceSqr);
                neighbours++;
            }

            if (neighbours == 0 || separation.sqrMagnitude < 0.0001f)
                return desiredDirection;
            separation.Normalize();
            Vector3 steered = desiredDirection + separation * 1.15f;
            steered.y = 0f;
            return steered.sqrMagnitude > 0.0001f ? steered.normalized : desiredDirection;
        }

        private Vector3 AvoidObstacles(Vector3 desiredDirection)
        {
            desiredDirection.y = 0f;
            if (desiredDirection.sqrMagnitude < 0.0001f) return Vector3.zero;
            desiredDirection.Normalize();

            Vector3 origin = transform.position + Vector3.up * 0.82f;
            const float probeDistance = 1.35f;
            const float probeRadius = 0.28f;

            // Evaluate a scored fan of directions rather than committing to only two
            // shoulders. This gives infected a chance to find narrow doorways,
            // pass around furniture and escape when both immediate sides are blocked.
            float bestScore = float.NegativeInfinity;
            Vector3 bestDirection = desiredDirection;
            for (int i = 0; i < SteeringAngles.Length; i++)
            {
                Vector3 candidate = Quaternion.Euler(0f, SteeringAngles[i], 0f) * desiredDirection;
                candidate.y = 0f;
                if (candidate.sqrMagnitude < 0.0001f) continue;
                candidate.Normalize();

                bool blocked = TryGetObstacleHit(
                    origin, candidate, probeRadius, probeDistance, out RaycastHit hit);
                float clearance = blocked ? Mathf.Clamp(hit.distance, 0f, probeDistance) : probeDistance;

                // Clearance is the main priority; alignment breaks near-ties in
                // favour of progress toward the target instead of circling walls.
                // The fixed angle order also makes equal-score choices stable on mobile.
                float alignment = Vector3.Dot(candidate, desiredDirection);
                float score = clearance + alignment * 0.35f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDirection = candidate;
                }
            }

            return bestDirection;
        }

        // Non-allocating sphere casts avoid per-zombie garbage. Ignore colliders
        // belonging to this infected so its own CharacterController or body parts
        // cannot be mistaken for an obstacle and bias steering into a wall.
        private bool TryGetObstacleHit(Vector3 origin, Vector3 direction, float radius,
            float distance, out RaycastHit nearestHit)
        {
            nearestHit = default;
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, obstacleHits,
                distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            // Dense interiors can return more colliders than the initial
            // buffer can hold. Expand and retry on saturation so a nearby wall
            // or doorway frame is not silently omitted from steering.
            while (count == obstacleHits.Length && obstacleHits.Length < 64)
            {
                System.Array.Resize(ref obstacleHits, obstacleHits.Length * 2);
                count = Physics.SphereCastNonAlloc(origin, radius, direction, obstacleHits,
                    distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            }
            // A still-saturated maximum buffer may have omitted the closest wall.
            // Conservatively report an immediate obstacle instead of steering
            // through geometry that was not represented in the returned hits.
            if (count == obstacleHits.Length && obstacleHits.Length >= 64)
            {
                nearestHit.distance = 0f;
                return true;
            }

            float nearestDistance = float.PositiveInfinity;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = obstacleHits[i];
                Collider obstacle = hit.collider;
                if (obstacle == null) continue;
                Transform obstacleTransform = obstacle.transform;
                if (obstacleTransform == transform || obstacleTransform.IsChildOf(transform))
                    continue;

                // Character colliders are navigation participants, not world
                // geometry. Treating the survivor as a wall makes infected steer
                // away at melee range; treating other infected as walls can make
                // a dense horde deadlock. Crowd separation handles infected spacing.
                if (obstacle.GetComponentInParent<ZombieAI>() != null ||
                    obstacle.GetComponentInParent<PlayerController>() != null)
                    continue;

                if (hit.distance < nearestDistance)
                {
                    nearestDistance = hit.distance;
                    nearestHit = hit;
                    found = true;
                }
            }
            return found;
        }

        private void ChooseWanderTarget()
        {
            Vector2 offset = Random.insideUnitCircle * 7f;
            wanderTarget = spawnPosition + new Vector3(offset.x, 0f, offset.y);
            nextWanderTime = Time.time + Random.Range(2.5f, 5f);
        }

        private void ApplyColor(Color color)
        {
            if (visualRenderers == null) return;
            for (int i = 0; i < visualRenderers.Length; i++)
            {
                Renderer renderer = visualRenderers[i];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(colorProperties[i], color);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }

        private void RestoreOriginalColors()
        {
            if (visualRenderers == null || originalColors == null) return;
            for (int i = 0; i < visualRenderers.Length; i++)
            {
                Renderer renderer = visualRenderers[i];
                if (renderer == null) continue;
                renderer.GetPropertyBlock(propertyBlock);
                propertyBlock.SetColor(colorProperties[i], originalColors[i]);
                renderer.SetPropertyBlock(propertyBlock);
            }
        }

        public void TakeDamage(float amount)
        {
            // Runtime damage can arrive from multiple colliders or scripted effects.
            // Recover corrupted health and bound the incoming value before arithmetic.
            health = SafeFiniteClamp(health, 0f, 500f, 70f);
            if (health <= 0f || amount <= 0f || float.IsNaN(amount) || float.IsInfinity(amount)) return;
            health = Mathf.Max(0f, health - Mathf.Clamp(amount, 0f, 500f));
            alertUntil = Time.time + 8f;
            if (GameBootstrap.Instance != null && GameBootstrap.Instance.Player != null)
            {
                // A melee hit identifies the survivor's last known position.
                // Keep the infected searching there even when walls block sight.
                lastHeardNoisePosition = GameBootstrap.Instance.Player.transform.position;
                lastNoiseHeardAt = Time.time;
                provokedUntil = Time.time + 8f;
            }
            hurtUntil = Time.time + 0.14f;
            staggerUntil = Time.time + 0.24f;
            Vector3 hitDirection = transform.position;
            if (GameBootstrap.Instance != null && GameBootstrap.Instance.Player != null)
                hitDirection -= GameBootstrap.Instance.Player.transform.position;
            hitDirection.y = 0f;
            if (hitDirection.sqrMagnitude < 0.001f) hitDirection = -transform.forward;
            knockbackVelocity = hitDirection.normalized * 2.8f;
            ApplyColor(new Color(0.95f, 0.28f, 0.22f));

            if (health <= 0f)
            {
                GameBootstrap.Instance?.OnZombieKilled(spawnId);
                Destroy(gameObject);
            }
        }
    }
}
