using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 游戏主持奈姆希（TOY_524，dbf 104852）：5 费 3/6 的术士传说随从。卡表文本「战吼：抽一张恶魔牌。亡语：与其交换位置。」
    /// 规则出处（Hearthstone Wiki 的 Game Master Nemsy 页，2026-12-14 下载原页读过）：卡面「Battlecry: Draw a Demon.
    /// Deathrattle: Swap places with it.」；补丁记录里没有卡面改动。
    /// Notes（同页）：「If the drawn demon is replaced into a different card while in hand, such as through Shadow Council,
    /// Nemsy will still be connected to that card, swapping places with the new minion on death.」——连的是那张牌本身
    /// （实体），被换牌后照样和新的换。战吼抽一张恶魔（EffectContext.DrawWhere，牌库里没有恶魔就不抽、不记），
    /// 把抽到的实体号记在本体的私有标签上（NemsyDemon，34819）。
    /// 亡语「交换位置」：那张牌还在手里才换——它从手里下场（原实体离场入场，手里的加成跟着进），落在奈姆希的位置
    /// （DeathrattlePosition）；奈姆希作为一张牌进手牌，插到那张牌原来的位置上。本体活着（恩佐斯的操纵）时换的是
    /// 活着的本体本体离场进手；本体死了奈姆希的牌是按定义新建的（死掉的随从留在墓地）。场满就不换。
    /// </summary>
    internal static class GameMasterNemsy
    {
        internal const int DbfId = 104852;
        // 私有标签：战吼抽到的那张恶魔（实体号）。
        internal const GameTag NemsyDemon = (GameTag)34819;

        [LeagueCard("TOY_524", DbfId, Version = "a518d13ffed1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    IPlayable drawn = context.DrawWhere(p => p.Card.IsRace(Race.DEMON));
                    if (drawn != null) source[NemsyDemon] = drawn.Id;
                }),
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    int demonId = source[NemsyDemon];
                    if (demonId == 0 || !game.IdEntityDic.TryGetValue(demonId, out IPlayable demonCard)) return;
                    if (demonCard.Zone != controller.HandZone) return;
                    if (controller.BoardZone.IsFull) return;
                    int handPosition = demonCard.ZonePosition;
                    Generic.RemoveFromZone(controller, demonCard);
                    Generic.SummonBlock(game, (Minion)demonCard, EffectContext.DeathrattlePosition(controller, source), source);
                    // 奈姆希回到那张牌原来的手牌位置：活着时是本体离场进手，死了按定义新建（墓地里的留在墓地）。
                    IPlayable nemsy = source is Minion alive && alive.Zone == controller.BoardZone
                        ? alive
                        : Entity.FromCard(controller, Cards.FromId("TOY_524"));
                    controller.HandZone.Add(nemsy, handPosition);
                    source[NemsyDemon] = 0;
                })
            };
        }
    }
}
