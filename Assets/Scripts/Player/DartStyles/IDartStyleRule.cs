using UnityEngine;
using KoiGame.Predators;

namespace KoiGame.Player.DartStyles
{
    public enum DartContactResponse { Continue, Stop, Reflect }

    public interface IDartStyleRule
    {
        bool RequiresWindup { get; }
        float WindupDuration { get; }
        bool AllowsHold { get; }
        bool UsesAutomaticHoldProfile { get; }
        bool HasHyperArmorDuringWindup { get; }
        float GetLaunchPower(float basePower);
        void OnDartStarted(KoiMovement movement, Vector2 launchOrigin);
        DartContactResponse OnWallContact(KoiMovement movement, Vector2 incomingDirection);
        void OnWallBounced(KoiMovement movement, Vector2 position);
        DartContactResponse OnEnemyContact(KoiMovement movement, EnemyBase enemy);
    }
}
