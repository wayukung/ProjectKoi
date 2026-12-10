using UnityEngine;

namespace KoiGame.Player.DartStyles
{
    [CreateAssetMenu(menuName = "Koi/Dart Styles/Default", fileName = "DefaultDartRule")]
    public class DefaultDartRule : DartStyleRule
    {
        public override bool RequiresWindup => false;
        public override float WindupDuration => 0f;
        public override bool AllowsHold => true;
        public override float GetLaunchPower(float basePower) => basePower;
    }
}
