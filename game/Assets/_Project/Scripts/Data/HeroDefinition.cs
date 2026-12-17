using ChaosDoom.Core.Content;
using UnityEngine;

namespace ChaosDoom.Data
{
    /// <summary>
    /// Authoring asset for a hero. Runtime systems read this through
    /// <c>HeroDefinition</c>; the server receives a signed JSON export of the
    /// same data. Content IDs are immutable after release.
    /// </summary>
    [CreateAssetMenu(menuName = "Chaos Doom/Hero", fileName = "Hero")]
    public sealed class HeroDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Stable content ID, e.g. hero.rook. Never reuse or rename after release.")]
        public string contentId = "hero.rook";
        public string displayName = "Rook";
        public HeroRole role = HeroRole.Tank;
        [TextArea(3, 6)] public string fantasy;
        [Range(1, 5)] public int difficulty = 1;

        [Header("Stats")]
        [Min(1f)] public float maxHealth = 280f;
        [Min(0f)] public float moveSpeed = 5.6f;
        [Range(0f, 0.9f)] public float damageResistance;
        [Min(1f)] public float capsuleHeight = 1.8f;

        [Header("Kit")]
        public HeroPassive passive = new();
        [SerializeField] private AbilityDefinition[] abilities = new AbilityDefinition[2];
        public AbilityDefinition ultimate;
        public UnlockRule unlock = new();

        public AbilityDefinition Ability1 => abilities.Length > 0 ? abilities[0] : null;
        public AbilityDefinition Ability2 => abilities.Length > 1 ? abilities[1] : null;

        public bool HasValidContentId => !string.IsNullOrWhiteSpace(contentId) && contentId.StartsWith("hero.");
    }

    [System.Serializable]
    public sealed class HeroPassive
    {
        public string contentId = "passive.rook.unbroken";
        [TextArea(2, 4)] public string description;
    }

    [System.Serializable]
    public sealed class UnlockRule
    {
        public UnlockType type = UnlockType.Starter;
        [Min(0)] public int sparksCost;
        public string achievementId;
    }

    public enum UnlockType
    {
        Starter,
        Sparks,
        Achievement,
        Event
    }
}
