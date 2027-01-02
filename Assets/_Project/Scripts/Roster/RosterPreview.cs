using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// The turning 3D model on the character-select screen. It stands on its own little stage far below the arena and is
    /// filmed into a texture. Runs on real time, because the match is frozen while the panel is open.
    /// </summary>
    public sealed class RosterPreview : MonoBehaviour
    {
        static readonly Vector3 StagePosition = new Vector3(0f, -400f, 0f);
        static readonly Color Backdrop = new Color(0.09f, 0.13f, 0.19f, 1f);

        RosterVisualConfig roster;
        Transform turntable;
        SquadBody body;
        float formTimer;
        bool alt;

        public RenderTexture Picture { get; private set; }

        public static RosterPreview Create(Transform owner, RosterVisualConfig roster, int width, int height)
        {
            RosterPreview preview = new GameObject("RosterPreview").AddComponent<RosterPreview>();
            preview.transform.SetParent(owner, false);
            preview.transform.position = StagePosition;
            preview.roster = roster;
            preview.Picture = new RenderTexture(width, height, 24) { name = "RosterPreview" };
            Camera view = new GameObject("PreviewCamera").AddComponent<Camera>();
            view.transform.SetParent(preview.transform, false);
            view.transform.localPosition = new Vector3(0f, 3.5f, 13f);
            view.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, 2.3f, 0f) - view.transform.localPosition);
            view.fieldOfView = 28f;
            view.nearClipPlane = 0.3f;
            view.farClipPlane = 40f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Backdrop;
            view.targetTexture = preview.Picture;
            return preview;
        }

        public void Show(SquadCharacterConfig character)
        {
            if (turntable != null)
            {
                turntable.gameObject.SetActive(false);
                Destroy(turntable.gameObject);
            }

            turntable = new GameObject("Turntable").transform;
            turntable.SetParent(transform, false);
            turntable.localRotation = Quaternion.Euler(0f, -25f, 0f);
            body = new SquadBody(turntable, character, roster);
            alt = false;
            body.Show(false);
            formTimer = roster.previewFormSeconds;
        }

        void Update()
        {
            if (body == null)
            {
                return;
            }

            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            turntable.Rotate(0f, roster.previewDegreesPerSecond * dt, 0f, Space.Self);
            formTimer -= dt;
            if (formTimer <= 0f)
            {
                formTimer = roster.previewFormSeconds;
                alt = !alt;
                body.Show(alt);
            }

            body.Animate(dt, Vector3.zero);
        }

        void OnDestroy()
        {
            if (Picture != null)
            {
                Picture.Release();
                Destroy(Picture);
            }
        }
    }
}
