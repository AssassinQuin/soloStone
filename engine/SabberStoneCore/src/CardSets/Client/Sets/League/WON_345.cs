using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 瓦斯坦恩·鹿盔（WON_345，dbf 105693）：6 费 3/6 的中立传说随从。卡表文本「亡语：从你的牌库中召唤一个嘲讽随从。」
    /// 规则出处（Hearthstone Wiki 的 Valstann Staghelm 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Summon a Taunt minion
    /// from your deck.」；补丁记录里没有卡面改动；页面没有备注一节。
    /// 从自己的牌库里随机招募一只带嘲讽的随从（原实体经 RemoveFromZone + SummonBlock 入场，羁押装置招募恶魔的同一条路），
    /// 落在它死掉的位置；牌库里没有带嘲讽的随从就什么都不发生；场满不召唤。
    /// </summary>
    internal static class ValstannStaghelm
    {
        internal const int DbfId = 105693;

        [LeagueCard("WON_345", DbfId, Version = "a075b10cb2f5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (controller.BoardZone.IsFull) return;
                    var pool = controller.DeckZone.GetAll().OfType<Minion>().Where(m => m.HasTaunt).ToArray();
                    if (pool.Length == 0) return;
                    var recruited = pool[pool.Length == 1 ? 0 : game.Random.Next(pool.Length)];
                    if (pool.Length > 1) game.OnRandomHappened(true);
                    int position = EffectContext.DeathrattlePosition(controller, source);
                    controller.DeckZone.Remove(recruited);
                    Generic.SummonBlock(game, recruited, position, source);
                })
            };
        }
    }
}
