using UnityEngine;

namespace OttMoonrise.Combat
{
    [CreateAssetMenu(menuName = "OTT Moonrise/Character Class")]
    public sealed class CharacterClass : ScriptableObject
    {
        public string displayName;
        [TextArea] public string description;
        public string weapon;
        public Color accent = Color.white;
        public Sprite emblem;
        public PlayerCombat2D playerPrefab;
        public CombatProfile Profile => playerPrefab.Profile;
    }
}
