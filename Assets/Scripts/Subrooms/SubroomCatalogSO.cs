using System;
using UnityEngine;

namespace KoiGame.Subrooms
{
    [CreateAssetMenu(fileName = "SubroomCatalog_", menuName = "Koi/Subrooms/Room Catalog")]
    public sealed class SubroomCatalogSO : ScriptableObject
    {
        [Serializable]
        public sealed class RoomPair
        {
            public SubroomKind kind;
            public SubroomPrefabDefinition left;
            public SubroomPrefabDefinition right;
        }

        [SerializeField] private RoomPair[] entries = new RoomPair[0];

        public bool Validate(out string error)
        {
            error = null;
            if (entries == null || entries.Length != 2) { error = name + ": exactly two room types are required (Style Change and Shop)"; return false; }
            var seen = new bool[Enum.GetValues(typeof(SubroomKind)).Length];
            foreach (var pair in entries)
            {
                if (pair == null || !Enum.IsDefined(typeof(SubroomKind), pair.kind) || seen[(int)pair.kind])
                { error = name + ": missing, invalid, or duplicate room type"; return false; }
                seen[(int)pair.kind] = true;
                for (int side = 0; side < 2; side++)
                {
                    var prefab = side == 0 ? pair.left : pair.right;
                    string context = name + "/" + pair.kind + "/" + (SubroomSide)side;
                    if (prefab == null) { error = context + ": missing prefab"; return false; }
                    if (prefab.Kind != pair.kind || prefab.Side != (SubroomSide)side)
                    { error = context + ": prefab kind/side does not match catalog"; return false; }
                    if (!prefab.Validate(out error)) { error = context + ": " + error; return false; }
                }
            }
            if (!seen[(int)SubroomKind.StyleChange] || !seen[(int)SubroomKind.Shop] || seen[(int)SubroomKind.Gambling])
            { error = name + ": catalog must include Style Change and Shop only"; return false; }
            return true;
        }

        public bool TrySelect(SubroomSide side, System.Random random, out SubroomPrefabDefinition prefab, out string error)
        {
            return TrySelect(side, random, null, out prefab, out error);
        }

        public bool TrySelect(SubroomSide side, System.Random random, SubroomKind? excludedKind,
            out SubroomPrefabDefinition prefab, out string error)
        {
            prefab = null;
            if (!Validate(out error)) return false;
            if (!Enum.IsDefined(typeof(SubroomSide), side) || random == null) { error = name + ": invalid side or random source"; return false; }
            var eligibleCount = 0;
            foreach (var pair in entries)
                if (!excludedKind.HasValue || pair.kind != excludedKind.Value) eligibleCount++;
            if (eligibleCount == 0)
            {
                error = name + ": no room type is available after excluding " + excludedKind.Value;
                return false;
            }

            int selection = random.Next(eligibleCount);
            SubroomKind kind = default;
            foreach (var pair in entries)
            {
                if (excludedKind.HasValue && pair.kind == excludedKind.Value) continue;
                if (selection-- != 0) continue;
                kind = pair.kind;
                prefab = side == SubroomSide.Left ? pair.left : pair.right;
                return true;
            }
            error = name + ": missing room type " + kind;
            return false;
        }
    }
}
