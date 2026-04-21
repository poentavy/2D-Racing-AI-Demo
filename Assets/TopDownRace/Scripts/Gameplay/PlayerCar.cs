using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TopDownRace
{
    public enum PlayerAIState
    {
        Cruising,
        Cornering,
        AvoidingWall,
        CollectingCoin
    }

    public class PlayerCar : MonoBehaviour
    {
        [HideInInspector] public float m_Speed;
        [HideInInspector] public int m_CurrentCheckpoint;
        [HideInInspector] public bool m_Control = false;

        public static PlayerCar m_Current;

        public float fitnessScore = 0f;
        public int collisionsCount = 0;


        public float sensorLength = 20f;
        public float brakingStrength = 0.4f;
        public float brakingDistanceThreshold = 18f;
        public float corneringAngleThreshold = 25f;
        public float greed = 0.6f;

        private PlayerAIState currentState;
        private CarPhysics carPhysics;
        public LayerMask wallLayer;
        private float avoidanceSteer = 0f;

        private Transform targetDestination;
        private Transform currentTargetCoin = null;

        void Awake()
        {
            m_Current = this;
        }

        void Start()
        {
            m_CurrentCheckpoint = 1;
            m_Control = true;
            m_Speed = 80;
            carPhysics = GetComponent<CarPhysics>();
        }

        void Update()
        {
            if (!GameControl.m_Current.m_StartRace || !m_Control) return;

            targetDestination = RaceTrackControl.m_Main.m_Checkpoints[m_CurrentCheckpoint].transform;

            DecisionTree();
            BehaviorTree();
        }

        private void DecisionTree()
        {
            bool isWallTooClose = CheckWallSensors();
            currentTargetCoin = LookForCoins(20f);

            if (currentTargetCoin != null)
            {
                if (isWallTooClose)
                {
                    if (greed > 0.75f) { currentState = PlayerAIState.CollectingCoin; return; }
                    else { currentState = PlayerAIState.AvoidingWall; return; }
                }
                else { currentState = PlayerAIState.CollectingCoin; return; }
            }

            if (isWallTooClose) { currentState = PlayerAIState.AvoidingWall; return; }

            Vector3 movementDirection = targetDestination.position - transform.position;
            movementDirection.z = 0;
            float distanceToWaypoint = movementDirection.magnitude;
            float angleToWaypoint = Mathf.Abs(Vector3.SignedAngle(movementDirection.normalized, transform.right, Vector3.forward));

            if (angleToWaypoint > corneringAngleThreshold && distanceToWaypoint < brakingDistanceThreshold)
            {
                currentState = PlayerAIState.Cornering;
            }
            else
            {
                currentState = PlayerAIState.Cruising;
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
                    Vector3 directionToCoin = hitCollider.transform.position - transform.position;
                    float angleToCoin = Vector3.Angle(transform.right, directionToCoin);

                    if (angleToCoin < 60f)
                    {
                        float distance = directionToCoin.sqrMagnitude;
                        if (distance < closestDistance)
                        {
                            closestDistance = distance;
                            bestCoin = hitCollider.transform;
                        }
                    }
                }
            }
            return bestCoin;
        }

        private bool CheckWallSensors()
        {
            Vector2 forward = transform.right;
            Vector2 leftAngle = Quaternion.Euler(0, 0, 45) * forward;
            Vector2 rightAngle = Quaternion.Euler(0, 0, -45) * forward;

            Vector2 pos = transform.position + transform.right * 3f;

            bool wallDetected = false;
            avoidanceSteer = 0f;

            RaycastHit2D hitCenter = Physics2D.Raycast(pos, forward, sensorLength, wallLayer);
            if (hitCenter.collider != null)
            {
                Debug.DrawLine(pos, hitCenter.point, Color.red);
                wallDetected = true;
                avoidanceSteer = (hitCenter.distance < 8f) ? -1f : -0.5f;
            }
            else { Debug.DrawRay(pos, forward * sensorLength, Color.green); }

            RaycastHit2D hitLeft = Physics2D.Raycast(pos, leftAngle, sensorLength - 3f, wallLayer);
            if (hitLeft.collider != null)
            {
                Debug.DrawLine(pos, hitLeft.point, Color.red);
                wallDetected = true;
                avoidanceSteer = (hitLeft.distance < 8f) ? -1f : -0.5f;
            }
            else { Debug.DrawRay(pos, leftAngle * (sensorLength - 3f), Color.green); }

            RaycastHit2D hitRight = Physics2D.Raycast(pos, rightAngle, sensorLength - 3f, wallLayer);
            if (hitRight.collider != null)
            {
                Debug.DrawLine(pos, hitRight.point, Color.red);
                wallDetected = true;
                avoidanceSteer = (hitRight.distance < 8f) ? 1f : 0.5f;
            }
            else { Debug.DrawRay(pos, rightAngle * (sensorLength - 3f), Color.green); }

            return wallDetected;
        }

        private void BehaviorTree()
        {
            Vector3 targetPos = targetDestination.position;

            if (currentState == PlayerAIState.CollectingCoin && currentTargetCoin != null)
            {
                targetPos = currentTargetCoin.position;
            }

            Vector3 movementDirection = targetPos - transform.position;
            movementDirection.z = 0;
            movementDirection.Normalize();

            float delta = Vector3.SignedAngle(movementDirection, transform.right, Vector3.forward);

            switch (currentState)
            {
                case PlayerAIState.Cruising: ExecuteCruising(delta); break;
                case PlayerAIState.Cornering: ExecuteCornering(delta); break;
                case PlayerAIState.AvoidingWall: ExecuteAvoidingWall(); break;
                case PlayerAIState.CollectingCoin: ExecuteCollectingCoin(delta); break;
            }

            if (currentState != PlayerAIState.AvoidingWall)
            {
                fitnessScore += carPhysics.m_Body.velocity.magnitude * Time.deltaTime * 2f;
            }
        }

        private void ExecuteAvoidingWall()
        {
            carPhysics.m_InputAccelerate = 0f;
            carPhysics.m_InputSteer = avoidanceSteer;
        }

        private void ExecuteCruising(float deltaAngle)
        {
            carPhysics.m_InputAccelerate = 1f;
            if (carPhysics.m_InputAccelerate < 0)
                carPhysics.m_InputSteer = Mathf.Clamp(0.5f * deltaAngle, -1, 1);
            else
                carPhysics.m_InputSteer = -Mathf.Clamp(0.5f * deltaAngle, -1, 1);
        }

        private void ExecuteCornering(float deltaAngle)
        {
            carPhysics.m_InputAccelerate = brakingStrength;
            if (carPhysics.m_InputAccelerate < 0)
                carPhysics.m_InputSteer = Mathf.Clamp(0.8f * deltaAngle, -1, 1);
            else
                carPhysics.m_InputSteer = -Mathf.Clamp(0.8f * deltaAngle, -1, 1);
        }

        private void ExecuteCollectingCoin(float deltaAngle)
        {
            if (Mathf.Abs(deltaAngle) > 15f) carPhysics.m_InputAccelerate = 0.5f;
            else carPhysics.m_InputAccelerate = 1f;

            carPhysics.m_InputSteer = (carPhysics.m_InputAccelerate < 0) ? Mathf.Clamp(0.8f * deltaAngle, -1, 1) : -Mathf.Clamp(0.8f * deltaAngle, -1, 1);
        }

        void OnTriggerEnter2D(Collider2D collider)
        {
            if (collider.CompareTag("Coin"))
            {
                fitnessScore += 300f;
                Destroy(collider.gameObject);
                if (CoinSpawner.Instance != null) { CoinSpawner.Instance.CoinCollected(); }
            }
        }

        void OnCollisionStay2D(Collision2D collision)
        {
            fitnessScore -= 5f;
            collisionsCount++;
        }

        void OnCollisionEnter2D(Collision2D collision)
        {
            fitnessScore -= 50f;
        }
    }
}