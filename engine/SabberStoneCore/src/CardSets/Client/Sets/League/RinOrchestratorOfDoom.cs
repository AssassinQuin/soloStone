using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 末日管弦家林恩（ETC_071，dbf 90463）：嘲讽（卡表标签），亡语：「双方玩家各抽两张牌，各弃两张牌，
    /// 并各摧毁牌库顶的两张牌。」按文本的顺序一人一轮三件事：先抽两张（手牌满就烧掉），再从当时的手牌里
    /// 随机弃两张（不够就全弃），最后摧毁牌库顶的两张（牌库里剩几张毁几张）；先主方后对方。
    /// 牌库顶是 DeckZone 的末尾（抽牌就是从那里抽）。毁掉走 DestroyCardBlock：进墓地并当场触发
    /// 它「被销毁」的效果（炉底燃料一类的牌要照发）。
    /// </summary>
    internal static class RinOrchestratorOfDoom
    {
        internal const int DbfId = 90463;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b88f32d870e2）。
        [LeagueCard("ETC_071", 90463, Version = "b88f32d870e2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, k) => Collapse(g, c, k)) };
        }

        private static void Collapse(Game game, Controller controller, TaskStack stack)
        {
            foreach (var player in new[] { controller, controller.Opponent })
            {
                Generic.Draw(player);
                Generic.Draw(player);
                for (int i = 0; i < 2 && player.HandZone.Count > 0; i++)
                    Generic.DiscardBlock(player, player.HandZone[game.Random.Next(player.HandZone.Count)]);
                for (int i = 0; i < 2 && player.DeckZone.Count > 0; i++)
                    LeagueDeckTop.DestroyTopOfDeck(player, 1);
            }
        }
    }
}
