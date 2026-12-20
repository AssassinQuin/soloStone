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
    /// 调酒师鲍勃（BG31_BOB）：「战吼：选择一项酒馆战棋绝技！」四张绝技是固定的法术代币
    /// （BG31_BOBt 到 t4），战吼开出四选一（DiscoverThenContinueTask 的固定选项，写法照 CORE 的西
    /// 亚马特），回答后把选中的那张从搁置区拿起来当法术当场施放（Generic.CastSpell；四张都是 0 费法术）。
    /// 当场施放是假设：卡面只说「选择一项」，四张都是瞬发效果，当场施放和酒馆战棋里的鲍勃动作一致；
    /// 就算按「进手牌再打」来写，结果也一样，只是晚一拍。
    /// 绝技里再开的选择（酒馆刷新的发现）是普通的选择，照样留给玩家答。
    /// </summary>
    internal static class BobTheBartender
    {
        internal const int DbfId = 117723;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 83ce17286751）。
        [LeagueCard("BG31_BOB", 117723, Version = "83ce17286751")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("league/bg31-bob/v1",
                new DiscoverThenContinueTask("BG31_BOBt", "BG31_BOBt2", "BG31_BOBt3", "BG31_BOBt4"),
                new CustomTask(Act)) };
        }

        // 选中的绝技当场施放（它自己的费用没人付，代币是 0 费）。
        private static void Act(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (stack.Playables.SingleOrDefault() is Spell spell)
                Generic.CastSpell.Invoke(controller, game, spell, null, 0);
        }

        private static void Token(Card card)
        {
            card.Implemented = true;
        }

        // 冻结商店（BG31_BOBt）：冻结所有敌方随从（SetGameTagTask 对 FROZEN 走冻结自己的事实和触发）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6cd240b6aaf7）。
        [LeagueCard("BG31_BOBt", 117724, Version = "6cd240b6aaf7")]
        internal static void ConfigureFreeze(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = new SetGameTagTask(GameTag.FROZEN, 1, EntityType.OP_MINIONS) };
        }

        // 招募随从（BG31_BOBt2）：把一个敌方随从的复制放进手里，对手得到三枚幸运币（进对手的手牌，手牌满就烧掉）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8078a2132a4e）。
        [LeagueCard("BG31_BOBt2", 117725, Version = "8078a2132a4e")]
        internal static void ConfigureRecruit(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var board = c.Opponent.BoardZone.Interactable;
                if (board.Length == 0) return;
                var minion = board[g.Random.Next(board.Length)];
                g.OnRandomHappened(true);
                Generic.Copy(c, s, minion, Zone.HAND);
                for (int i = 0; i < 3; i++)
                    Generic.DrawCard(c.Opponent, Cards.FromId("GAME_005"));
            }) };
        }

        // 刷新酒馆（BG31_BOBt3）：发现一张 3 费随从（普通发现，进手牌），回复 3 个法力水晶（当场回，不等发现答完）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0a5edaa2bf53）。
        [LeagueCard("BG31_BOBt3", 117726, Version = "0a5edaa2bf53")]
        internal static void ConfigureRefresh(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DiscoverTask(CardType.MINION, tagValueCriteria: (GameTag.COST, RelaSign.EQ, 3)),
                EffectContext.Task(ctx => ctx.RefreshMana(3))) };
        }

        // 寻找三连（BG31_BOBt4）：抽一张随从牌（牌库里随机挑随从抽），再把它的两个复制放进手里。
        // 牌库里没有随从、或者抽上来时手牌满被烧掉，就什么都不给。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 67f4e6465dd8）。
        [LeagueCard("BG31_BOBt4", 117727, Version = "67f4e6465dd8")]
        internal static void ConfigureTriple(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var drawn = new EffectContext(g, c.Id, s.Id, t?.Id, k).DrawWhere(p => p is Minion);
                if (drawn == null) return;
                Generic.Copy(c, s, drawn, Zone.HAND);
                Generic.Copy(c, s, drawn, Zone.HAND);
            }) };
        }
    }
}
