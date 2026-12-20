using SabberStoneCore.Actions;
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
    /// 冰血要塞（AV_660）：「在你的回合结束时，对所有随从造成 $1 点伤害。持续3回合。」
    /// 施放时给自己挂一张 3 回合的计时附魔（Generic.AddEnchantmentBlock，附魔实体上记着还剩几回合，
    /// 写法同 EMERALD_DREAM 的 RottenApple）：附魔带着本卡的回合结束触发，在自己回合结束时结算一次
    /// （吃法强，伤害来源还是这张法术），计数减一，减到 0 时把附魔移除。施放的那个回合的结束算第一次，
    /// 所以一共三次。伤害的死亡统一等到回合结束的效果结算完再处理（引擎的回合结束流程自己做）。
    /// 卡表里没有这张卡的附魔 ID（AV_660e 不在卡表里），所以附魔直接用本卡的定义，触发挂在 Power.Trigger 上；
    /// 法术实体自己出牌时也会被挂上同一个触发，法术进墓地时引擎按换区规则把它移除，实际只有附魔上的那一份在计数。
    /// </summary>
    internal static class IcebloodGarrison
    {
        internal const int DbfId = 72460;

        /// <summary>持续几个回合（自己回合结束的次数）。</summary>
        private const int Turns = 3;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b1b6b731d64b）。
        [LeagueCard("AV_660", 72460, Version = "b1b6b731d64b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = Install,
                Trigger = new Trigger(TriggerType.TURN_END) {
                    TriggerSource = TriggerSource.ALL,
                    FastExecution = true,
                    SingleTask = Tick
                }
            };
        }

        // num1 写在附魔实体的 TAG_SCRIPT_DATA_NUM_1 上，就是剩下的次数。
        private static readonly ISimpleTask Install = new CustomTask((g, c, s, t, stack) =>
            Generic.AddEnchantmentBlock(g, s.Card, (IPlayable)s, c, Turns));

        private static readonly ISimpleTask Tick = new CustomTask((g, c, s, t, stack) => {
            if (!(s is Enchantment timer)) return;
            new DamageTask(1, EntityType.ALLMINIONS, true).Process(g, c, timer.Creator, null, stack);
            if (--timer[GameTag.TAG_SCRIPT_DATA_NUM_1] <= 0) timer.Remove();
        });
    }
}
