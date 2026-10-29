using UnityEngine;

namespace KoiGame.Player.DartStyles
{
    public abstract class DartStyleRule : ScriptableObject, IDartStyleRule
    {
        public abstract bool RequiresWindup { get; }
        public abstract float WindupDuration { get; }
        public abstract bool AllowsHold { get; }
        public virtual bool UsesAutomaticHoldProfile => false;
        public virtual bool HasHyperArmorDuringWindup => false;
        public abstract float GetLaunchPower(float basePower);
        public virtual void OnDartStarted(KoiMovement movement, Vector2 launchOrigin) { }
        public virtual DartContactResponse OnWallContact(KoiMovement movement, Vector2 incomingDirection) => DartContactResponse.Stop;
        public virtual void OnWallBounced(KoiMovement movement, Vector2 position) { }
        public virtual DartContactResponse OnEnemyContact(KoiMovement movement, KoiGame.Predators.EnemyBase enemy) => DartContactResponse.Stop;
    }
}
