using UnityEngine;

namespace Subject22.Blockout
{
    /// <summary>
    /// Floating name tag for a blockout placeholder. Turns to face the Scene view camera in the
    /// editor and the main camera in Play mode, so zone names read from any side.
    /// </summary>
    [ExecuteAlways]
    public class BlockoutLabel : MonoBehaviour
    {
        void LateUpdate()
        {
            Camera cam = Camera.main;
#if UNITY_EDITOR
            if (!Application.isPlaying && UnityEditor.SceneView.lastActiveSceneView != null)
                cam = UnityEditor.SceneView.lastActiveSceneView.camera;
#endif
            if (cam == null) return;
            // TextMesh reads correctly when it faces away from the camera.
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        }
    }
}
