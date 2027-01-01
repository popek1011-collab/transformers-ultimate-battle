using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Put on a roof the chase camera can end up above. The camera does not stop at it. While the roof is between
    /// the camera and the hero it uses a see-through material. It still blocks shots and movement.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class CameraSeeThrough : MonoBehaviour
    {
        [SerializeField] Material fadedMaterial = null;
        [Tooltip("Seconds it stays see-through after it stops hiding the hero, so it does not flicker.")]
        [SerializeField, Min(0f)] float holdTime = 0.2f;

        Renderer surface;
        Material solidMaterial;
        float fadedUntil;
        bool faded;

        void Awake()
        {
            surface = GetComponent<Renderer>();
            solidMaterial = surface.sharedMaterial;
        }

        /// <summary>Called by the camera every frame this hides the hero.</summary>
        public void Fade()
        {
            fadedUntil = Time.time + holdTime;
            SetFaded(true);
        }

        void Update()
        {
            if (faded && Time.time > fadedUntil)
            {
                SetFaded(false);
            }
        }

        void SetFaded(bool value)
        {
            if (faded == value || fadedMaterial == null)
            {
                return;
            }

            faded = value;
            surface.sharedMaterial = value ? fadedMaterial : solidMaterial;
        }
    }
}
