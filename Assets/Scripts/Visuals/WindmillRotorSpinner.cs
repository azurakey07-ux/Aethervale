using UnityEngine;

namespace Aethervale.Visuals
{
    /// <summary>
    /// Smoothly rotates dark-oak medieval windmill sails on Aethervale 2.0 Hunyuan3D-2.1 windmill towers.
    /// </summary>
    public class WindmillRotorSpinner : MonoBehaviour
    {
        [SerializeField] private float degreesPerSecond = 26f;

        private void Update()
        {
            transform.Rotate(0f, 0f, -degreesPerSecond * Time.deltaTime, Space.Self);
        }
    }
}
