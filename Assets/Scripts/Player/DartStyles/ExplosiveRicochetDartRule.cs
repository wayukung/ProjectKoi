using UnityEngine;
using KoiGame.Predators;

namespace KoiGame.Player.DartStyles
{
    [CreateAssetMenu(menuName = "Koi/Dart Styles/Explosive Ricochet", fileName = "ExplosiveRicochetDartRule")]
    public class ExplosiveRicochetDartRule : DartStyleRule
    {
        [SerializeField, Min(0f)] private float launchStunDuration = 0.3f;
        public override bool RequiresWindup => false;
        public override float WindupDuration => 0f;
        public override bool AllowsHold => false;
        public override float GetLaunchPower(float basePower) => basePower;
        public override DartContactResponse OnWallContact(KoiMovement movement, Vector2 incomingDirection) => DartContactResponse.Reflect;
        public override void OnWallBounced(KoiMovement movement, Vector2 position)
        {
            movement.RestartDartAtRicochet();
            movement.ResolveDartBurst(position, movement.ActiveDartStyle.BlastRadius);
        }
        public override void OnDartStarted(KoiMovement movement, Vector2 launchOrigin)
        {
            movement.ApplyDartLaunchStun(launchStunDuration);
            movement.ResolveDartBurst(launchOrigin, movement.ActiveDartStyle.BlastRadius);
        }
    }
}
