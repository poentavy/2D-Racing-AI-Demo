using UnityEngine;
using System.Collections.Generic;

namespace TopDownRace
{
    public class CoinSpawner : MonoBehaviour
    {
        public static CoinSpawner Instance;

        public GameObject coinPrefab;
        public int maxCoinsOnTrack = 5;

        public Transform spawnPointsParent;
        private List<Transform> spawnPoints = new List<Transform>();

        void Awake()
        {
            Instance = this;

            foreach (Transform child in spawnPointsParent)
            {
                spawnPoints.Add(child);
            }
        }

        void Start()
        {
            for (int i = 0; i < maxCoinsOnTrack; i++)
            {
                SpawnSingleCoin();
            }
        }

        public void SpawnSingleCoin()
        {
            if (spawnPoints.Count == 0) return;

            Transform selectedPoint = null;
            bool foundFreePoint = false;
            int attempts = 0;

            while (!foundFreePoint && attempts < 15)
            {
                int randomIndex = Random.Range(0, spawnPoints.Count);
                selectedPoint = spawnPoints[randomIndex];

                bool isOccupied = false;
                Collider2D[] colliders = Physics2D.OverlapCircleAll(selectedPoint.position, 3f);

                foreach (var col in colliders)
                {
                    if (col.CompareTag("Coin"))
                    {
                        isOccupied = true;
                        break;
                    }
                }

                if (!isOccupied)
                {
                    foundFreePoint = true;
                }
                attempts++;
            }

            if (foundFreePoint && selectedPoint != null)
            {
                Vector3 spawnPos = selectedPoint.position;

                spawnPos.x += Random.Range(-1.5f, 1.5f); // 
                spawnPos.y += Random.Range(-1.5f, 1.5f);

                spawnPos.z = 0f;

                Instantiate(coinPrefab, spawnPos, Quaternion.identity);
            }
        }

        public void CoinCollected()
        {
            Invoke("SpawnSingleCoin", Random.Range(1f, 3f));
        }
    }
}