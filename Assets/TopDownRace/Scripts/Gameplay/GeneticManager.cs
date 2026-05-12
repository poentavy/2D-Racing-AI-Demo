using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using UnityEngine;

namespace TopDownRace
{
    public class GeneticManager : MonoBehaviour
    {
        public GameObject carPrefab;
        public Transform[] startPoints;
        public int populationSize = 10; // instantiating 10 cars

        // time for a lap or episode before we evaluate and evolve the population
        public float episodeDuration = 20f;

        [Range(0f, 1f)]
        public float mutationRate = 0.1f;
        public int eliteCount = 2; // we keep the top 2 performers as they are for the next generation (elitism)

        public int currentGeneration = 0;
        public float bestFitnessEver = 0f;

        private List<Rivals> currentPopulation = new List<Rivals>();
        private float episodeTimer = 0f;

        void Start()
        {
            SpawnGenerationZero();
        }

        void Update()
        {
            if (!GameControl.m_Current.m_StartRace) return;

            episodeTimer += Time.deltaTime;

           //when the timer hits the episode duration, we evaluate the pop, perform selection,crossover, mutation, and spawn the next gen 
            if (episodeTimer >= episodeDuration)
            {
                EndEpisodeAndEvolve();
                episodeTimer = 0f;
            }
        }

        void SpawnGenerationZero()
        {
            currentGeneration = 0;
            for (int i = 0; i < populationSize; i++)
            {
                Transform spawnSpot = startPoints[i % startPoints.Length];
                Vector3 offset = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f), 0);

                GameObject car = Instantiate(carPrefab, spawnSpot.position + offset, spawnSpot.rotation);
                currentPopulation.Add(car.GetComponent<Rivals>());
            }
        }

        void EndEpisodeAndEvolve()
        {
            // we evaluate fitness based on the score (coins collected, checkpoints, laps, etc.) already calculated in each Rivals instance
            currentPopulation = currentPopulation.OrderByDescending(car => car.fitnessScore).ToList();

            if (currentPopulation[0].fitnessScore > bestFitnessEver)
                bestFitnessEver = currentPopulation[0].fitnessScore;

            Debug.Log($"[EPISODE {currentGeneration} COMPLETED] Best score: {currentPopulation[0].fitnessScore}");

            List<Rivals> nextGeneration = new List<Rivals>();

            // we keep the top performers (elitism) - they go to the next generation without any changes
            for (int i = 0; i < eliteCount; i++)
            {
                Rivals elite = currentPopulation[i];
                nextGeneration.Add(CreateCarAtStart(i,true, elite.sensorLength, elite.brakingStrength, elite.brakingDistanceThreshold, elite.corneringAngleThreshold, elite.greed));
            }

            // crossover and mutation to create the rest of the population
            for (int i = eliteCount; i < populationSize; i++)
            {
                // picking 2 random parents from the top half of the sorted population to breed a child
                Rivals parentA = SelectParent(currentPopulation);
                Rivals parentB = SelectParent(currentPopulation);

                // crossover - we randomly take each gene from either parent to create a child
                float childSensor = (Random.value > 0.5f) ? parentA.sensorLength : parentB.sensorLength;
                float childBrakeStr = (Random.value > 0.5f) ? parentA.brakingStrength : parentB.brakingStrength;
                float childBrakeDist = (Random.value > 0.5f) ? parentA.brakingDistanceThreshold : parentB.brakingDistanceThreshold;
                float childCorner = (Random.value > 0.5f) ? parentA.corneringAngleThreshold : parentB.corneringAngleThreshold;
                float childGreed = (Random.value > 0.5f) ? parentA.greed : parentB.greed;

                // mutation - we randomly tweak the child's genes a bit to maintain diversity in the population and allow for new traits to emerge
                if (Random.value < mutationRate) childSensor += Random.Range(-2f, 2f);
                if (Random.value < mutationRate) childBrakeStr += Random.Range(-0.1f, 0.2f);
                if (Random.value < mutationRate) childBrakeDist += Random.Range(-2f, 2f);
                if (Random.value < mutationRate) childCorner += Random.Range(-2f, 2f);
                if (Random.value < mutationRate) childGreed += Random.Range(-0.1f, 0.1f);

                // spawning the child
                nextGeneration.Add(CreateCarAtStart(i,false, childSensor, childBrakeStr, childBrakeDist, childCorner, childGreed));
            }

            // cleanup - we destroy all the cars from the current population to make way for the next generation
            foreach (var car in currentPopulation)
            {
                Destroy(car.gameObject);
            }
            ClearOldCoins(); // also cleaning the diamonds left on the track from the previous episode

            // new generation becomes the current population and we increment the generation counter
            currentPopulation = nextGeneration;
            currentGeneration++;

            if (CoinSpawner.Instance != null)
            {
                // respawn other 5 diamonds for the new episode
                for (int i = 0; i < CoinSpawner.Instance.maxCoinsOnTrack; i++)
                {
                    CoinSpawner.Instance.SpawnSingleCoin();
                }
            }
        }

        // selection function that picks a random parent from the top half of the sorted population (the better performers) to breed the next generation
        Rivals SelectParent(List<Rivals> pop)
        {
            int randomIndex = Random.Range(0, pop.Count / 2);
            return pop[randomIndex];
        }

        // function that creates a car at the start line with the given DNA parameters (sensor length, braking strength, etc.)
        // and an optional elite indicator if it's an elite car
        Rivals CreateCarAtStart(int spawnIndex, bool isElite,float sLen, float bStr, float bDist, float cAngle, float grd)
        {
            Transform spawnSpot = startPoints[spawnIndex % startPoints.Length];
            Vector3 offset = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.5f, 0.5f), 0);

            GameObject car = Instantiate(carPrefab, spawnSpot.position + offset, spawnSpot.rotation);
            Rivals ai = car.GetComponent<Rivals>();

            ai.InjectDNA(sLen, bStr, bDist, cAngle, grd);
            if (isElite)
            {
                Transform indicator = car.transform.Find("EliteIndicator");
                if (indicator != null)
                {
                    indicator.gameObject.SetActive(true);
                }
            }
            return ai;
        }

        // function to clear all the coins left on the track from the previous episode to ensure a fresh start for the new generation of cars
        void ClearOldCoins()
        {
            GameObject[] oldCoins = GameObject.FindGameObjectsWithTag("Coin");
            foreach (GameObject coin in oldCoins)
            {
                Destroy(coin);
            }
        }
    }
}