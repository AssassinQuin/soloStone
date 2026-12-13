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
    /// 剑圣奥卡尼（TSC_032，dbf 72007）：4 费 2/6 的中立传说随从。卡表文本「战吼：秘密选择一项，当本随从存活时，反制你对手
    /// 使用的下一张随从牌或法术牌。」
    /// 规则出处（Hearthstone Wiki 的 Blademaster Okani 页，2026-12-13 下载原页读过；这张卡没有蓝贴）：卡面「Battlecry:
    /// Secretly choose to Counter the next minion or spell your opponent plays while this is alive.」；
    /// 页面备注「If this Battlecry is triggered twice, only the other option not chosen will be available.」
    /// 「If there are two Blademasters Okanis on the battlefield with the same Counter, their effects work independently of
    /// each other. For example, if the player chose Minion Counter for both Blademaster Okanis, only the first one will go
    /// off when his condition is triggered, and the effect of second Blademaster Okani will not be triggered.」
    /// 反制是什么、被反制的牌怎么走，在 Actions/CounterRules（Counter 页的规则）。
    /// 「秘密」：选择只开给它的主人，对手那边没有选择挂着（引擎里发现的选择本来就只开给选的人）。
    /// 「当本随从存活时」：反制记在这张牌身上，它离场就没有了；沉默它不另作处理（三个页面都没有写，记在追踪表第 9 节）。
    /// 战吼触发两次，两次各挂一种，这张随从同时反制一张随从牌和一张法术牌（页面只说了第二次只给另一个选项；两种都留着是读法）。
    /// </summary>
    internal static class BlademasterOkani
    {
        /// <summary>反制随从（TSC_032t）和反制法术（TSC_032t2）：两张 0 费法术代币，只在这个选择里出现。</summary>
        internal const string MinionCounter = "TSC_032t", SpellCounter = "TSC_032t2";

        [LeagueCard("TSC_032", 72007, Version = "b1b198f797bd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("league/tsc-032/v1",
                new DiscoverThenContinueTask(Offers),
                new CustomTask(Choose)) };
        }

        // 两个选项：反制随从、反制法术。战吼触发两次的时候，第二次只给没选的那个（页面备注）。
        private static Card[] Offers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            var okani = (IPlayable)source;
            if (CounterRules.Holds(okani, CardType.MINION)) return new[] { Cards.FromId(SpellCounter) };
            if (CounterRules.Holds(okani, CardType.SPELL)) return new[] { Cards.FromId(MinionCounter) };
            return new[] { Cards.FromId(MinionCounter), Cards.FromId(SpellCounter) };
        }

        // 选中哪一个，这张随从就反制哪一种牌。代币只是选项，不被打出：挂上反制的是战吼自己。
        private static void Choose(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack.Playables?.LastOrDefault();
            if (chosen == null) return;
            CounterRules.Arm((IPlayable)source, chosen.Card.AssetId == Cards.FromId(SpellCounter).AssetId
                ? CardType.SPELL : CardType.MINION);
        }

        // 反制随从（TSC_032t，dbf 72001）：卡表文本「反制你的对手使用的下一张随从牌。」（「Counter the next minion your
        // opponent plays.」），0 费法术。它只是选择里的一个选项，不被打出。
        [LeagueCard("TSC_032t", 72001, Version = "97cdd43d9c68")]
        internal static void ConfigureMinionCounter(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        // 反制法术（TSC_032t2，dbf 72003）：卡表文本「反制你的对手使用的下一张法术牌。」（「Counter the next spell your
        // opponent plays.」），0 费法术。同上，只是选择里的一个选项。
        [LeagueCard("TSC_032t2", 72003, Version = "786c67cd8821")]
        internal static void ConfigureSpellCounter(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
