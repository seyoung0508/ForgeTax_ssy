using UnityEngine;

namespace Smithy
{
    /// <summary>항상 카메라를 바라본다 (3D 텍스트 라벨용).</summary>
    public sealed class Billboard : MonoBehaviour
    {
        void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position, Vector3.up);
        }
    }
}
