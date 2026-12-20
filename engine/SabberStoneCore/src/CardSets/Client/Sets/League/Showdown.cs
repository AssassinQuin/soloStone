using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 决战！（WW_051）：「双方玩家各召唤三个3/3的歹徒，使你召唤的获得突袭。」
    /// 歹徒是衍生 WW_051t（白板 3/3）。先召唤自己的三个（当场给上突袭），再替对手召唤三个。
    /// 两边各自受战场格数的限制，哪一边放不下就只召唤放得下的那几个，一边放不下不影响另一边。
    /// 突袭直接加在召唤出来的实体上，不走共享的任务栈：我方满场时一个歹徒都没有，空栈会让按栈结算的任务崩掉。
    /// </summary>
    internal static class Showdown
    {
        internal const int DbfId = 101109;
        internal const int OutlawDbfId = 101431;
        internal const string OutlawId = "WW_051t";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d44c92ea70f8）。
        [LeagueCard("WW_051", 101109, Version = "d44c92ea70f8")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new CustomTask((g, c, s, t, stack) => SummonMine(g, c, s)),
                    new CustomTask((g, c, s, t, stack) => SummonThree(g, c.Opponent, s)))
            };
        }

        // 我方三个：召唤一只给一只突袭（Effect.Rush 的专属分支顺带处理刚召唤的攻击就绪）。
        private static TaskState SummonMine(Game game, Controller controller, IEntity source)
        {
            for (int i = 0; i < 3 && !controller.BoardZone.IsFull; i++)
            {
                Minion outlaw = SummonOutlaw(game, controller, source);
                if (outlaw != null) Effects.Rush.ApplyTo(outlaw);
            }
            return TaskState.COMPLETE;
        }

        private static TaskState SummonThree(Game game, Controller controller, IEntity source)
        {
            for (int i = 0; i < 3 && !controller.BoardZone.IsFull; i++)
                SummonOutlaw(game, controller, source);
            return TaskState.COMPLETE;
        }

        private static Minion SummonOutlaw(Game game, Controller controller, IEntity source)
        {
            if (controller.BoardZone.IsFull) return null;
            var outlaw = (Minion)Entity.FromCard(controller, Cards.FromId(OutlawId), new EntityData {
                { GameTag.ZONE, (int)Zone.PLAY }, { GameTag.DISPLAYED_CREATOR, source.Id } });
            Generic.SummonBlock.Invoke(game, outlaw, -1, source);
            return outlaw;
        }
    }
}
