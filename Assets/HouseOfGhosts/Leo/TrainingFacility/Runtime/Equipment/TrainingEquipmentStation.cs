using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HouseOfGhosts.Training
{
    /// <summary>
    /// One equipment station. Two kinds:
    /// - A unique tool (the flashlight, the Holy Pistol): the station never spawns a copy. "Recall" releases the tool
    ///   so Leo's belt slot pulls it back, or moves it to the station's dock when it has no belt slot.
    /// - A consumable (Holy Pistol magazines): the station keeps at most <see cref="capacity"/> of them alive. A used
    ///   one is replaced, a lost one is brought back; the count never grows.
    /// Training equipment exists only in this scene, so nothing can carry over into an investigation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingEquipmentStation : MonoBehaviour, ITrainingResettable
    {
        public string equipmentName = "Equipment";

        [Header("Unique tool")]
        public XRGrabInteractable item;
        [Tooltip("The belt slot that owns the tool. When set, the belt returns the tool by itself once it is released.")]
        public BeltSlot homeSlot;
        public Transform dock;

        [Header("Consumable")]
        public GameObject pickupPrefab;
        public Transform[] spawnPoints = Array.Empty<Transform>();
        [Min(1)] public int capacity = 2;
        [Tooltip("Seconds before a used consumable is replaced.")]
        public float respawnDelay = 2f;
        [Tooltip("A consumable left further than this from the station (and not held) is brought back.")]
        public float lostDistance = 14f;

        /// <summary>Raised whenever a station recalled or refilled its equipment.</summary>
        public static event Action<TrainingEquipmentStation> Recalled;

        public int AliveCount => CountAlive();
        public bool IsConsumable => pickupPrefab != null;

        readonly List<GameObject> m_Spawned = new List<GameObject>();
        float m_RespawnTimer;
        float m_NextCheck;

        void Start()
        {
            if (IsConsumable)
                Refill();
        }

        void Update()
        {
            if (!IsConsumable || Time.time < m_NextCheck)
                return;
            m_NextCheck = Time.time + 0.5f;
            Maintain(0.5f);
        }

        /// <summary>Keeps the tray stocked. Public so tests can step it.</summary>
        public void Maintain(float deltaTime)
        {
            Prune();
            RecoverLost();
            if (m_Spawned.Count >= capacity)
            {
                m_RespawnTimer = 0f;
                return;
            }
            m_RespawnTimer += deltaTime;
            if (m_RespawnTimer >= respawnDelay)
            {
                m_RespawnTimer = 0f;
                SpawnOne();
            }
        }

        /// <summary>Unique tool: send it home. Consumable: bring strays back and fill the tray.</summary>
        public void Recall()
        {
            if (IsConsumable)
            {
                Refill();
            }
            else if (item != null)
            {
                if (item.isSelected && item.interactionManager != null && (homeSlot == null || !homeSlot.IsHolstered))
                    item.interactionManager.CancelInteractableSelection((IXRSelectInteractable)item);
                if (homeSlot == null && dock != null)
                {
                    var body = item.GetComponent<Rigidbody>();
                    if (body != null && !body.isKinematic)
                    {
                        body.linearVelocity = Vector3.zero;
                        body.angularVelocity = Vector3.zero;
                    }
                    item.transform.SetPositionAndRotation(dock.position, dock.rotation);
                }
            }
            TrainingAudio.Play(TrainingSound.Reset, transform.position, 0.8f);
            Recalled?.Invoke(this);
        }

        public void ResetToStart() => Recall();

        /// <summary>Returns every existing consumable to the tray and spawns only what is missing.</summary>
        public void Refill()
        {
            Prune();
            for (var index = 0; index < m_Spawned.Count; index++)
                PlaceAt(m_Spawned[index], index);
            while (m_Spawned.Count < capacity && SpawnOne())
            {
            }
            m_RespawnTimer = 0f;
        }

        /// <summary>Destroys this station's consumables (scene cleanup, tests).</summary>
        public void Clear()
        {
            for (var index = 0; index < m_Spawned.Count; index++)
            {
                if (m_Spawned[index] != null)
                    Destroy(m_Spawned[index]);
            }
            m_Spawned.Clear();
        }

        bool SpawnOne()
        {
            if (pickupPrefab == null || spawnPoints.Length == 0 || m_Spawned.Count >= capacity)
                return false;
            var instance = Instantiate(pickupPrefab);
            instance.name = pickupPrefab.name + " (Training)";
            m_Spawned.Add(instance);
            PlaceAt(instance, m_Spawned.Count - 1);
            return true;
        }

        void PlaceAt(GameObject instance, int slot)
        {
            if (instance == null || spawnPoints.Length == 0)
                return;
            var grab = instance.GetComponent<XRBaseInteractable>();
            if (grab != null && grab.isSelected)
                return;
            var point = spawnPoints[slot % spawnPoints.Length];
            if (point == null)
                return;
            var body = instance.GetComponent<Rigidbody>();
            if (body != null && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
            instance.transform.SetPositionAndRotation(point.position, point.rotation);
        }

        void RecoverLost()
        {
            for (var index = 0; index < m_Spawned.Count; index++)
            {
                var instance = m_Spawned[index];
                if (instance == null)
                    continue;
                var position = instance.transform.position;
                if (position.y < -1.5f || Vector3.Distance(position, transform.position) > lostDistance)
                    PlaceAt(instance, index);
            }
        }

        void Prune()
        {
            for (var index = m_Spawned.Count - 1; index >= 0; index--)
            {
                var instance = m_Spawned[index];
                if (instance == null || !instance.activeInHierarchy || IsUsedUp(instance))
                    m_Spawned.RemoveAt(index);
            }
        }

        static bool IsUsedUp(GameObject instance)
        {
            var pickup = instance.GetComponent<HolyBulletPickup>();
            return pickup != null && pickup.IsCollected;
        }

        int CountAlive()
        {
            Prune();
            return m_Spawned.Count;
        }
    }
}
