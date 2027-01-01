using System;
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
    /// 罪孽交响曲（ETC_085，dbf 91001）：「发现并演奏一段乐章。将其他六段乐章洗入你的牌库。」
    /// 七段乐章是固定的七张衍生（ETC_085t..t8，卡表里没有 t5）：发现走挂起选择（对局外用
    /// Game.GetPendingDecisions / TryAnswer 回答；被别的效果间接施放时引擎自己随机选完），
    /// 选中的一段立刻施放（不在手里停留，费用不用付），其余六段各洗一张新实体进牌库。
    /// </summary>
    internal static partial class SymphonyOfSins
    {
        internal const int DbfId = 91001;

        /// <summary>方向选择的挂起配方键，模块名带版本。</summary>
        private const string RecipeKey = "league/etc-085-symphony/v1";

        /// <summary>七段乐章，按发现给的顺序。</summary>
        private static readonly string[] Movements = {
            "ETC_085t", "ETC_085t2", "ETC_085t3", "ETC_085t4", "ETC_085t6", "ETC_085t7", "ETC_085t8" };

        private static Card[] Offers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            using var scope = game.Facts.ChoiceOffers();
            Generic.CreateChoiceCards(controller, source, null, ChoiceType.GENERAL, ChoiceAction.STACK,
                Movements.Select(Cards.FromId).ToArray(), null);
            return Array.Empty<Card>();
        }

        // 选中的一段立刻施放；其余六段洗进牌库（新实体， DISPLAYED_CREATOR 指向本牌）。
        private static readonly ISimpleTask PlayChosen = new CustomTask((g, c, s, t, k) =>
        {
            var chosen = k.Playables.LastOrDefault();
            if (chosen == null) return;
            foreach (string id in Movements.Where(id => id != chosen.Card.Id))
                c.DeckZone.AddGenerated(Cards.FromId(id), s, shuffle: true);
            new EffectContext(g, c.Id, s.Id, stack: k).CastSpell(chosen.Id, HistoryCastKind.Effect);
        });
    }

    /// <summary> Movement of Envy（ETC_085t）：移除对手牌库顶的 6 张牌（剩几张毁几张）。</summary>
    internal static partial class MovementOfEnvy
    {
        internal const int DbfId = 91963;
    }

    /// <summary>
    /// Movement of Pride（ETC_085t2）：「抽你法力值消耗最高的随从牌。使其法力值消耗减少（6）点。」
    /// 并列最高时随机抽一张；抽上来后把罪孽交响（ETC_085e，减费附魔）挂到那张手上牌上。
    /// </summary>
    internal static partial class MovementOfPride
    {
        internal const int DbfId = 91964;
    }

    /// <summary> Movement of Wrath（ETC_085t3）：对所有角色造成 $6 点伤害（吃法强）。</summary>
    internal static partial class MovementOfWrath
    {
        internal const int DbfId = 91965;
    }

    /// <summary>
    /// Movement of Gluttony（ETC_085t4）：「使你手牌、牌库和战场中的一个随机随从获得 +6/+6。」
    /// 三个区里可出现的随从一起挑（战场只数可互动的随从）；是手牌/牌库里的牌也照样挂附魔，
    /// 进场时攻血随附魔一起生效。
    /// </summary>
    internal static partial class MovementOfGluttony
    {
        internal const int DbfId = 94743;
    }

    /// <summary> Movement of Desire（ETC_085t6）：吸血（卡表标签）。对敌方英雄造成 $6 点伤害（吃法强）。</summary>
    internal static partial class MovementOfDesire
    {
        internal const int DbfId = 92042;
    }

    /// <summary> Movement of Greed（ETC_085t7）：抽六张牌（手牌满了就烧掉）。</summary>
    internal static partial class MovementOfGreed
    {
        internal const int DbfId = 94744;
    }

    /// <summary> Movement of Sloth（ETC_085t8）：召唤一只 6/6 恶魔，具有嘲讽和复生（ETC_t8t，卡表标签）。</summary>
    internal static partial class MovementOfSloth
    {
        internal const int DbfId = 94745;
    }

    /// <summary> Sinphonic（ETC_085e）：法力值消耗减少（6）点（Movement of Pride 的减费附魔）。</summary>
    internal static partial class SinphonicEnchant
    {
        internal const int DbfId = 91002;
    }

    /// <summary> Endless Appetite（ETC_085e2）：+6/+6（Movement of Gluttony 的增益附魔）。</summary>
    internal static partial class EndlessAppetiteEnchant
    {
        internal const int DbfId = 94382;
    }

    /// <summary> Bored Doomlord（ETC_t8t）：6/6 恶魔，嘲讽、复生（卡表标签），没有行为。</summary>
    internal static partial class BoredDoomlord
    {
        internal const int DbfId = 94746;
    }
}
