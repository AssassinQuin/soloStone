using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 滑翔（SCH_356，dbf 60153）：4 费法术。「将你的手牌洗入你的牌库，抽四张牌。
    /// 流放：你的对手做出相同行为。」
    /// 结算块：把自己手里的牌逐张洗回牌库（Generic.ShuffleIntoDeck，手牌自己的触发照发），
    /// 再抽四张；流放判定用引擎的 OutcastRules.PlayedFromEdge（手牌两端才算流放），
    /// 满足时对手也把整手牌洗回去、抽四张。
    /// </summary>
    internal static class Glide
    {
        internal const int DbfId = 60153;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 325c82565f00）。
        [LeagueCard("SCH_356", 60153, Version = "325c82565f00")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                ShuffleAndDraw(c, s);
                if (OutcastRules.PlayedFromEdge((IPlayable)s))   // 流放：对手做出相同行为
                    ShuffleAndDraw(c.Opponent, s);
            }) };
        }

        // 整手牌洗回牌库（先离手——ShuffleIntoDeck 自己不挪出原区域），然后抽四张
        // （牌库不够就抽干、多余的按引擎的烧牌规则处理）。
        private static void ShuffleAndDraw(Controller player, IEntity sender)
        {
            foreach (var card in player.HandZone.ToArray())
            {
                Generic.RemoveFromZone(player, card);
                Generic.ShuffleIntoDeck(player, sender, card);
            }
            new DrawTask(4).Process(player.Game, player, sender, null, new TaskStack());
        }
    }
}
