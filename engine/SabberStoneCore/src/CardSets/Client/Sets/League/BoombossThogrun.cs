using System.Linq;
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
    /// 爆破工头索格伦（WW_372）：「战吼：将3张TNT炸药洗入你对手的牌库。当抽到炸药时，炸毁其手牌，牌库和面板上的各一张牌。」
    /// 战吼用 AddCardTo（OP_DECK，3 张）：照引擎的洗牌块洗进对方牌库，牌库满了放不进的不放。
    /// TNT炸药（WW_372t）是衍生法术，「抽到时施放」：引擎的抽牌流程（Actions.Draw）对带 TopdeckTask 的牌，
    /// 抽进手牌后先把它挪到搁置区再结算这个任务。抽到时手牌已经满了（被烧掉）就不结算，和别的抽到时施放的牌一样。
    /// 结算：手牌、牌库、战场上各随机销毁一张（炸药不会炸掉手牌和牌库里的别的炸药，卡牌维基的说明），
    /// 然后这张炸药进墓地，再抽一张牌补上。
    /// 手牌和牌库里的牌用 Generic.DestroyCardBlock（进墓地，它自己“被销毁时”的效果当场结算，比如炉底燃料抽 2）；
    /// 战场上的是随从，照 DestroyTask 的写法销毁，亡语在之后的死亡阶段结算。
    /// </summary>
    internal static class BoombossThogrun
    {
        internal const int DbfId = 101367;
        internal const string TntId = "WW_372t";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b6607f002148）。
        [LeagueCard("WW_372", 101367, Version = "b6607f002148")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddCardTo(TntId, EntityType.OP_DECK, 3) };
        }

        // 衍生法术 TNT炸药：抽到时施放。随机摧毁你的手牌，牌库和战场上的各一张牌（TNT炸药除外）。
        [LeagueCard("WW_372t", 102028, Version = "08e95b578a49")]
        internal static void ConfigureTnt(Card card)
        {
            card.Implemented = true;
            // 卡表的精简版没带“抽到时施放”这个机制标签，文本里写着；补上，抽到时才算一次“抽到时施放”的施放。
            card.Tags[GameTag.CASTSWHENDRAWN] = 1;
            card.Power = new Power { TopdeckTask = new CustomTask(BlowUp) };
        }

        private static void BlowUp(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            // 此时这张炸药在搁置区，不在手牌里。
            var hand = controller.HandZone.Where(p => p.Card.Id != TntId).ToArray();
            if (hand.Length > 0)
                Generic.DestroyCardBlock(controller, hand[Pick(game, hand.Length)]);
            var deck = controller.DeckZone.Where(p => p.Card.Id != TntId).ToArray();
            if (deck.Length > 0)
                Generic.DestroyCardBlock(controller, deck[Pick(game, deck.Length)]);
            var board = controller.BoardZone.Interactable;
            if (board.Length > 0)
            {
                var minion = board[Pick(game, board.Length)];
                Actions.DeathContextRules.RecordDestroy(minion, source);
                minion.Destroy();
            }
            controller.GraveyardZone.Add(controller.SetasideZone.Remove((IPlayable)source));
            if (game.State == State.RUNNING && controller.Hero.Health > 0) Generic.Draw(controller);
        }

        // 随机挑一个下标。
        private static int Pick(Game game, int count)
        {
            game.OnRandomHappened(true);
            return game.Random.Next(count);
        }
    }
}
