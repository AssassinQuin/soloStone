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
    /// 小玩物小屋（VAC_334）：地标（冷却 4）。「抽一张牌。如果你在本回合中使用抽到的这张牌，重新开启本地标。」
    /// 激活：走引擎的抽牌块抽一张，把抽到的那张记在地标身上——引擎的载荷条目（PayloadRules），链到抽到的实体、记下回合；
    /// 只记最近抽到的那一张。激活的花费和冷却由 LocationRules 自己做。
    /// 地标上还有一个触发器：本家每打出一张牌，如果正是这个回合抽到的那张，就 LocationRules.Reopen 把自己重新开启
    /// （冷却和耗尽清零，同一回合可以再激活）；最后一次充能已经把地标用掉时没有可重开的东西。上回合记下的条目作废。
    /// </summary>
    internal static class KnickknackShack
    {
        internal const int DbfId = 107762;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 fcd74cf308d1）。
        [LeagueCard("VAC_334", 107762, Version = "fcd74cf308d1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                LocationActivation = new LocationActivation {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask(DrawAndMark)
                },
                Trigger = new Trigger(TriggerType.PLAY_CARD) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(Reopen)
                }
            };
        }

        private static void DrawAndMark(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            IPlayable drawn = Generic.Draw(controller);
            foreach (var stale in PayloadRules.Entries(source, DbfId)) PayloadRules.Remove(stale);
            if (drawn == null) return;
            var entry = PayloadRules.StoreCard(source, DbfId, drawn.Card);
            entry[PayloadRules.Link] = drawn.Id;
            entry[PayloadRules.Value] = game.Turn;
        }

        private static void Reopen(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            bool playedTheDrawnCard = false;
            foreach (var entry in PayloadRules.Entries(source, DbfId))
            {
                bool thisTurn = entry[PayloadRules.Value] == game.Turn;
                bool hit = thisTurn && target != null && entry[PayloadRules.Link] == target.Id;
                if (!thisTurn || hit) PayloadRules.Remove(entry);
                playedTheDrawnCard |= hit;
            }
            if (playedTheDrawnCard && source is BoardObject location && location.Zone == controller.BoardZone &&
                !location.ToBeDestroyed && location.Durability > 0)
                LocationRules.Reopen(location);
        }
    }
}
