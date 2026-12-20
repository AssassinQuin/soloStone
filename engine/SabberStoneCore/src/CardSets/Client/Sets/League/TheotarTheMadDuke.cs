using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 癫狂公爵西塔尔（REV_238）：「战吼：从每个玩家的手牌中各发现一张牌并交换。」
    /// 两步发现都开在现有的原实体上（LeagueChoices.PickExisting，写法照液压压裂）：先从自己手里
    /// 随机三张里发现一张，再从对手手里随机三张里发现一张，然后两张原位互换
    /// （SwapRules.ExchangeHandCards：槽位、费用附魔、手牌触发都跟着走）。
    /// 先自己后对手是假设：卡面没说先后；规则上也没有分别，两边的选项都在回答之前就冻结了，互换在
    /// 第二步回答后一次结算。任一只手是空的就不发动（官方说明）。
    /// 第一步答完时旧选择还没关，把第二步的开选择任务排进事件队列：ChooseTask 的收尾在关掉旧选择之后
    /// 会 ProcessTasks，那时才能开出第二个选择。交换的回调经 LeagueChoices 的登记表转交，闭包里带着
    /// 第一步选中的那张；登记表按卡编号覆盖，一局里两次发现先后使用，不会串。
    /// </summary>
    internal static class TheotarTheMadDuke
    {
        internal const int DbfId = 76984;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 fee1677c0ad9）。
        [LeagueCard("REV_238", 76984, Version = "fee1677c0ad9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡面的两段都是发现：选择按发现记（LeagueChoices.DiscoverPick），答完各发一次
            // 「在你发现一张牌后」（league-discover-event 的扫描核对）。
            LeagueChoices.AnswerBy(card, MineChosen);
            LeagueChoices.DiscoverPick(card);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenMine, LeagueChoices.Deliver) };
        }

        // 自己手里的随机三张（游戏的随机源；SampleDistinct 不另发随机通知）。
        private static readonly ISimpleTask OpenMine = new CustomTask((g, c, s, t, k) =>
        {
            if (c.HandZone.IsEmpty || c.Opponent.HandZone.IsEmpty) return;
            var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
            LeagueChoices.PickExisting(ctx, ctx.SampleDistinct(c.HandZone.ToArray(), 3), MineChosen);
        });

        // 第一步答完：选中的先不动，把第二步排进队列（source 是战吼的西塔尔，target 是我选中的那张）。
        private static void MineChosen(IPlayable mine)
        {
            var controller = mine.Controller;
            var game = controller.Game;
            // 挂起的选择此刻还没关，它的 SourceId 就是战吼随从。
            var source = game.IdEntityDic[controller.Choice.SourceId];
            game.TaskQueue.Enqueue(OpenTheirs, controller, source, mine);
        }

        private static readonly ISimpleTask OpenTheirs = new CustomTask((g, c, s, t, k) =>
        {
            var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
            int mineId = t.Id;   // 闭包只带实体号：快照/重试换了图，回答时在选中实体自己的图里解析
            LeagueChoices.PickExisting(ctx, ctx.SampleDistinct(c.Opponent.HandZone.ToArray(), 3),
                theirs => Swap((IPlayable)theirs.Controller.Opponent.Game.IdEntityDic[mineId], theirs));
        });

        private static void Swap(IPlayable mine, IPlayable theirs) => SwapRules.ExchangeHandCards(mine, theirs);
    }
}
