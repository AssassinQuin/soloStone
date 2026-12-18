using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 梦想策划师杰弗里斯（WORK_027，dbf 110796）：3 费 3/2 的中立传说随从，元素，卡表文本「战吼：选择一条旅行路线，
    /// 从中获取两张可能会表现完美的卡牌。」
    /// 规则出处（Hearthstone Wiki 的 Dreamplanner Zephrys 页，2026-12-18 下载原页读过）：卡面「Battlecry: Choose a Travel
    /// Tour to get two potentially perfect cards from it.」；三条旅行路线是固定的 0 费法术代币（简便之行 WORK_027t1、
    /// 奢华之行 WORK_027t2、紧凑之行 WORK_027t3），选中的那条「Get 2 random cards」，两张各从它的固定池里随机取、
    /// 进手牌（同牌可以重复，2024-09-13 的修复保证两张都给；手牌满时烧掉，Generic.AddHandPhase 的统一出口）。
    /// 「可能会表现完美」不是了不起的杰弗里斯（ULD_003）那套评分机器：这个杰弗里斯「不聪明」（页面引 RidiculousHat），
    /// 不读任何局面，池就是卡页三条路线各列的固定名单（传统 Legacy 配对卡牌，照名字从卡表取的 ID，见下面三个数组）。
    /// 2026-12-15 在 tokens.txt 里记过一条「WORK_027 阻塞，池的卡引擎没有实现，不登记」：本单元按负责人指令登记；
    /// 池里两条卡当时不在联赛定义里（暗言术：毁 EX1_197 已有行、娜塔莉·塞林 EX1_198 本单元补的行），都没有行为，
    /// 生成出来按白板走，由各自的单元补。
    /// 战吼照调酒师鲍勃（BG31_BOB）的写法：DecisionBattlecryTask 开三选一（DiscoverThenContinueTask 的固定选项），
    /// 答后把选中的路线当场施放（0 费法术，Generic.CastSpell，没人付它的费用）。
    /// </summary>
    internal static class DreamplannerZephrys
    {
        internal const int DbfId = 110796;

        [LeagueCard("WORK_027", DbfId, Version = "a15219a1d406")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("league/WORK_027/v1",
                new DiscoverThenContinueTask("WORK_027t1", "WORK_027t2", "WORK_027t3"),
                new CustomTask(CastTour)) };
        }

        // 选中的路线当场施放（它自己的费用没人付，代币是 0 费法术）。
        private static void CastTour(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (stack.Playables.SingleOrDefault() is Spell tour)
                Generic.CastSpell.Invoke(controller, game, tour, null, 0);
        }

        private static void ConfigureTour(Card card, string[] pool)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                for (int i = 0; i < 2; i++)
                {
                    string pick = pool[g.Random.Next(pool.Length)];
                    g.OnRandomHappened(true);
                    Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromId(pick)));
                }
            }) };
        }

        // 简便之行（WORK_027t1，dbf 110820）：「Get 2 random cards that can potentially impact the enemy's battlefield.」
        // 池是卡页 Modest Tour 一列的 21 张传统配对卡牌；暗言术：毁 EX1_197 有联赛定义行、没有行为（生成出来按白板走）。
        [LeagueCard("WORK_027t1", 110820, Version = "f1118451e5b8")]
        internal static void ConfigureModestTour(Card card) => ConfigureTour(card, ModestTour);

        private static readonly string[] ModestTour =
        {
            "EX1_066", "EX1_619", "EX1_622", "CS2_093", "CS2_026", "EX1_246", "CS1_112", "EX1_259", "EX1_334",
            "CS2_012", "EX1_626", "CS2_022", "EX1_197", "EX1_303", "EX1_309", "EX1_407", "NEW1_007", "CS2_028",
            "NEW1_004", "CS2_032", "EX1_312"
        };

        // 奢华之行（WORK_027t2，dbf 110821）：「Get 2 random cards that can potentially spend a lot of Mana.」
        // 池是卡页 Extravagant Tour 一列的 19 张；娜塔莉·塞林 EX1_198 有联赛定义行、没有行为（生成出来按白板走）。
        [LeagueCard("WORK_027t2", 110821, Version = "5135f28b857e")]
        internal static void ConfigureExtravagantTour(Card card) => ConfigureTour(card, ExtravagantTour);

        private static readonly string[] ExtravagantTour =
        {
            "EX1_144", "EX1_295", "EX1_250", "EX1_164", "CS2_077", "EX1_110", "EX1_354", "EX1_016", "NEW1_008",
            "EX1_559", "EX1_411", "EX1_198", "EX1_573", "EX1_323", "EX1_298", "EX1_383", "CS1_113", "EX1_572",
            "EX1_105"
        };

        // 紧凑之行（WORK_027t3，dbf 110822）：「Get 2 random cards that can potentially deal damage to the enemy hero.」
        // 池是卡页 Hectic Tour 一列的 19 张。
        [LeagueCard("WORK_027t3", 110822, Version = "5790eaaf86d1")]
        internal static void ConfigureHecticTour(Card card) => ConfigureTour(card, HecticTour);

        private static readonly string[] HecticTour =
        {
            "EX1_238", "EX1_308", "EX1_124", "CS2_024", "DS1_233", "CS2_045", "CS2_039", "EX1_241", "CS2_011",
            "CS2_029", "EX1_408", "CS2_046", "EX1_567", "EX1_116", "EX1_384", "NEW1_010", "EX1_414", "EX1_543",
            "EX1_279"
        };
    }
}
