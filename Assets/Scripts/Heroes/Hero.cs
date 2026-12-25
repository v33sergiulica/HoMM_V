using UnityEngine;
using System.Collections.Generic;
using HommClone.Turns;
using HommClone.Spells;
using HommClone.Creatures;

namespace HommClone.Heroes
{
    /// <summary>
    /// Represents a commanding Hero participating on the sideline of the battle timeline.
    /// Does not occupy grid tiles and cannot be directly targeted or killed.
    /// </summary>
    public class Hero : MonoBehaviour, ITimelineParticipant
    {
        [Header("Hero Info")]
        [SerializeField] private string heroName = "Hero";
        [SerializeField] [Range(1, 2)] private int playerIndex = 1;
        [SerializeField] private Sprite icon;

        [Header("Hero Stats")]
        [SerializeField] private int attack = 5;
        [SerializeField] private int defense = 5;
        [SerializeField] private int spellPower = 5;
        [SerializeField] private int knowledge = 5;
        [SerializeField] private int morale = 0;
        [SerializeField] private int luck = 0;

        [Header("Spellbook")]
        [SerializeField] private List<Spell> spells = new List<Spell>();

        private float atb = 0f;
        private int currentMana;
        private HommClone.World.HeroData _data; // Skills and perks; null for a hero without any

        // ITimelineParticipant implementations
        public string Name => heroName;
        public int PlayerIndex => playerIndex;
        public float ATB { get => atb; set => atb = value; }
        public float Initiative => 10f; // Heroes have initiative 10
        public Sprite Icon => icon;
        public bool IsDead => false; // Heroes are sidelined and never die directly in combat
        public int SpellPower => spellPower + CreatureStack.GetStrongestChannel(playerIndex);
        public int CasterLevel => _data != null ? Mathf.Max(1, _data.level) : 1;

        /// <summary>
        /// Skills, perks and level behind this hero; null for one without any.
        /// </summary>
        public HommClone.World.HeroData Data => _data;

        // Hero Properties
        public int Attack => attack;
        public int Defense => defense;
        public int Knowledge => knowledge;
        public int MaxMana => knowledge * 10;
        public int CurrentMana => currentMana;
        public int Morale => morale;
        public int Luck => luck;
        public List<Spell> Spells => spells;

        public void SetStats(int atk, int def, int sp, int knw, int mor = 0, int lck = 0, string hName = null, Sprite portrait = null, int pIndex = 1)
        {
            attack = atk;
            defense = def;
            spellPower = sp;
            knowledge = knw;
            morale = mor;
            luck = lck;
            playerIndex = pIndex;
            if (!string.IsNullOrEmpty(hName)) heroName = hName;
            if (portrait != null) icon = portrait;
            currentMana = MaxMana;
        }

        public void SyncSpellsFromData(HommClone.World.HeroData data)
        {
            spells.Clear();
            _data = data;
            if (data == null) return;

            if (data.knownSpells != null)
            {
                for (int i = 0; i < data.knownSpells.Count; i++)
                {
                    Spell raw = data.knownSpells[i];
                    if (raw == null) continue;
                    Spell canonical = SpellCatalog.Canonicalize(raw);
                    if (canonical != null && !SpellCatalog.ContainsSameSpell(spells, canonical))
                    {
                        spells.Add(canonical);
                        Spell mass = SpellCatalog.GetMassVersion(canonical);
                        if (mass != null && HasPerk(CombatRules.GetEffectSpell(canonical.Id).massPerk)) spells.Add(mass);
                    }
                }
            }
        }

        public SpellMastery GetMasteryForSpell(Spell spell)
        {
            return spell == null || _data == null ? SpellMastery.None : _data.GetSchoolMastery(spell.School);
        }

        public bool HasPerk(string perkId) => _data != null && _data.HasUnlockedPerk(perkId);

        public bool KnowsSpell(Spell spell)
        {
            return SpellCatalog.ContainsSameSpell(spells, spell);
        }

        private void Awake()
        {
            EnsureCollider();
        }

        private void EnsureCollider()
        {
            if (GetComponent<Collider>() == null)
            {
                var col = gameObject.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 1f, 0f);
                col.radius = 0.6f;
                col.height = 2.0f;
            }
        }

        private void Start()
        {
            EnsureCollider();
            // Set initial mana pool based on knowledge
            if (currentMana <= 0) currentMana = MaxMana;
        }

        public void OnTurnStart()
        {
            Debug.Log($"[Hero Turn] {heroName}'s turn starts on the sidelines.");
        }

        public void ConsumeMana(int amount)
        {
            currentMana = Mathf.Max(0, currentMana - amount);
        }

        public void GainMana(int amount)
        {
            currentMana = Mathf.Max(currentMana, Mathf.Min(MaxMana, currentMana + amount));
        }

        /// <summary>
        /// Renders a sideline direct ranged projectile strike against an enemy stack.
        /// </summary>
        public System.Collections.IEnumerator DirectAttackCoroutine(CreatureStack target, System.Action onComplete)
        {
            if (target == null || target.IsDead)
            {
                onComplete?.Invoke();
                yield break;
            }

            Debug.Log($"[Hero Strike] {heroName} strikes {target.gameObject.name} directly from the sidelines!");

            var view = GetComponent<Hero3DView>();
            if (view != null) view.PlayAttackAnimation();

            int finalDamage = target.DodgesAttack(CreatureTrait.None) ? 0 : CombatRules.GetHeroStrikeDamage(attack, target.Defense, target.Frostbite);
            
            // Apply damage
            int countBefore = target.Count;
            target.TakeDamage(finalDamage);
            int kills = Mathf.Max(0, countBefore - target.Count);
            string outcome = CreatureStack.FormatAttackOutcome(finalDamage, kills);
            UI.BattleUIManager.LogCombatEvent(
                $"{UI.BattleUIManager.FormatParticipantTag(heroName, playerIndex)} strikes {UI.BattleUIManager.FormatParticipantTag(target.Name, target.PlayerIndex)}{outcome}.");

            // Spawn floating text in gold color
            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null && finalDamage > 0)
            {
                uiManager.SpawnDamageText(
                    target.transform.position + Vector3.up * 1.8f, 
                    $"-{finalDamage}\n<color=#ffcc44><size=75%>Hero Strike</size></color>", 
                    new Color(1f, 0.8f, 0.2f)
                );
            }

            yield return new WaitForSeconds(1.5f);
            onComplete?.Invoke();
        }

        /// <summary>
        /// Casts a spell from the hero's own mana, with the hero's school mastery.
        /// </summary>
        public System.Collections.IEnumerator CastSpellCoroutine(Spell spell, SpellAim aim, System.Action onComplete)
        {
            if (spell == null || currentMana < spell.GetManaCost(this) || !spell.CanCastAt(this, aim))
            {
                onComplete?.Invoke();
                yield break;
            }

            ConsumeMana(spell.GetManaCost(this));
            SpellMastery mastery = GetMasteryForSpell(spell);
            Debug.Log($"[Hero Spell] {heroName} casts {spell.SpellName} ({mastery}). Mana remaining: {currentMana}/{MaxMana}");

            if (TryGetComponent<Hero3DView>(out Hero3DView view)) view.PlayCastAnimation();

            yield return new WaitForSeconds(SpellBurstVfx.Announce(spell, transform.position + Vector3.up * 1.6f, aim));
            spell.Apply(this, aim, mastery);

            yield return new WaitForSeconds(1.5f);
            onComplete?.Invoke();
        }
    }
}
