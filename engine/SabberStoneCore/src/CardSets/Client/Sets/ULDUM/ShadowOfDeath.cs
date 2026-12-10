using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.ULDUM
{
    /// <summary>
    /// 死亡之影（ULD_286，盗贼 4 费法术）：「选择一个随从。将三张『暗影』洗入你的牌库，抽到时召唤该随从的副本。」
    /// 衍生 ULD_286t（4 费法术，抽到时施放）的行为挂在 TopdeckTask 槽位（照地雷 GVG_056t）。
    /// 每张暗影实体用 GameTag.TAG_SCRIPT_DATA_NUM_1 带着被选随从的实体号：实体还在就用它当前的卡
    ///（含组合后的攻血），实体没了就从死亡事实的冻结定义里召唤（HistoryFacts.Query.Deaths()，
    /// 照埃尔文野猪的读法）。两边都在 CustomTask 静态方法里，快照按方法身份编码带得走。
    /// 已查明的边界（2026-12-10，待负责人裁决）：抽牌烧牌路径（手牌满）不结算 TopdeckTask
    ///（Draw.cs 的 CompleteDraw 只在卡进了手牌时结算），被烧掉的暗影不施放。
    /// </summary>
    internal static class ShadowOfDeath
    {
        internal const int DbfId = 54016;
        internal const int TokenDbfId = 54017;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(ShuffleShadows) };
        }

        internal static void ConfigureToken(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { TopdeckTask = new CustomTask(SummonTheCopy) };
        }

        // 洗 3 张暗影进自己牌库，每张带上被选随从的实体号。没有目标（不可能有，法术必带目标）就空过。
        private static void ShuffleShadows(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            if (target == null)
            {
                if (stack != null) stack.Playables = Array.Empty<IPlayable>();
                return;
            }
            for (int i = 0; i < 3; i++)
            {
                var shadow = Entity.FromCard(controller, Cards.FromId("ULD_286t"));
                shadow[GameTag.TAG_SCRIPT_DATA_NUM_1] = target.Id;
                Generic.ShuffleIntoDeck(controller, source, shadow);
            }
            if (stack != null) stack.Playables = Array.Empty<IPlayable>();
        }

        // 抽到暗影时（引擎以暗影实体为 source 调进来）：按自己 tag 里的实体号召唤一份副本。
        private static void SummonTheCopy(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            int entityId = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
            Card definition = null;
            if (game.IdEntityDic.TryGetValue(entityId, out var entity) && entity is IPlayable living
                && living.Card != null)
                definition = living.Card;
            else
            {
                var death = game.HistoryFacts.Query.Deaths().FirstOrDefault(f => f.EntityId == entityId);
                if (death != null && death.DefinitionKnown)
                    definition = death.Definition.ReadDefinition();
            }
            if (definition != null && !controller.BoardZone.IsFull
                && Entity.FromCard(controller, definition) is Minion copy)
                Generic.SummonBlock(game, copy, -1, null);
        }
    }
}
