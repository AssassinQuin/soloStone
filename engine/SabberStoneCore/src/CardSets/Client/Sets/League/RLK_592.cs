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
    /// <summary>
    /// 无敌（RLK_592，dbf 86367）：8 费 5/5 的中立传说随从，亡灵，复生。卡表文本「复生。战吼，亡语：随机使另一个友方亡灵获得+5/+5和嘲讽。」
    /// 规则出处（Hearthstone Wiki 的 Invincible 页，2026-12-14 下载原页读过）：卡面「Reborn Battlecry and Deathrattle: Give another
    /// random friendly Undead +5/+5 and Taunt.」；补丁记录里没有卡面改动；页面没有备注一节。复生、亡灵在定义标签里。
    /// 「另一个」不算自己；战吼时自己已入场，亡语时自己已进墓地，两处都用「友方亡灵、排除来源」的候选。嘲讽走 SET 写法
    /// （ADD 写不到 HasTaunt，PITFALLS）；没有别的友方亡灵就什么都不发生。
    /// </summary>
    internal static partial class Invincible
    {
        internal const int DbfId = 86367;

        [LeagueCard("RLK_592", DbfId, Version = "3596aac4442e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            ISimpleTask Buff() => new CustomTask((game, controller, source, target, stack) => {
                var candidates = controller.BoardZone.Where(m => m != source && m.IsRace(Race.UNDEAD)).ToArray();
                if (candidates.Length == 0) return;
                Minion chosen = candidates[game.Random.Next(candidates.Length)];
                if (candidates.Length > 1) game.OnRandomHappened(true);
                Generic.AddEnchantmentBlock(game, Cards.FromId("RLK_592e"), (IPlayable)source, chosen);
            });
            card.Power = new Power { PowerTask = Buff(), DeathrattleTask = Buff() };
        }
    }
}
