using System.Collections.Generic;
using JungleMathGame.Core;
using JungleMathGame.Enemy;
using JungleMathGame.Interactables;
using JungleMathGame.Player;
using UnityEngine;

namespace JungleMathGame.Level
{
    /// <summary>
    /// Randomly spawns stage enemies (Carnivorous Plant in Jungle, Mummy in Desert) across valid
    /// ground and platform surfaces, keeping safe distance from the player, chests, and finish gate.
    /// </summary>
    public class EnemySpawner : MonoBehaviour
    {
        [System.Serializable]
        public struct SpawnZone
        {
            public float minX;
            public float maxX;
            public float rayOriginY;
        }

        [Header("Prefab & Layers")]
        [SerializeField] private GameObject enemyPrefab;
        [SerializeField] private string fallbackResourceName = "CarnivorousPlant";
        [SerializeField] private LayerMask groundLayer;

        [Header("Spawn Counts & Timing")]
        [SerializeField] private int minInitialEnemies = 5;
        [SerializeField] private int maxInitialEnemies = 6;
        [SerializeField] private int maxActiveEnemies = 6;
        [SerializeField] private float respawnInterval = 12.0f;

        [Header("Safety & Spacing")]
        [SerializeField] private float minEnemySpacing = 4.6f;
        [SerializeField] private float platformEdgeMargin = 0.55f;
        [SerializeField] private float minDistanceFromPlayerInitial = 8.5f;
        [SerializeField] private float minDistanceFromPlayerRespawn = 6.5f;
        [SerializeField] private float maxDistanceFromPlayerRespawn = 20.0f;
        [SerializeField] private float minDistanceFromChests = 2.0f;
        [SerializeField] private float minDistanceFromFinish = 3.5f;

        [Header("Valid Spawn Zones")]
        [SerializeField]
        private SpawnZone[] spawnZones =
        {
            new SpawnZone { minX = 9.5f, maxX = 21.5f, rayOriginY = 0.5f },
            new SpawnZone { minX = 17.8f, maxX = 20.6f, rayOriginY = 3.2f },
            new SpawnZone { minX = 31.8f, maxX = 55.5f, rayOriginY = 0.5f },
            new SpawnZone { minX = 40.7f, maxX = 42.9f, rayOriginY = 3.2f },
            new SpawnZone { minX = 51.9f, maxX = 54.1f, rayOriginY = 3.2f },
            new SpawnZone { minX = 72.5f, maxX = 95.5f, rayOriginY = 0.5f },
            new SpawnZone { minX = 82.1f, maxX = 84.3f, rayOriginY = 3.2f },
            new SpawnZone { minX = 111.0f, maxX = 138.5f, rayOriginY = 0.5f },
            new SpawnZone { minX = 122.4f, maxX = 124.6f, rayOriginY = 3.2f },
            new SpawnZone { minX = 133.9f, maxX = 136.1f, rayOriginY = 3.2f }
        };

        private readonly List<(GameObject go, IDamageableEnemy enemy)> activeEnemies = new List<(GameObject, IDamageableEnemy)>();
        private Transform playerTransform;
        private TreasureChest[] chests;
        private FinishGate finishGate;
        private float respawnTimer;

        private void Start()
        {
            if (enemyPrefab == null && !string.IsNullOrEmpty(fallbackResourceName))
            {
                enemyPrefab = Resources.Load<GameObject>(fallbackResourceName);
            }

            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) playerTransform = pc.transform;

            chests = FindObjectsByType<TreasureChest>(FindObjectsSortMode.None);
            finishGate = FindFirstObjectByType<FinishGate>();

            SpawnInitialWave();
        }

        private void Update()
        {
            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            PruneDeadEnemies();

            if (activeEnemies.Count < maxActiveEnemies)
            {
                respawnTimer += Time.deltaTime;
                if (respawnTimer >= respawnInterval)
                {
                    respawnTimer = 0f;
                    TrySpawnSingleEnemy(minDistanceFromPlayerRespawn, preferNearPlayer: true);
                }
            }
            else
            {
                respawnTimer = 0f;
            }
        }

        private void SpawnInitialWave()
        {
            int targetCount = Random.Range(minInitialEnemies, maxInitialEnemies + 1);
            List<int> zoneOrder = new List<int>(spawnZones.Length);
            for (int i = 0; i < spawnZones.Length; i++) zoneOrder.Add(i);
            for (int i = zoneOrder.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (zoneOrder[i], zoneOrder[j]) = (zoneOrder[j], zoneOrder[i]);
            }

            int spawnedCount = 0;
            for (int i = 0; i < zoneOrder.Count && spawnedCount < targetCount; i++)
            {
                if (TrySpawnInZone(spawnZones[zoneOrder[i]], minDistanceFromPlayerInitial))
                {
                    spawnedCount++;
                }
            }

            while (spawnedCount < targetCount)
            {
                if (!TrySpawnSingleEnemy(minDistanceFromPlayerInitial, preferNearPlayer: false))
                {
                    break;
                }
                spawnedCount++;
            }
        }

        private bool TrySpawnSingleEnemy(float minPlayerDist, bool preferNearPlayer)
        {
            if (enemyPrefab == null || spawnZones == null || spawnZones.Length == 0)
            {
                return false;
            }

            if (preferNearPlayer && playerTransform != null)
            {
                List<SpawnZone> nearbyZones = new List<SpawnZone>();
                float px = playerTransform.position.x;
                for (int i = 0; i < spawnZones.Length; i++)
                {
                    float zoneCenter = (spawnZones[i].minX + spawnZones[i].maxX) * 0.5f;
                    if (Mathf.Abs(zoneCenter - px) <= maxDistanceFromPlayerRespawn + 6f)
                    {
                        nearbyZones.Add(spawnZones[i]);
                    }
                }

                if (nearbyZones.Count > 0)
                {
                    for (int attempt = 0; attempt < 25; attempt++)
                    {
                        SpawnZone z = nearbyZones[Random.Range(0, nearbyZones.Count)];
                        if (TrySpawnInZone(z, minPlayerDist, maxDistanceFromPlayerRespawn))
                        {
                            return true;
                        }
                    }
                }
            }

            for (int attempt = 0; attempt < 30; attempt++)
            {
                SpawnZone zone = spawnZones[Random.Range(0, spawnZones.Length)];
                if (TrySpawnInZone(zone, minPlayerDist))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TrySpawnInZone(SpawnZone zone, float minPlayerDist, float maxPlayerDist = float.MaxValue)
        {
            float candidateX = Random.Range(zone.minX, zone.maxX);
            bool prevStartInColliders = Physics2D.queriesStartInColliders;
            Physics2D.queriesStartInColliders = false;
            RaycastHit2D hitCenter = Physics2D.Raycast(new Vector2(candidateX, zone.rayOriginY), Vector2.down, 8f, groundLayer);
            RaycastHit2D hitLeft = Physics2D.Raycast(new Vector2(candidateX - platformEdgeMargin, zone.rayOriginY), Vector2.down, 8f, groundLayer);
            RaycastHit2D hitRight = Physics2D.Raycast(new Vector2(candidateX + platformEdgeMargin, zone.rayOriginY), Vector2.down, 8f, groundLayer);
            Physics2D.queriesStartInColliders = prevStartInColliders;

            if (hitCenter.collider == null || hitLeft.collider == null || hitRight.collider == null)
            {
                return false;
            }

            if (hitCenter.distance <= 0.02f || hitLeft.distance <= 0.02f || hitRight.distance <= 0.02f)
            {
                return false;
            }

            // Ensure both sides sit on the exact same flat top surface (reject beveled rock sides or edges)
            if (Mathf.Abs(hitLeft.point.y - hitCenter.point.y) > 0.06f
                || Mathf.Abs(hitRight.point.y - hitCenter.point.y) > 0.06f)
            {
                return false;
            }

            Vector2 spawnPos = new Vector2(candidateX, hitCenter.point.y);
            if (Physics2D.OverlapBox(spawnPos + new Vector2(0f, 1.05f), new Vector2(0.95f, 1.4f), 0f, groundLayer) != null)
            {
                return false;
            }

            if (!IsValidSpawnPosition(spawnPos, minPlayerDist, maxPlayerDist))
            {
                return false;
            }

            GameObject spawnedObj = Instantiate(enemyPrefab, spawnPos, Quaternion.identity, transform);
            float scaleJitter = Random.Range(0.94f, 1.06f);
            spawnedObj.transform.localScale *= scaleJitter;

            SpriteRenderer sr = spawnedObj.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                sr.flipX = Random.value < 0.5f;
            }

            IDamageableEnemy enemy = spawnedObj.GetComponent<IDamageableEnemy>();
            enemy?.PlaySpawnEffect();
            activeEnemies.Add((spawnedObj, enemy));
            return true;
        }

        private bool IsValidSpawnPosition(Vector2 pos, float minPlayerDist, float maxPlayerDist)
        {
            if (playerTransform != null)
            {
                float distToPlayer = Mathf.Abs(pos.x - playerTransform.position.x);
                if (distToPlayer < minPlayerDist || distToPlayer > maxPlayerDist)
                {
                    return false;
                }
            }

            if (finishGate != null && Mathf.Abs(pos.x - finishGate.transform.position.x) < minDistanceFromFinish)
            {
                return false;
            }

            if (chests != null)
            {
                for (int i = 0; i < chests.Length; i++)
                {
                    if (chests[i] != null && Vector2.Distance(pos, chests[i].transform.position) < minDistanceFromChests)
                    {
                        return false;
                    }
                }
            }

            for (int i = 0; i < activeEnemies.Count; i++)
            {
                var entry = activeEnemies[i];
                if (entry.go != null && (entry.enemy == null || !entry.enemy.IsDead))
                {
                    if (Mathf.Abs(pos.x - entry.go.transform.position.x) < minEnemySpacing)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private void PruneDeadEnemies()
        {
            for (int i = activeEnemies.Count - 1; i >= 0; i--)
            {
                var entry = activeEnemies[i];
                if (entry.go == null || (entry.enemy != null && entry.enemy.IsDead))
                {
                    activeEnemies.RemoveAt(i);
                }
            }
        }
    }
}
