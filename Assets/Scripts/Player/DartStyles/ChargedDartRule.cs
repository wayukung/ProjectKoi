using UnityEngine;

namespace KoiGame.Player.DartStyles
{
    [CreateAssetMenu(menuName = "Koi/Dart Styles/Charged", fileName = "ChargedDartRule")]
    public class ChargedDartRule : DartStyleRule
    {
        [SerializeField, Min(0f)] private float launchPowerMultiplier = 1.5f;
        public override bool RequiresWindup => true;
        public override float WindupDuration => 0.3f;
        public override bool AllowsHold => false;
        public override bool UsesAutomaticHoldProfile => true;
        public override bool HasHyperArmorDuringWindup => true;
        public override float GetLaunchPower(float basePower) => basePower * launchPowerMultiplier;
    }
}
