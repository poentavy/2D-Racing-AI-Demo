using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace TopDownRace
{
    public enum AIState
    {
        Cruising,
        Cornering,
        AvoidingWall,
        CollectingCoin
    }

    public class Rivals : MonoBehaviour
    {
        [HideInInspector] public Transform m_TargetDestination;
        [HideInInspector] public int m_WaypointsCounter;
        [HideInInspector] public int m_FinishedLaps;
        [HideInInspector] public bool m_Control = false;

        public float fitnessScore = 0f;
        public int collisionsCount = 0;

        public float sensorLength;
        public float brakingStrength;
        public float brakingDistanceThreshold;
        public float corneringAngleThreshold;
        public float greed;

        private AIState currentState;
        private CarPhysics carPhysics;
        public LayerMask wallLayer;
        private float steering = 0f;
        private Transform currentTargetCoin = null;
        private bool hasDNAInjected = false;

        public void InjectDNA(float sLen, float bStr, float bDist, float cAngle, float grd)
        {
            sensorLength = sLen;
            brakingStrength = bStr;
            brakingDistanceThreshold = bDist;
            corneringAngleThreshold = cAngle;
            greed = grd;
            hasDNAInjected = true;
        }

        void Start()
        {
            m_Control = true;
            m_WaypointsCounter = 1;
            carPhysics = GetComponent<CarPhysics>();


            if (!hasDNAInjected)
            {
                sensorLength = Random.Range(15f, 30f);
                brakingStrength = Random.Range(0.0f, 0.7f);
                brakingDistanceThreshold = Random.Range(10f, 30f);
                corneringAngleThreshold = Random.Range(15f, 35f);
                greed = Random.Range(0.1f, 1.0f);
            }
        }

        void Update()
        {
            if (!GameControl.m_Current.m_StartRace || !m_Control) return;

            m_TargetDestination = RaceTrackControl.m_Main.m_Checkpoints[m_WaypointsCounter].transform;

            DecisionTree();
            BehaviorTree();
        }

        private void DecisionTree()
        {
            bool isWallTooClose = CheckWallSensors();
            currentTargetCoin = LookForCoins(20f);
            float currentSpeed = carPhysics.m_Body.velocity.magnitude;

            if (currentTargetCoin != null)
            {
                if (isWallTooClose)
                {
                    if (greed > 0.75f && currentSpeed < 15f) { currentState = AIState.CollectingCoin; return; }
                    else { currentState = AIState.AvoidingWall; return; }
                }
                else { currentState = AIState.CollectingCoin; return; }
            }

            if (isWallTooClose) { currentState = AIState.AvoidingWall; return; }

            Vector3 movementDirection = m_TargetDestination.position - transform.position;
            movementDirection.z = 0;
            float distanceToWaypoint = movementDirection.magnitude;
            // calculate the angle between the car's forward direction and the movement direction to the waypoint
            float angleToWaypoint = Mathf.Abs(Vector3.SignedAngle(movementDirection.normalized, transform.right, Vector3.forward));

            // decide whether to corner or cruise based on the angle to the waypoint and distance
            if (angleToWaypoint > corneringAngleThreshold && distanceToWaypoint < brakingDistanceThreshold && currentSpeed > 10f)
            {
                currentState = AIState.Cornering;
            }
            else
            {
                currentState = AIState.Cruising;
            }
        }

        private Transform LookForCoins(float radius)
        {
            Collider2D[] hitColliders = Physics2D.OverlapCircleAll(transform.position, radius);
            Transform bestCoin = null;
            float closestDistance = Mathf.Infinity;

            foreach (var hitCollider in hitColliders)
            {
                if (hitCollider.CompareTag("Coin"))
                {
                    Vector3 directionToCoin = hitCollider.transform.position - transform.position; // the direction vector to the coin
                    float angleToCoin = Vector3.Angle(transform.right, directionToCoin); // calculate the angle between the car's forward direction and the direction to the coin

                    // consider coins that are within a certain angle threshold to avoid trying to collect coins that are behind the car
                    if (angleToCoin < 60f)
                    {
                        float distance = directionToCoin.sqrMagnitude; // for optimization
                        // if this coin is closer than the previously found closest coin
                        if (distance < closestDistance)
                        {
                            closestDistance = distance; // update the closest distance and best coin
                            bestCoin = hitCollider.transform; 
                        }
                    }
                }
            }
            return bestCoin;
        }

        private bool CheckWallSensors()
        {
            // the directions for the center, left, and right sensors
            Vector2 forward = transform.right;
            Vector2 leftAngle = Quaternion.Euler(0, 0, 45) * forward;
            Vector2 rightAngle = Quaternion.Euler(0, 0, -45) * forward;

            Vector2 pos = transform.position + transform.right * 3f;

            bool wallDetected = false;
            steering = 0f;
            
            RaycastHit2D hitCenter = Physics2D.Raycast(pos, forward, sensorLength, wallLayer);
            if (hitCenter.collider != null)
            {
                Debug.DrawLine(pos, hitCenter.point, Color.red);
                wallDetected = true;
                steering = -1f;
            }
            else { Debug.DrawRay(pos, forward * sensorLength, Color.green); }

            RaycastHit2D hitLeft = Physics2D.Raycast(pos, leftAngle, sensorLength - 3f, wallLayer);
            if (hitLeft.collider != null)
            {
                Debug.DrawLine(pos, hitLeft.point, Color.red);
                wallDetected = true;
                steering = -1f;
            }
            else { Debug.DrawRay(pos, leftAngle * (sensorLength - 3f), Color.green); }

            RaycastHit2D hitRight = Physics2D.Raycast(pos, rightAngle, sensorLength - 3f, wallLayer);
            if (hitRight.collider != null)
            {
                Debug.DrawLine(pos, hitRight.point, Color.red);
                wallDetected = true;
                steering = 1f;
            }
            else { Debug.DrawRay(pos, rightAngle * (sensorLength - 3f), Color.green); }

            return wallDetected;
        }

        private void BehaviorTree()
        {
            Vector3 targetPos = m_TargetDestination.position;

            // if the current state is CollectingCoin and there is a target coin, set the target position to the coin's position
            if (currentState == AIState.CollectingCoin && currentTargetCoin != null)
            {
                targetPos = currentTargetCoin.position;
            }

            //now we know where we want to go, we can calculate the movement direction and the angle to the target
            Vector3 movementDirection = targetPos - transform.position;
            movementDirection.z = 0;
            movementDirection.Normalize();

            // calculate the angle between the car's forward direction and the movement direction
            float delta = Vector3.SignedAngle(movementDirection, transform.right, Vector3.forward);

            switch (currentState)
            {
                case AIState.Cruising: ExecuteCruising(delta); break;
                case AIState.Cornering: ExecuteCornering(delta); break;
                case AIState.AvoidingWall: ExecuteAvoidingWall(); break;
                case AIState.CollectingCoin: ExecuteCollectingCoin(delta); break;
            }

            if (Mathf.Abs(delta) > 90f)
            {
                fitnessScore -= carPhysics.m_Body.velocity.magnitude * Time.deltaTime * 5f;
            }

            if (currentState != AIState.AvoidingWall)
            {
                fitnessScore += carPhysics.m_Body.velocity.magnitude * Time.deltaTime * 2f;
            }
            float speed = carPhysics.m_Body.velocity.magnitude;

            if (speed > 15f && Mathf.Abs(delta) > 40f)
            {
                fitnessScore -= 1f;
            }
        }

        private void ExecuteAvoidingWall()
        {
            // when avoiding a wall, we want to steer away from it and not accelerate to give the car more control
            carPhysics.m_InputAccelerate = 0.6f;
            carPhysics.m_InputSteer = steering;
        }

        private void ExecuteCruising(float deltaAngle)
        {
            // when cruising, we want to accelerate fully and steer towards the target
            carPhysics.m_InputAccelerate = 1f;
            carPhysics.m_InputSteer = (carPhysics.m_InputAccelerate < 0) ? Mathf.Clamp(0.5f * deltaAngle, -1, 1) : -Mathf.Clamp(0.5f * deltaAngle, -1, 1);
        }

        private void ExecuteCornering(float deltaAngle)
        {
            // when cornering, we want to brake and steer more aggressively towards the target to make the turn
            carPhysics.m_InputAccelerate = brakingStrength;
            carPhysics.m_InputSteer = (carPhysics.m_InputAccelerate < 0) ? Mathf.Clamp(0.8f * deltaAngle, -1, 1) : -Mathf.Clamp(0.8f * deltaAngle, -1, 1);
        }

        private void ExecuteCollectingCoin(float deltaAngle)
        {
            // when collecting a coin, we want to accelerate but also steer towards the coin
            // if the angle to the coin is large, we can reduce acceleration to give more control for steering

            if (Mathf.Abs(deltaAngle) > 15f) carPhysics.m_InputAccelerate = 0.5f;
            else carPhysics.m_InputAccelerate = 1f;

            carPhysics.m_InputSteer = (carPhysics.m_InputAccelerate < 0) ? Mathf.Clamp(0.8f * deltaAngle, -1, 1) : -Mathf.Clamp(0.8f * deltaAngle, -1, 1);
        }
        public void Checkpoint(int num)
        {
            if (num == m_WaypointsCounter)
            {
                // each time the car reaches the correct checkpoint, we reward it with fitness points
                // this encourages the car to follow the track and complete laps
                fitnessScore += 500f;
                if (num == 0)
                {
                    m_FinishedLaps++;
                    GameControl.m_Current.RivalsLapEndCheck(this);
                }
                m_WaypointsCounter++;
                if (m_WaypointsCounter > RaceTrackControl.m_Main.m_Checkpoints.Length - 1) m_WaypointsCounter = 0;
            }
        }

        void OnTriggerEnter2D(Collider2D collider)
        {
            if (collider.CompareTag("Coin"))
            {
                fitnessScore += 400f;
                Destroy(collider.gameObject);
                if (CoinSpawner.Instance != null) { CoinSpawner.Instance.CoinCollected(); }
            }
        }

        void OnCollisionStay2D(Collision2D collision)
        {
            fitnessScore -= 300f;
            collisionsCount++;
        }

        void OnCollisionEnter2D(Collision2D collision)
        {
            fitnessScore -= 400f;
        }
    }
}