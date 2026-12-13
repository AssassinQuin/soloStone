using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 九蛙魔杖（WW_010t）：5 费 2/9 的武器。「在你的英雄攻击后，召唤一只 1/1 并具有嘲讽的蛙。
    /// （每只蛙都比上一只大！）」蛙按 1/1、2/2、3/3 …… 越来越大：召唤了几只记在武器自己的私有
    /// 标签上（32324），每只蛙的攻血就是「上一只 + 1」。蛙是衍生物 WW_010hexfrog（嘲讽来自卡表）。
    /// </summary>
    internal static class StaffOfTheNineFrogs
    {
        internal const int DbfId = 103489;
        internal const string Id = "WW_010t";
        internal const string FrogId = "WW_010hexfrog";
        internal const int FrogDbfId = 109363;

        /// <summary>这只杖已经召唤过几只蛙（武器自己的私有计数标签）。</summary>
        private const GameTag FrogsSummoned = (GameTag)32324;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask(SummonFrog)
                }
            };
        }

        // 英雄攻击后召唤下一只蛙：计数 +1，蛙的攻血设成这个数（照 NzothDreamsEnd 的 SummonBlock 用法）。
        private static void SummonFrog(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            int count = source[FrogsSummoned] + 1;
            source[FrogsSummoned] = count;
            var frog = Entity.FromCard(controller, Cards.FromId(FrogId));
            new Enchant(Effects.SetAttack(count), Effects.SetMaxHealth(count)).ActivateTo(frog);
            Generic.SummonBlock(game, (Minion)frog, -1, (IPlayable)source);
        }
    }

    /// <summary>
    /// 青蛙（WW_010hexfrog，九蛙魔杖召出的蛙）：白板衍生物，嘲讽来自卡表，攻血由魔杖按只数给定。
    /// </summary>
    internal static class NineFrogsFrog
    {
        internal const int DbfId = 109363;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
