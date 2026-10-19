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
            if (entries == null || entries.Length != 3) { error = name + ": exactly three room types are required"; return false; }
            var seen = new bool[3];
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
            return true;
        }

        public bool TrySelect(SubroomSide side, System.Random random, out SubroomPrefabDefinition prefab, out string error)
        {
            prefab = null;
            if (!Validate(out error)) return false;
            if (!Enum.IsDefined(typeof(SubroomSide), side) || random == null) { error = name + ": invalid side or random source"; return false; }
            var kind = (SubroomKind)random.Next(3);
            foreach (var pair in entries)
                if (pair.kind == kind) { prefab = side == SubroomSide.Left ? pair.left : pair.right; return true; }
            error = name + ": missing room type " + kind;
            return false;
        }
    }
}
