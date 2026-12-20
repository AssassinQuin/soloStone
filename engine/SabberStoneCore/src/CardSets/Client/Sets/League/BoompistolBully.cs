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
    /// 持枪恶霸（YOD_033，dbf 56131）：5 费 4/4。
    /// 「战吼：下个回合敌方战吼牌的法力值消耗增加（5）点。」
    /// 对对手手牌战吼牌的加费光环，从打出起挂到对手的下一个回合结束：战吼把「对手的下一个
    /// 回合号」（当前回合 +1，玩家轮流行动）记到对手身上（私有标签），那个回合结束时
    /// （RemoveTrigger 对照恶霸）光环整个撤掉。中间「我方当前回合」对局里对手不能出牌，
    /// 所以这段提前挂上的加价不影响对局（引擎的光环不支持按回合条件对 OP_HAND 重估，
    /// 挂一整段是等价的近似；对手在我回合被效果出牌的极角落情况会多加 5 费）。
    /// </summary>
    internal static class BoompistolBully
    {
        internal const int DbfId = 56131;

        /// <summary>记在对手身上的回合号：卡牌私有的标签。</summary>
        private const GameTag NextEnemyTurn = (GameTag)32610;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4bce98bf0c1d）。
        [LeagueCard("YOD_033", 56131, Version = "4bce98bf0c1d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => c.Opponent[NextEnemyTurn] = g.Turn + 1),
                Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(5)) {
                    Condition = SelfCondition.IsBattleCryCard,
                    RemoveTrigger = (TriggerType.TURN_END, new SelfCondition(me =>
                        me.Controller.Opponent[NextEnemyTurn] > 0
                        && me.Game.Turn >= me.Controller.Opponent[NextEnemyTurn]))
                }
            };
        }
    }
}
