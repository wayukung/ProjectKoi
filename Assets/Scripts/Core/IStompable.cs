using KoiGame.Player;

namespace KoiGame.Core
{
    public interface IStompable
    {
        /// <summary>
        /// Process stomp interaction when a player stomps this object.
        /// </summary>
        /// <param name="player">The player executing the stomp.</param>
        /// <returns>True if the stomp was successfully processed.</returns>
        bool OnStomped(KoiMovement player);

        /// <summary>
        /// Upward velocity impulse applied to player upon stomping.
        /// </summary>
        float BouncePower { get; }

        /// <summary>
        /// Whether stomping this object refills all player stamina charges.
        /// </summary>
        bool RefillStaminaOnStomp { get; }
    }
}
