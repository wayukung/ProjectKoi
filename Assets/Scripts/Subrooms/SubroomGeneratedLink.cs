using System;
using UnityEngine;

namespace KoiGame.Subrooms
{
    [Serializable]
    public sealed class SubroomGeneratedLink
    {
        [SerializeField] private SubroomTrigger entrance;
        [SerializeField] private SubroomPrefabDefinition instance;
        public SubroomTrigger Entrance => entrance;
        public SubroomPrefabDefinition Instance => instance;
        public SubroomGeneratedLink(SubroomTrigger entrance, SubroomPrefabDefinition instance)
        { this.entrance = entrance; this.instance = instance; }
    }
}
