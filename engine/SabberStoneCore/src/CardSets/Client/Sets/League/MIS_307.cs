using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 水宝宝鱼人（MIS_307，dbf 108625）：1 费 1/1 鱼人。「巨型化。战吼：召唤一个具有突袭的鱼人宝宝，属性值等同于本随从的。」
    /// 巨型化（Gigantify）同微型化，是从手牌打出时的效果（Actions/OnPlayRules）：打出来以后往手里加一张 8 费 8/8 的巨型版
    /// MIS_307t1，落在这张牌原来在手里的位置；被召唤的不加。
    /// 鱼人宝宝是模塑鱼人宝宝（MIS_307t，1 费 1/1 突袭），召唤在本随从右边，属性值写成结算时本随从的攻击力和生命值上限
    /// （Wiki 的机制写的是设置攻击、设置生命；卡表的 ATK、HEALTH 两个数，不带本随从受的伤），写法同街舞起跳 Breakdance。
    /// 场面满了召唤不出来。
    /// </summary>
    internal static class MurlocGrowfin
    {
        internal const string Tinyfin = "MIS_307t";

        private static readonly ISimpleTask SummonTinyfin = new CustomTask((g, c, s, t, k) => {
            if (!(s is Minion me) || me.Zone != c.BoardZone) return;
            int attack = me.AttackDamage, health = me.BaseHealth;
            int tiny = new EffectContext(g, c.Id, s.Id, stack: k).Summon(Tinyfin, me.ZonePosition + 1);
            if (tiny == 0) return;
            var body = (Minion)g.IdEntityDic[tiny];
            body.AttackDamage = attack;
            body.BaseHealth = health;
        });

        [LeagueCard("MIS_307", 108625, Version = "2a17befc7d34")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.OnPlayAdds = new[] { "MIS_307t1" };
            card.Power = new Power { PowerTask = SummonTinyfin };
        }

        // 巨型水宝宝鱼人（MIS_307t1）：8 费 8/8，同一个战吼；没有巨型化。
        [LeagueCard("MIS_307t1", 108627, Version = "bea5c4fc2cfa")]
        internal static void ConfigureGigantic(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = SummonTinyfin };
        }

        // 模塑鱼人宝宝（MIS_307t）：1 费 1/1 突袭，突袭来自定义标签；属性值由战吼改写。
        [LeagueCard("MIS_307t", 108626, Version = "9f624f6c41e1")]
        internal static void ConfigureTinyfin(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
