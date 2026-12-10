using System;
using UnityEngine;

namespace KoiGame.Cards
{
    public enum CardUpgradeType { Revive, FartLaunch, DartStrike, Bounty, ComboDemon }

    [Serializable]
    public sealed class CardOffer
    {
        public string id;
        public string title;
        [TextArea(2, 5)] public string description;
        public Sprite icon;
        public CardUpgradeType upgrade;
        public float value;
        public int secondaryValue;
    }
}
