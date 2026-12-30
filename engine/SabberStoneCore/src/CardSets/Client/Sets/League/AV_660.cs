// 冰血要塞（AV_660）单卡行为文件：目标（Objective）形态——进奥秘区等着的 3 回合计时扫。
// 挂钩点：LeagueCardAttribute 自动登记；计时与结算走 ObjectiveRules 的声明面。
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 冰血要塞（AV_660）：「在你的回合结束时，对所有随从造成 $1 点伤害。持续3回合。」
    /// 目标（Objective）形态：施放时进自己奥秘区（重演实测：真局里打出后奥秘计数 0→1，下一回合结束
    /// 全场敌人各吃 1 点——真局形态是挂在奥秘区里的计时，不是当场结算的附魔；wiki 卡页的机制标签也是
    /// Objective）。每次自己的回合结束扫一次（吃法强，伤害来源还是这张法术），第三次扫完离场进墓地。
    /// 计时与离场都是 ObjectiveRules 的现成语义：Declare(3 回合, 自己回合结束, 每跳都结算)。
    /// </summary>
    internal static class IcebloodGarrison
    {
        internal const int DbfId = 72460;

        /// <summary>持续几个回合（自己回合结束的次数）。</summary>
        private const int Turns = 3;

        [LeagueCard("AV_660", 72460, Version = "b1b6b731d64b")]
        internal static void Configure(Card card)
        {
            // 目标身份标签（ObjectiveRules.Declare 的闸）：本地卡表行的导出早于这张卡的目标形态，
            // 行里还没有 2311，卡文件按真局形态自己声明。
            card.Tags[(GameTag)2311] = 1;
            ObjectiveRules.Declare(card, Turns,
                new DamageTask(1, EntityType.ALLMINIONS, true), ownerEnd: true, everyTick: true);
        }
    }
}
