using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BobTheBartender
    {

        // 招募随从（BG31_BOBt2）：把一个敌方随从的复制放进手里，对手得到三枚幸运币（进对手的手牌，手牌满就烧掉）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8078a2132a4e）。
        [LeagueCard("BG31_BOBt2", 117725, Version = "8078a2132a4e")]
        internal static void ConfigureRecruit(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var board = c.Opponent.BoardZone.Interactable;
                if (board.Length == 0) return;
                var minion = board[g.Random.Next(board.Length)];
                g.OnRandomHappened(true);
                Generic.Copy(c, s, minion, Zone.HAND);
                for (int i = 0; i < 3; i++)
                    Generic.DrawCard(c.Opponent, Cards.FromId("GAME_005"));
            }) };
        }
    }
}
