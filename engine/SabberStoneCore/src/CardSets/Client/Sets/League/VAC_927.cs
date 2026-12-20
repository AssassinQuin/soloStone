using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 狂飙邪魔（VAC_927，dbf 106584）：2 费 2/2 恶魔/海盗（恶魔猎手，度假岛）。
    /// 「在一个友方海盗攻击后，使你的英雄在本回合中获得+1攻击力。」
    /// 触发挂在它身上：AFTER_ATTACK、来源限定本方随从、条件是攻击者是海盗
    /// （SelfCondition.IsRace(PIRATE)，攻击者随 AFTER_ATTACK 事件到达；它自己也是海盗，
    /// 自己攻击后也加）。「+1 攻击力（本回合）」走英雄的攻击力属性（英雄的光照通道对英雄
    /// 不累计，扣掉武器那一份再写，出处是首席管理官奥丁/陨烬之怒 AV_204 的写法）；「本回合」
    /// 由挂在英雄身上的本卡附魔 VAC_927e（「Increased Attack this turn.」，dbf 109441，行在
    /// 联赛 facts 里）在回合结束扣回去——它带多少、哪回合给的记在自己身上（NUM_1、NUM_2），
    /// 写法照陨烬之力 AV_204e（同一家族的一回合攻击附魔）。
    /// 规则来源：hearthstone.wiki.gg 的 Adrenaline Fiend 词条（2026-12-20 读取）：没有
    /// Rulings/Notes 节。
    /// </summary>
    internal static class AdrenalineFiend
    {
        internal const string EnchantId = "VAC_927e";

        [LeagueCard("VAC_927", 106584, Version = "ccf29dde3684")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = SelfCondition.IsRace(Race.PIRATE),
                    SingleTask = new CustomTask((g, c, s, t, k) => {
                        var hero = c.Hero;
                        int weapon = g.CurrentPlayer == c ? hero.Weapon?.AttackDamage ?? 0 : 0;
                        hero.AttackDamage = hero.AttackDamage - weapon + 1;
                        Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, hero, 1, g.Turn);
                    })
                }
            };
        }

        // 狂飙（VAC_927e，dbf 109441）：附魔「Increased Attack this turn.」。挂在英雄身上，带多少、
        // 哪回合给的记在自己身上（NUM_1、NUM_2，GetInstance 从 AddEnchantmentBlock 的两个数带入）；
        // 回合结束（双方都看，EitherTurn）在「这份攻击是这个回合给的」时扣回去并退场（AV_204e 同一条写法）。
        [LeagueCard(EnchantId, 109441, Version = "356fdd4a20d8")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    EitherTurn = true,
                    FastExecution = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Enchantment buff) || !(buff.Target is Hero hero)) return;
                        int given = buff[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (given <= 0 || buff[GameTag.TAG_SCRIPT_DATA_NUM_2] != g.Turn) return;
                        buff[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                        int weapon = g.CurrentPlayer == c ? hero.Weapon?.AttackDamage ?? 0 : 0;
                        hero.AttackDamage = hero.AttackDamage - weapon - given;
                        RemoveEnchantmentTask.Task.Process(g, c, s, t, stack);
                    })
                }
            };
        }
    }
}
