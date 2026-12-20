using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 分裂星岩（GDB_331）：「亡语：召唤两个4/4的分裂块岩。」亡语链：分裂块岩（GDB_331t1）
    /// 「亡语：召唤两个2/2的分裂飞石」，分裂飞石（GDB_331t2）「亡语：召唤两个1/1的碎石」，
    /// 碎石（GDB_331t3）是白板。召唤走自定义小块，场满就停：能放几个放几个（SummonTask 场满
    /// 返回 STOP，会把死亡结算的队列堵死，亡语触发里不能用）。
    /// </summary>
    internal static class SplittingSpacerock
    {
        internal const int DbfId = 112029;
        internal const int BoulderDbfId = 112375;
        internal const int FlystoneDbfId = 112376;
        internal const int GravelDbfId = 112377;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e8ae0793d114）。
        [LeagueCard("GDB_331", 112029, Version = "e8ae0793d114")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask(SummonPair("GDB_331t1")) };
        }

        // 分裂块岩（4/4）：亡语召唤两个 2/2 的分裂飞石。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 334e127b3120）。
        [LeagueCard("GDB_331t1", 112375, Version = "334e127b3120")]
        internal static void ConfigureBoulder(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask(SummonPair("GDB_331t2")) };
        }

        // 分裂飞石（2/2）：亡语召唤两个 1/1 的碎石。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1e86f69833e6）。
        [LeagueCard("GDB_331t2", 112376, Version = "1e86f69833e6")]
        internal static void ConfigureFlystone(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new SummonTask("GDB_331t3", 2) };
        }

        // 碎石（1/1）：白板。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 00bf67783753）。
        [LeagueCard("GDB_331t3", 112377, Version = "00bf67783753")]
        internal static void ConfigureGravel(Card card)
        {
            card.Implemented = true;
        }

        private static Action<Game, Controller, IEntity, IPlayable, TaskStack> SummonPair(string tokenId) =>
            (game, controller, source, target, stack) => {
                for (int i = 0; i < 2 && !controller.BoardZone.IsFull; i++)
                {
                    var minion = Entity.FromCard(controller, Cards.FromId(tokenId),
                        new EntityData { [GameTag.ZONE] = (int)Zone.PLAY, [GameTag.DISPLAYED_CREATOR] = source.Id }) as Minion;
                    if (minion == null) return;
                    Generic.SummonBlock(game, minion, -1, source);
                }
            };
    }
}
