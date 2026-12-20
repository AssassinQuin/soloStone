using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 灰烬元素（REV_960，dbf 78375）：3 费 2/4 元素（数值来自 facts）。
    /// 「战吼：下个回合，每当你的对手抽牌时，对手会受到 2 点伤害。」
    /// 战吼把打出时的回合号记在自己身上（私有标签）；之后的对手回合里（回合号更大、当前玩家不是自己）
    /// 他每抽一张，他的英雄吃 2 点伤害；再下一个回合结束时（EitherTurn 的回合结束触发）把记号清掉，
    /// 所以效果只覆盖对手的一个回合，回合顺序被额外回合打乱时也不会提前失效或漏掉。
    /// 抽牌事件来源是抽到的那张牌（TriggerSource.ENEMY 按控制器过滤），伤害打到抽牌一方的英雄。
    /// </summary>
    internal static class AshenElemental
    {
        internal const int DbfId = 78375;

        /// <summary>记在自己身上的回合号：卡牌私有的标签，照周围代码的写法。</summary>
        private const GameTag ArmedTurn = (GameTag)32610;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 dfd908faa27a）。
        [LeagueCard("REV_960", 78375, Version = "dfd908faa27a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => s[ArmedTurn] = g.Turn),
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.DRAW) {
                        TriggerSource = TriggerSource.ENEMY,
                        OwnerCondition = new SelfCondition(me => me[ArmedTurn] > 0
                            && me.Game.Turn > me[ArmedTurn] && me.Game.CurrentPlayer != me.Controller),
                        SingleTask = new CustomTask((g, c, s, t, k) => {
                            if (t?.Controller?.Hero is not Hero hero) return;
                            new EffectContext(g, c.Id, s.Id, hero.Id, k).Damage(hero.Id, 2);
                        })
                    },
                    new Trigger(TriggerType.TURN_END) {
                        EitherTurn = true,
                        SingleTask = new CustomTask((g, c, s, t, k) => {
                            if (s[ArmedTurn] > 0 && g.Turn > s[ArmedTurn] + 1) s.NativeTags.Remove(ArmedTurn);
                        })
                    })
            };
        }
    }
}
