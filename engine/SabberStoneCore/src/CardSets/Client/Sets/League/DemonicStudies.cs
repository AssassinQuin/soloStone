using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 恶魔研习（SCH_158，dbf 59628）：「发现一张恶魔牌。你的下一张恶魔牌法力值消耗减少（1）点。」
    /// 发现从离线池里按种族恶魔三选一，选中的新实体进手牌；随后把 SCH_158e 挂到玩家身上：
    /// 它的手牌光环把研习恶魔（SCH_158e2，减费附魔）带到手里每一张恶魔牌上，任一张恶魔随从被打出时
    /// （费用结算在先、触发在后）光环撤掉，只减一张。
    /// </summary>
    internal static class DemonicStudies
    {
        internal const int DbfId = 59628;
        internal const int AuraDbfId = 60182;
        internal const int ReduceDbfId = 60185;

        private const string RecipeKey = "league/sch-158-demonic-studies/v1";

        /// <summary>发现的离线池：可收集的恶魔随从。登记见文件尾部的 LeagueWarlockPools。</summary>
        internal static OfflinePoolFilter DemonPool() => OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DEMON);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 09ba0268d2e8）。
        [LeagueCard("SCH_158", 59628, Version = "09ba0268d2e8")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask(RecipeKey,
                new DiscoverThenContinueTask(DemonPool(), recipeDbfId: DbfId),
                TakeChosen) };
        }

        private static readonly ISimpleTask TakeChosen = new CustomTask((g, c, s, t, k) =>
        {
            var chosen = k.Playables.SingleOrDefault();
            if (chosen == null) return;
            Generic.RemoveFromZone(c, chosen);
            Generic.AddHandPhase(c, chosen);
            new AddEnchantmentTask("SCH_158e", EntityType.CONTROLLER).Process(g, c, s, null, k);
        });

        // SCH_158e「你的下一张恶魔牌法力值消耗减少（1）点」：手牌光环，挂减费附魔；打出恶魔时撤掉。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bcc21eed6f2e）。
        [LeagueCard("SCH_158e", 60182, Version = "bcc21eed6f2e")]
        internal static void ConfigureAura(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.HAND, "SCH_158e2") {
                Condition = new SelfCondition(p => p.Card.IsRace(Race.DEMON)),
                RemoveTrigger = (TriggerType.PLAY_MINION, new SelfCondition(p => p.Card.IsRace(Race.DEMON))) } };
        }

        // SCH_158e2「Costs (1) less.」：被光环带到恶魔牌上的减费附魔。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0176f6969c5d）。
        [LeagueCard("SCH_158e2", 60185, Version = "0176f6969c5d")]
        internal static void ConfigureReduce(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
        }
    }

    /// <summary>
    /// 联赛卡自己登记的发现池（离线池要先登记才发现得到；属性收集器扫整个程序集）。
    /// </summary>
    internal static class LeagueWarlockPools
    {
        [OfflinePool("SCH_158", 59628)]
        internal static PoolRequirement[] Declare() => new[] {
            new PoolRequirement("demon-minion", DemonicStudies.DemonPool(), new[] { "WARLOCK" })
        };
    }
}
