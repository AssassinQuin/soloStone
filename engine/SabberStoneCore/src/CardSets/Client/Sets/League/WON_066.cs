using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 时光大盗姆诺兹多（WON_066，dbf 102601）：7 费 6/6 的牧师传说龙（战吼）。「战吼：如果你的牌库里
    /// 没有相同的牌，则发现一张龙牌，并对所有其他随从造成等同于其法力值消耗的伤害。」
    /// 规则出处（Hearthstone Wiki 的 Murozond, Thief of Time 页，2026-12-15 下载原页读过；页面没有备注
    /// 一节，补丁记录里卡面自 27.2.0.183876 加入后没改过，只有 30.0 的钻石卡解锁文案改动）：
    /// <list type="bullet">
    /// <item>「牌库里没有相同的牌」：问开局那副牌表（DeckbuildingRules.StartedWithNoDuplicates，
    /// 瑞亚丝塔萨 WW_824 同一条路；两张重印版算同一张）。</item>
    /// <item>「发现一张龙牌」：引擎的 DRAGON 发现池（DiscoverTask），选中的龙进手牌。页面的
    /// Wiki mechanics 是「Battlecry, Deal damage, Discover, Generate」——没有 Summon，卡面也没有
    /// 「并召唤它」：龙不召唤，进手牌。</item>
    /// <item>顺序按文本：先发现、作答之后再伤害（伤害量取决于选中的那条龙，续接任务在作答后跑）。</item>
    /// <item>「所有其他随从」：除姆诺兹多本尊以外两边的所有随从（EntityType.ALLMINIONS_NOSOURCE，
    /// 上游「a Dragon, deal 3 damage to all other minions」同一条路）；伤害 = 选中的龙在实体上的费用
    /// （entity.Cost），战吼伤害不吃法强。</item>
    /// </list>
    /// </summary>
    internal static class MurozondThiefOfTime
    {
        internal const int DbfId = 102601;

        [LeagueCard("WON_066", DbfId, Version = "584993521255")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                // 条件与发现都摆在任务树里（league-discover-event 反射 Power 图找配方；藏在 lambda 里的
                // DiscoverTask 图里看不见，会被判成「没有标记路径」）。
                PowerTask = ComplexTask.Conditional(
                    new SelfCondition(p => DeckbuildingRules.StartedWithNoDuplicates(p.Controller)),
                    new DiscoverTask(DiscoverType.DRAGON, Blast))
            };
        }

        // 作答后的伤害：所有其他随从（两边、除本尊）吃等同于选中龙费用的伤害。
        private static readonly ISimpleTask Blast = new CustomTask((g, c, s, t, k) => {
            if (t == null) return;
            new DamageTask(t.Cost, EntityType.ALLMINIONS_NOSOURCE).Process(g, c, s, t, k);
        });
    }
}
