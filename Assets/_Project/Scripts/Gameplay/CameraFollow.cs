using UnityEngine;

namespace TowerClimber.Gameplay
{
    /// <summary>Simple top-down follow (~58 deg). Swap for Cinemachine later.</summary>
    public class CameraFollow : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0, 18, -11);
        public float smoothing = 8f;

        void Start() { transform.rotation = Quaternion.LookRotation(-offset.normalized); }
        void LateUpdate()
        {
            if (target == null) return;
            transform.position = Vector3.Lerp(transform.position, target.position + offset, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
        }
    }
}
