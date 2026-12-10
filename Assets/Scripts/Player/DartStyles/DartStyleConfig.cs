using UnityEngine;

namespace KoiGame.Player.DartStyles
{
    [CreateAssetMenu(menuName = "Koi/Dart Style", fileName = "DartStyle")]
    public class DartStyleConfig : ScriptableObject
    {
        [SerializeField] private DartStyleRule rule;
        [SerializeField, Min(1)] private int baseCapacity = 3;
        [SerializeField, Min(0f)] private float capacityMultiplier = 1f;
        [SerializeField, Min(0f)] private float blastRadius = 1.5f;
        [SerializeField, Min(1)] private int blastDamage = 1;

        public DartStyleRule Rule => rule;
        public int EffectiveCapacity => Mathf.Max(1, Mathf.RoundToInt(baseCapacity * capacityMultiplier));
        public float BlastRadius => blastRadius;
        public int BlastDamage => blastDamage;
    }
}
