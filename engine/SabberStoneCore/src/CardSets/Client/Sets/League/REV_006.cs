// 可疑的海盗（REV_006）：3 费 3/4 战士随从，战吼发现一张武器牌；对手猜中我的选择，就得到一张复制。
using SabberStoneCore.Enchants;
// 挂钩点：Power.PowerTask 的 DiscoverTask（CardType.WEAPON），猜的分支挂在 DiscoverTask 的 afterDiscoverTask
// （Choose.AfterChooseTask 调它时 target 就是选中的武器）；随机挂 game.OnRandomHappened 记进世界抽样。
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 可疑的海盗（REV_006，dbf 75910）：3 费 3/4 战士稀有随从，「战吼：发现一张武器牌。你的对手如果猜中了
    /// 你的选择，即可获取一张复制。」。
    /// 规则出处：wiki 缓存（private/wiki-cache/REV_006.txt）只有 infobox——Battlecry、Discover、Copy、
    /// Generate；页面无 Rulings，按卡面文本实现。对手的猜没有真人输入：按引擎未答决定的自动随机口径
    /// （DecisionBattlecryTask 对挂起选择用 game.Random 均匀选一款），三张里 1/3 猜中；猜中给对手的手牌
    /// 加一张所选武器的复制（复制走 Griftah 的 Entity.FromCard + AddHandPhase 同一条路，手满即无）。
    /// </summary>
    internal static class SuspiciousPirate
    {
        [LeagueCard("REV_006", 75910, Version = "f2a6802f3db4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                PowerTask = new DiscoverTask(CardType.WEAPON, CardClass.INVALID, default, ChoiceAction.HAND,
                    new CustomTask((game, controller, source, target, stack) =>
                    {
                        // 对手的猜：三选一均匀随机（引擎自动决定的口径）；猜中才给复制。
                        bool hit = game.Random.Next(3) == 0;
                        game.OnRandomHappened(true);
                        if (!hit || target == null) return;
                        var foe = controller.Opponent;
                        if (foe.HandZone.IsFull) return;
                        Generic.AddHandPhase(foe, Entity.FromCard(foe, target.Card,
                            new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id }));
                    }))
            };
        }
    }
}
