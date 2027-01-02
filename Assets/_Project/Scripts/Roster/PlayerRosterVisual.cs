using UnityEngine;

namespace TransformersUltimateBattle
{
    /// <summary>
    /// Shows the chosen character on the player. The greybox parts stay in the scene, unseen, because driving, melee,
    /// and the transform still move them. Runs after all of those (80) so it copies their final pose.
    /// </summary>
    [DefaultExecutionOrder(90)]
    public sealed class PlayerRosterVisual : MonoBehaviour
    {
        /// <summary>A raised greybox arm counts fully once it has turned this far.</summary>
        const float FullSwingDegrees = 60f;

        static readonly string[] GreyboxParts =
        {
            "Pelvis", "Torso", "Head", "Visor", "Shoulder_L", "Shoulder_R", "Arm_L", "Arm_R", "Leg_L", "Leg_R", "Weapon_R", "VehicleRig", "AirRig"
        };

        CharacterFormController form;
        RobotMeleeController melee;
        SquadBody body;
        Transform greyboxArm;
        Quaternion armRest;
        bool shownAlt;
        bool wasBlending;

        /// <summary>Where the support beam starts in the current form.</summary>
        public Vector3 BeamOrigin => body.BeamOrigin;

        public void Setup(SquadCharacterConfig character, RosterVisualConfig roster)
        {
            form = GetComponent<CharacterFormController>();
            melee = GetComponent<RobotMeleeController>();
            greyboxArm = transform.Find("Arm_R");
            armRest = greyboxArm != null ? greyboxArm.localRotation : Quaternion.identity;
            HideGreybox();
            body = new SquadBody(transform, character, roster, GetComponent<TransformVisualBlend>().VehicleLeanRoot);
            body.Show(false);
            body.GetMuzzles(out Transform robot, out Transform altLeft, out Transform altRight);
            GetComponent<RobotWeaponController>().SetMuzzles(robot, altLeft, altRight);
        }

        void LateUpdate()
        {
            if (body == null || GamePauseState.IsPaused)
            {
                return;
            }

            if (form.IsAltMode != shownAlt)
            {
                shownAlt = form.IsAltMode;
                body.Show(shownAlt);
            }
            else if (wasBlending && !form.IsTransforming)
            {
                // Either the fold is over anyway, or an attack cut it short.
                body.FinishBlend();
            }

            wasBlending = form.IsTransforming;
            CopyMeleeArm();
            body.Animate(Time.deltaTime, transform.InverseTransformDirection(form.PlanarVelocity));
        }

        void CopyMeleeArm()
        {
            if (body.RobotModel == null || greyboxArm == null)
            {
                return;
            }

            Quaternion raise = greyboxArm.localRotation * Quaternion.Inverse(armRest);
            bool free = form.IsTransforming || form.IsAltMode || melee == null;
            body.RobotModel.SetArmSwing(raise, free ? 0f : Mathf.Clamp01(Quaternion.Angle(Quaternion.identity, raise) / FullSwingDegrees));
        }

        void HideGreybox()
        {
            for (int i = 0; i < GreyboxParts.Length; i++)
            {
                Transform part = transform.Find(GreyboxParts[i]);
                if (part == null)
                {
                    continue;
                }

                // Other scripts switch these renderers on and off. This wins over all of them.
                MeshRenderer[] renderers = part.GetComponentsInChildren<MeshRenderer>(true);
                for (int k = 0; k < renderers.Length; k++)
                {
                    renderers[k].forceRenderingOff = true;
                }
            }
        }
    }
}
