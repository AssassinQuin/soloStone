using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class GelbinOfTomorrow
    {
        [LeagueCard("TIME_009", 119918, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Fabled 特殊卡不生成）。
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                foreach (var aura in c.DeckZone.OfType<Spell>().Where(a => a.IsAura)
                    .GroupBy(a => a.Card.Identity).Select(group => group.First()).Take(c.SecretZone.FreeSpace).ToArray())
                    AuraSpellRules.Install(aura);
            }) };
        }
        [LeagueCard("TIME_009t1", 119919, StandardModule = true)]
        internal static void ConfigureGnomish(Card card) => AuraSpellRules.Declare(card, effect: new HealTask(4, EntityType.FRIENDS));
        [LeagueCard("TIME_009t2", 119920, StandardModule = true)]
        internal static void ConfigureMekkatorque(Card card) => AuraSpellRules.Declare(card, effect:
            new CustomTask((g, c, s, t, stack) => {
                var candidates = c.BoardZone.Interactable.Where(m => !m.Untouchable && !m.IsDead).ToArray();
                if (candidates.Length == 0) return;
                var chosen = candidates[g.Random.Next(candidates.Length)];
                Generic.AddEnchantmentBlock(g, Cards.FromId("TIME_009t2e"), (IPlayable)s, chosen);
                chosen.HasDivineShield = true;
            }));
        [LeagueCard("TIME_009t2e", 120815, StandardModule = true)]
        internal static void ConfigureBuff(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(4)) };
        }
    }
}
