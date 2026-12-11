using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>Keeps a small decorative sprite turned towards the player's camera.</summary>
    [AddComponentMenu("House of Ghosts/Menu/Face Camera")]
    public sealed class MenuFaceCamera : MonoBehaviour
    {
        Transform m_Camera;

        void LateUpdate()
        {
            if (m_Camera == null)
            {
                var main = Camera.main;
                if (main == null)
                    return;
                m_Camera = main.transform;
            }
            var direction = transform.position - m_Camera.position;
            if (direction.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.LookRotation(direction);
        }
    }
}
