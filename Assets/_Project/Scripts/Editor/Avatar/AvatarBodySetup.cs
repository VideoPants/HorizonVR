using UnityEngine;
using UnityEngine.AI;
using W = HorizonVR.Editor.SceneWiringUtility;

namespace HorizonVR.Editor
{
    /// <summary>Adds the optional body layer to any humanoid avatar root: NavMeshAgent (human-sized) + AvatarBodyActor.</summary>
    public static class AvatarBodySetup
    {
        public static void Apply(GameObject root)
        {
            var agent = W.Ensure<NavMeshAgent>(root);
            agent.radius = 0.25f;
            agent.height = 1.7f;
            agent.speed = 0.9f;
            agent.acceleration = 3f;
            agent.angularSpeed = 0f; // AvatarBodyActor turns the body to face the walking direction
            agent.stoppingDistance = 0.05f;
            agent.autoBraking = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            agent.enabled = false; // AvatarBodyActor enables it once the scenario's NavMesh is loaded (no "no valid NavMesh")
            W.Ensure<AvatarBodyActor>(root);
        }
    }
}
