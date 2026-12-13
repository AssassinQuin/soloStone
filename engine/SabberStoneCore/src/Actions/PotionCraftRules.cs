using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 「制造一张法力值消耗为（1）的自定义药水牌」的规则（2026-12-13）。混调师今天只用它，规则来自它和卡扎库斯的页面：
    /// <list type="bullet">
    /// <item>规则出处（Hearthstone Wiki 的 Mixologist 页，Notes，原页 2026-12-13 下载读过）：「Mixologist works exactly like
    /// Kazakus, but instead of picking between a 1, 5, and 10-Cost spell, you always craft a 1-Cost spell. The spell
    /// choices are same as Kazakus. Two effects are picked to combine into one spell. Though instead of generating
    /// Kazakus Potion, Mixologist generates Mixologist's Special, which is functionally identical.」——制造就是卡扎库斯的
    /// 选药水，永远走 1 费那一路，生成的牌换成调用方给的药水定义（混调师的大师特调）。</item>
    /// <item>选成分的形状（Hearthstone Wiki 的 Kazakus 页，Notes）：「The player is then presented with 3 of 9 or 10 possible
    /// spell effects, and must choose one.」「Finally, the player is presented with 3 of the remaining 8 or 9 possible
    /// spell effects, and must choose one. The effect picked first is removed from the pool of options. The effects
    /// presented first that were not chosen may be presented again.」——每步三个选项；第二步的池里没有第一步选中的成分，
    /// 第一步没被选中的可以再出现（1 费一路的池是 9 张成分，引擎自己的 Potion/1 池，上游卡扎库斯的选成分也抽它）。</item>
    /// <item>两个效果的先后（Kazakus 页 Notes）：「Like all spells with multiple effects, both effects of Kazakus Potions
    /// take place in the same phase of the casting sequence, and will therefore play out before deaths are checked for
    /// or death-related triggers are activated.」「Choosing Netherbloom or Ichor of Undeath will summon their respective
    /// minions in the more beneficial order: before Goldthorn and after Felbloom and Mystic Wool have taken effect.」——
    /// 两个效果串在同一段施法序列里，中间不结算死亡；先后按成分的 TAG_SCRIPT_DATA_NUM_1 从小到大（邪能花→召唤两个→
    /// 金棘草），药水文本也按这个顺序拼。拼定义走 <see cref="GeneratedDefinitionRules.Potion"/>（卡巴尔药水同一条路）。</item>
    /// <item>读法（两个页面都没有写满手的情况）：满手时制造出的药水像任何进满手的牌一样烧掉（Generic.AddHandPhase）。</item>
    /// </list>
    /// </summary>
    internal static class PotionCraftRules
    {
        // 卡扎库斯的 1 费成分池（LegacyGenerationV1 的 Potion/1）：两次选成分都从这里抽，每步三张。
        internal static IReadOnlyList<Card> Ingredients => LegacyGenerationV1.Get("Potion/1");

        /// <summary>战吼的配方：两次选成分，第二次没有第一次选中的，然后拼出药水（potionId 是调用方卡的衍生牌）。</summary>
        internal static ISimpleTask Craft(string potionId) => new DecisionBattlecryTask("league/potion-craft/" + potionId,
            new DiscoverThenContinueTask((g, c, s, stack) => Offers(g, null)),
            new CustomTask((g, c, s, t, stack) => stack.Number1 = stack.Playables.Last().Card.AssetId),
            new DiscoverThenContinueTask((g, c, s, stack) => Offers(g, FirstPick(stack))),
            new CustomTask((g, c, s, t, stack) => Generate(g, c, s, potionId, stack)));

        // 每步三张，互不相同；excluded 是第一步选中的那瓶成分，只有第二步排除它（选过的没选中的可以再出现）。
        private static Card[] Offers(Game g, Card excluded)
        {
            List<Card> candidates = Ingredients.Where(card => excluded == null || card.AssetId != excluded.AssetId).ToList();
            var offers = new Card[3];
            for (int i = 0; i < offers.Length; i++)
            {
                int pick = g.Random.Next(candidates.Count);
                offers[i] = candidates[pick];
                candidates.RemoveAt(pick);
            }
            return offers;
        }

        private static Card FirstPick(TaskStack stack) => Cards.FromAssetId(stack.Number1);

        private static void Generate(Game g, Controller c, IEntity s, string potionId, TaskStack stack)
        {
            Card first = FirstPick(stack);
            Card second = stack.Playables.Last().Card;
            // 效果和文本按卡扎库斯药水的顺序：成分的排序标记从小到大（邪能花→召唤→金棘草）。
            if (first[GameTag.TAG_SCRIPT_DATA_NUM_1] > second[GameTag.TAG_SCRIPT_DATA_NUM_1])
                (first, second) = (second, first);
            Card potion = GeneratedDefinitionRules.Potion(first, second, potionId);
            var crafted = Entity.FromCard(c, potion, new EntityData
            {
                [GameTag.ZONE] = (int)Zone.HAND,
                [GameTag.CREATOR] = s.Id,
                [GameTag.DISPLAYED_CREATOR] = s.Id
            });
            Generic.AddHandPhase(c, crafted);
        }
    }
}
