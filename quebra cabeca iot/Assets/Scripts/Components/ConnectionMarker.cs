using UnityEngine;

namespace IoTLab
{
    /// <summary>
    /// A small glowing ball shown at the plug point a cable end is about to use.
    /// Green means the end can be plugged there, red means it cannot (for example the point is already used).
    /// </summary>
    public class ConnectionMarker : MonoBehaviour
    {
        private Renderer ball;

        /// <summary>Creates the marker under a parent. It starts hidden.</summary>
        public static ConnectionMarker Create(Transform parent)
        {
            var go = new GameObject("ConnectionMarker");
            go.transform.SetParent(parent, false);
            var marker = go.AddComponent<ConnectionMarker>();
            marker.ball = ProceduralShapes.Sphere("Ball", go.transform, Vector3.zero, 0.006f,
                MaterialFactory.GetGlowing(new Color(0.2f, 1f, 0.3f))).GetComponent<Renderer>();
            go.SetActive(false);
            return marker;
        }

        public bool IsVisible => gameObject.activeSelf;

        public void Show(Vector3 worldPosition, bool valid)
        {
            transform.position = worldPosition;
            ball.sharedMaterial = MaterialFactory.GetGlowing(valid ? new Color(0.2f, 1f, 0.3f) : new Color(1f, 0.2f, 0.2f));
            gameObject.SetActive(true);
        }

        public void Hide()
        {
            gameObject.SetActive(false);
        }
    }
}
