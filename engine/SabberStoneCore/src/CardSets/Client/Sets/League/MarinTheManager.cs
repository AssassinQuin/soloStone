using System;
using System.Collections.Generic;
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
    /// 经理马林（VAC_702）：「战吼：选择一张神奇宝藏。将其余 3 张洗入你的牌库。」四张宝藏是固定的
    /// 代币（VAC_702t 到 t4），战吼开出四选一（DiscoverThenContinueTask 的固定选项，写法照 CORE 的
    /// 黑暗贩子 DarkPeddler）：选中的进手牌（原实体，_CREATOR 记的是马林），其余三张洗进自己的牌库。
    /// 选中的进手牌是假设：卡面只说「选择一张」，卡赞库斯药水、黑暗贩子都是这个走向，马林的实战录像
    /// 也是宝藏先进手牌。
    /// </summary>
    internal static class MarinTheManager
    {
        internal const int DbfId = 106682;
        private static readonly string[] Treasures = { "VAC_702t", "VAC_702t2", "VAC_702t3", "VAC_702t4" };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b997999ba4dc）。
        [LeagueCard("VAC_702", 106682, Version = "b997999ba4dc")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("league/vac-702/v1",
                new DiscoverThenContinueTask("VAC_702t", "VAC_702t2", "VAC_702t3", "VAC_702t4"),
                new CustomTask(Deliver)) };
        }

        // 其余三张洗入牌库（随机位置，Generic.ShuffleIntoDeck），选中的进手牌（手牌满就烧掉）。
        // 选中的先从旁区拿出来再进手牌：引擎的 AddHand 不会自己把它从原来的区域摘掉，别的卡也都先走 Generic.RemoveFromZone。
        // 2026-12-13 的冒烟局：战吼触发两次时，第一次选中的那张进了手牌却还留在旁区的列表里，第二次交付去拿「其余的」就撞上它。
        private static void Deliver(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack.Playables.SingleOrDefault();
            if (chosen == null) return;
            Generic.RemoveFromZone(controller, chosen);
            var others = controller.SetasideZone
                .Where(p => p[GameTag.CREATOR] == source.Id && Treasures.Contains(p.Card.Id) && p.Id != chosen.Id).ToArray();
            foreach (var treasure in others)
                Generic.ShuffleIntoDeck(controller, source, controller.SetasideZone.Remove(treasure));
            Generic.AddHandPhase(controller, chosen);
        }

        private static void Token(Card card)
        {
            card.Implemented = true;
        }

        // 扎罗格的王冠（VAC_702t）：发现一张传说随从，召唤它的两个复制。上游的寻宝宝藏 LOOT_998j 是同一张
        // 效果（发现本身按 SUMMON 结算召唤第一只，回答后的复制任务召唤第二只），照抄它的脚本；
        // 场上至少要有一个空位（REQ_NUM_MINION_SLOTS）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8813b83004a4）。
        [LeagueCard("VAC_702t", 114400, Version = "8813b83004a4")]
        internal static void ConfigureCrown(Card card)
        {
            Token(card);
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_NUM_MINION_SLOTS] = 1 });
            card.Power = new Power { PowerTask = new DiscoverTask(DiscoverType.LEGENDARY_MINIONS,
                new CopyTask(EntityType.TARGET, Zone.PLAY)) };
        }

        // 托林的酒杯（VAC_702t2）：抽一张牌，用它的复制填满手牌。上游的 LOOT_998h 是同一张效果，照抄。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1e5c49861d08）。
        [LeagueCard("VAC_702t2", 114402, Version = "1e5c49861d08")]
        internal static void ConfigureGoblet(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DrawTask(true),
                new FuncPlayablesTask(list => {
                    if (list.Count == 0) return null;
                    IPlayable drawn = list[0];
                    Controller c = drawn.Controller;
                    for (int i = 0; i < c.HandZone.FreeSpace; i++)
                    {
                        IPlayable copy = Entity.FromCard(c, drawn.Card);
                        copy[GameTag.DISPLAYED_CREATOR] = drawn.Id;
                        c.HandZone.Add(copy);
                    }
                    return null;
                })) };
        }

        // 奇迹之杖（VAC_702t3）：抽三张牌，把它们（抽进手里的那些）的费用设为 1。抽到烧掉的不设。
        // 事实文本是「Set their Cost to (1)」：2024 年起从「降为 0」改的，按卡表现行文本写。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c6a4e7d50a05）。
        [LeagueCard("VAC_702t3", 114403, Version = "c6a4e7d50a05")]
        internal static void ConfigureWand(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DrawTask(true, 3),
                new FuncPlayablesTask(list => {
                    foreach (IPlayable drawn in list)
                        if (drawn.Zone == drawn.Controller.HandZone)
                            Effects.SetCost(1).ApplyTo(drawn);
                    return null;
                })) };
        }

        // 黄金狗头人（VAC_702t4）：3/6 嘲讽随从，战吼把手牌全部换成传说随从，它们少 1 费。
        // 换成的传说随从来自联赛的随机池（ChangeEntityTask 按类型和稀有度挑）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 df67bf04cbd3）。
        [LeagueCard("VAC_702t4", 114404, Version = "df67bf04cbd3")]
        internal static void ConfigureKobold(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                new ChangeEntityTask(EntityType.HAND, CardType.MINION, CardClass.INVALID, Rarity.LEGENDARY)
                    .Process(g, c, s, t, k);
                foreach (IPlayable p in c.HandZone.ToArray())
                    Effects.ReduceCost(1).ApplyTo(p);
            }) };
        }
    }
}
