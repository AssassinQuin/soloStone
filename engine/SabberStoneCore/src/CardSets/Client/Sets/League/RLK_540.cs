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
    /// 流形泥浆怪（RLK_540，dbf 84357）：5 费 5/3 的术士史诗随从（无种族）。卡表文本「战吼：随机弃掉一张亡灵牌。亡语：召唤被弃掉的亡灵的一个复制。」
    /// 规则出处（Hearthstone Wiki 的 Amorphous Slime 页，2026-12-14 下载原页读过）：卡面「Battlecry: Discard a random Undead.
    /// Deathrattle: Summon a copy of it.」；补丁记录里没有卡面改动；页面没有备注一节。
    /// 战吼从手里随机弃一张亡灵（Generic.DiscardBlock，引擎的弃牌路径，弃牌触发照常发），把弃掉的实体号记在本体的
    /// 私有标签上（MorphingDiscard，34818），再挂上「变形中」（RLK_540e，官方的记号附魔）；手里没有亡灵就不弃、
    /// 亡语也不召唤。亡语：按记号找到那张牌，按它当前的卡牌定义召唤一个复制（新实体、落在它死掉的位置）；
    /// 那张牌后来被复活、被打出过也照常复制（复制的是牌，不是实体——页面上没有备注，这是最直接的读法）。
    /// </summary>
    internal static class AmorphousSlime
    {
        internal const int DbfId = 84357;
        // 私有标签：被弃掉的亡灵（实体号）。
        internal const GameTag MorphingDiscard = (GameTag)34818;

        [LeagueCard("RLK_540", DbfId, Version = "e209814578d3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    var candidates = controller.HandZone.Where(p => p.Card.IsRace(Race.UNDEAD)).ToArray();
                    if (candidates.Length == 0) return;
                    IPlayable picked = candidates[game.Random.Next(candidates.Length)];
                    if (candidates.Length > 1) game.OnRandomHappened(true);
                    Generic.DiscardBlock.Invoke(controller, picked);
                    source[MorphingDiscard] = picked.Id;
                    Generic.AddEnchantmentBlock(game, Cards.FromId("RLK_540e"), (IPlayable)source, (IPlayable)source);
                }),
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    int discardId = source[MorphingDiscard];
                    if (discardId == 0 || !game.IdEntityDic.TryGetValue(discardId, out IPlayable discarded)) return;
                    new EffectContext(game, controller.Id, source.Id, target?.Id, stack)
                        .Summon(discarded.Card, EffectContext.DeathrattlePosition(controller, source));
                })
            };
        }

        // 变形中（RLK_540e，dbf 97829）：「Discarded {0}.」只是个记号，没有数值。
        [LeagueCard("RLK_540e", 97829, Version = "f55935414d98")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power();
        }
    }
}
