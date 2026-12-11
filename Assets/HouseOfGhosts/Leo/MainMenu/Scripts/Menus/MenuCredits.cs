using System;
using System.Collections.Generic;
using UnityEngine;

namespace HouseOfGhosts.Menu
{
    /// <summary>Editable credits (Resources/HouseOfGhostsMenu/MenuCredits). Only list what people actually did.</summary>
    [CreateAssetMenu(menuName = "House of Ghosts/Menu/Credits", fileName = "MenuCredits")]
    public sealed class MenuCredits : ScriptableObject
    {
        public const string ResourcePath = "HouseOfGhostsMenu/MenuCredits";

        [Serializable]
        public sealed class Person
        {
            public string name;
            public string role;
            [TextArea(1, 3)] public string description;
        }

        public string teamName = "Kamer vol spoken team";
        public List<Person> team = new List<Person>();
        [TextArea(3, 10)] public string thirdParty = "";
        [TextArea(1, 3)] public string footer = "";
    }
}
