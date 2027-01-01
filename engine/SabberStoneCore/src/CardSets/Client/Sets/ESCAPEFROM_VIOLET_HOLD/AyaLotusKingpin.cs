// 艾雅，玉莲帮主（JAIL_504）在开局声明后手，战吼替换幸运币。
using System;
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
    internal static class AyaLotusKingpin
    {
        internal static readonly string[] Ingredients = { "CFM_621t2", "CFM_621t3", "CFM_621t4", "CFM_621t5",
            "CFM_621t6", "CFM_621t8", "CFM_621t9", "CFM_621t10", "CFM_621t37" };
        internal static OfflinePoolFilter Demons => OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DEMON);
        [OfflinePool("JAIL_504", 125989)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("kabal-potion-demon", Demons, new[] { "ROGUE" }) };

        [LeagueCard("JAIL_504", 125989, StandardModule = true)]
        internal static void Configure(Card card)
        {
            Mark(card);
            StartOfGameRules.DeclareSecond(card);
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Counterfeit 挑选特殊卡不生成）。
            card.Entourage = new[] { "JAIL_504t", "JAIL_504t2", "JAIL_504t3", "JAIL_504t3p" };
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/JAIL_504/v1",
                new DiscoverThenContinueTask("JAIL_504t", "JAIL_504t2", "JAIL_504t3"),
                new CustomTask((g,c,s,t,stack) => {
                    var chosen = stack.Playables.Last().Card;
                    c[PayloadRules.CoinReplacement] = chosen.AssetId;
                    foreach (var held in c.HandZone.ToArray()) PayloadRules.ReplaceCoin(held);
                    for (int i = 0; i < 3; i++) Generic.DrawCard(c, chosen);
                })) };
        }

        [LeagueCard("JAIL_504t", 127152, StandardModule = true)]
        internal static void Jade(Card card)
        {
            Mark(card); card.Power = new Power { PowerTask = ComplexTask.Create(new TempManaTask(1), ComplexTask.SummonJadeGolem(SummonSide.DEFAULT)) };
        }
        [LeagueCard("JAIL_504t2", 127153, StandardModule = true)]
        internal static void Grimy(Card card)
        {
            Mark(card); card.Power = new Power { PowerTask = ComplexTask.Create(new TempManaTask(1),
                new CustomTask((g,c,s,t,stack) => {
                    var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.Untouchable && !m.IsDead).ToArray();
                    if (enemies.Length != 0) new DamageTask(2, EntityType.TARGET, true).Process(g,c,s,enemies[g.Random.Next(enemies.Length)]);
                })) };
        }
        [LeagueCard("JAIL_504t3", 127154, StandardModule = true)]
        internal static void Kabal(Card card)
        {
            Mark(card); card.Entourage = new[] { "JAIL_504t3p" };
            card.Power = new Power { PowerTask = ComplexTask.Create(new TempManaTask(1), new CustomTask((g,c,s,t,stack) => {
                var parts = AssembleRules.Take(g, Ingredients.Select(Cards.FromId).ToList(), 2);
                Generic.DrawCard(c, GeneratedDefinitionRules.Potion(parts[0], parts[1]));
            })) };
        }
        [LeagueCard("JAIL_504t3p", 131327, StandardModule = true)]
        internal static void Potion(Card card) { Mark(card); card.Entourage = Ingredients; }

        [LeagueCard("CFM_621t2", 41590, StandardModule = true, UsesLegacy = true)]
        [LeagueCard("CFM_621t3", 41589, StandardModule = true, UsesLegacy = true)]
        [LeagueCard("CFM_621t4", 41588, StandardModule = true, UsesLegacy = true)]
        [LeagueCard("CFM_621t5", 41587, StandardModule = true, UsesLegacy = true)]
        [LeagueCard("CFM_621t6", 41586, StandardModule = true, UsesLegacy = true)]
        [LeagueCard("CFM_621t8", 41584, StandardModule = true, UsesLegacy = true)]
        [LeagueCard("CFM_621t9", 41583, StandardModule = true, UsesLegacy = true)]
        [LeagueCard("CFM_621t10", 41582, StandardModule = true, UsesLegacy = true)]
        [LeagueCard("CFM_621t37", 42068, StandardModule = true, UsesLegacy = true)]
        internal static void Ingredient(Card card)
        {
            Mark(card);
            switch (card.Id)
            {
                case "CFM_621t9":
                    card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                        var demon = OfflineCardPools.Pick(g, Demons, c.HeroClass, 125989);
                        if (demon != null) Generic.DrawCard(c, demon);
                    }) }; break;
                case "CFM_621t5":
                    card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                        var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.Untouchable && !m.IsDead).ToArray();
                        if (enemies.Length != 0) g.Facts.Freeze(enemies[g.Random.Next(enemies.Length)],s);
                    }) }; break;
            }
        }
        [LeagueCard("CFM_621_m4", 42071, StandardModule = true, UsesLegacy = true)]
        [LeagueCard("CFM_621e", 42058, StandardModule = true, UsesLegacy = true)]
        internal static void Dependency(Card card) => Mark(card);
 private static void Mark(Card card) { card.Implemented = true; }
    }
}
