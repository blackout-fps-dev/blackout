using UnityEngine;

// BLACKOUT in-map story trigger.
//
// The reference document used OnTriggerEnter + SetActive(false), which fires once and then the object is
// gone for good: after a death and a checkpoint reload the stage could never start again. This version
// keeps the trigger alive, records that it fired, and lets the checkpoint system reset it.
//
// Depends on UnityEngine and StoryDirector only.
namespace Blackout.Story
{
    [RequireComponent(typeof(Collider))]
    public class StoryStageTrigger : MonoBehaviour
    {
        [Header("Stage")]
        public StoryDirector director;
        public int stageId = 2;
        [Header("Firing")]
        public bool fireOnce = true;
        public bool requireObjectiveFree = true;
        [Header("Player detection")]
        [Tooltip("Optional. If empty, the object with the CharacterController or Rigidbody is accepted.")]
        public string playerTag = "Player";

        [SerializeField] bool hasFired;

        public bool HasFired { get { return hasFired; } }

        void Reset()
        {
            Collider c = GetComponent<Collider>();
            if (c != null) c.isTrigger = true;
        }

        void OnTriggerEnter(Collider other)
        {
            if (director == null) { Debug.LogError("StoryStageTrigger: no director assigned."); return; }
            if (hasFired && fireOnce) return;
            if (!IsPlayer(other)) return;
            if (requireObjectiveFree && director.IsRunning) return;

            if (!director.StartStage(stageId)) return;   // the director refuses duplicate ids and unknown stages
            hasFired = true;
        }

        bool IsPlayer(Collider other)
        {
            if (!string.IsNullOrEmpty(playerTag) && other.CompareTag(playerTag)) return true;
            // Fallback: accept a CharacterController or a Rigidbody body, so a missing tag cannot break the flow.
            if (other.GetComponent<CharacterController>() != null) return true;
            if (other.attachedRigidbody != null) return true;
            return false;
        }

        // Called by the checkpoint loader so the stage can be entered again after a reload.
        public void Rearm()
        {
            hasFired = false;
        }

        public void MarkFired()
        {
            hasFired = true;
        }
    }
}
