using UnityEngine;

namespace HorizonVR.Scenarios
{
    /// <summary>
    /// Where the player stands when this scenario starts (or, in the base scene, the hub spot). The loader moves the
    /// player rig here, facing this transform's forward. One per scene.
    /// </summary>
    public sealed class PlayerSpawn : MonoBehaviour
    {
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.2f, 0.85f, 1f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.05f, 0.25f);
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * 0.6f);
        }
    }
}
