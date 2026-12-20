using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 秘密通道（SCH_305）：「将你的手牌替换成牌库里的 4 张牌。下个回合换回来。」
    /// 卡面说「下个回合」，实测的规则是施放这回合结束时（普通的回合结束触发）就换回来：临时手牌洗回牌库，
    /// 收起来的原手牌放回来；这回合里新到手牌的牌（连击给的幸运币之类）留在手上，排在原手牌左边；
    /// 临时手牌里已经打掉、弃掉的就不回来了。收起来的原手牌不洗进牌库，是离开所有区域搁着（搁置区）。
    /// 牌库里的 4 张是随机取的，不是抽：不吃疲劳，也不算「本回合抽过的牌」（NumCardsDrawnThisTurn 不加）。
    /// 原手牌按手牌顺序收进搁置区，放回来也是这个顺序；放回时手牌满了就照引擎的进手块烧掉（进墓地）。
    /// 临时牌是同一批实体，手里打掉的查不到就自然不回来；牌库不足 4 张就取现有的几张。
    /// 回合结束那些「本回合结束消失」的临时牌，引擎清得比回合结束触发早的话就赶不上换回，这里不追（近似）。
    /// </summary>
    internal static class SecretPassage
    {
        internal const int DbfId = 58794;
        private const int TakeCount = 4;
        private const int StoredKey = 58795;      // 收起的原手牌记在另一个载荷键下，和临时牌分开

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5bceb3f2e49a）。
        [LeagueCard("SCH_305", 58794, Version = "5bceb3f2e49a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(SwapOut) };
        }

        // 打出：整只手牌收进搁置区（逐张把实体号记在自己身上——搁置区里可能有别的原因搁进去的牌，
        // 换回时只找回自己收的这几张），从牌库随机取 4 张放进手牌（同样逐张记下），然后给自己挂一个
        // 本回合结束时的换回触发（照魔典印记的写法：触发器挂在已进墓地的法术上，本体离开战场也不撤）。
        private static void SwapOut(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var spell = (IPlayable)source;
            foreach (var held in controller.HandZone.ToArray())
            {
                controller.SetasideZone.Add(controller.HandZone.Remove(held));
                var stored = PayloadRules.StoreCard(spell, StoredKey, held.Card);
                stored[PayloadRules.Link] = held.Id;
            }

            var deck = controller.DeckZone.ToArray();
            for (int i = deck.Length - 1; i > 0; i--)   // Fisher-Yates：洗过的前 4 张就是取走的顺序
            {
                int j = game.Random.Next(i + 1);
                (deck[i], deck[j]) = (deck[j], deck[i]);
            }
            foreach (var picked in deck.Take(TakeCount))
            {
                controller.DeckZone.Remove(picked);
                Generic.AddHandPhase(controller, picked);
                var entry = PayloadRules.StoreCard(spell, DbfId, picked.Card);
                entry[PayloadRules.Link] = picked.Id;
            }

            new Trigger(TriggerType.TURN_END) {
                RemoveAfterTriggered = true,
                SingleTask = new CustomTask(SwapBack)
            }.Activate(spell, asAncillary: spell.ActivatedTrigger != null);
        }

        // 换回：手里还是自己记下的临时牌（没打掉的）洗回牌库；搁置区里自己收的那几张按收起时的顺序放回手上；
        // 这回合里新到的牌已经在手里，排在原手牌左边。
        private static void SwapBack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var spell = (IPlayable)source;
            foreach (var entry in PayloadRules.Entries(spell, DbfId).ToArray())
            {
                int tempId = entry[PayloadRules.Link];
                PayloadRules.Remove(entry);
                var held = controller.HandZone.FirstOrDefault(c => c.Id == tempId);
                if (held != null)
                {
                    // Zone.Add 不会把实体从上一个区域挪走：不先出手的洗回会让它同时挂在手牌和牌库两个列表里。
                    Generic.RemoveFromZone(controller, held);
                    Generic.ShuffleIntoDeck(controller, spell, held);
                }
            }
            foreach (var entry in PayloadRules.Entries(spell, StoredKey).ToArray())
            {
                int storedId = entry[PayloadRules.Link];
                PayloadRules.Remove(entry);
                var setAside = controller.SetasideZone.FirstOrDefault(c => c.Id == storedId);
                if (setAside != null) Generic.AddHandPhase(controller, controller.SetasideZone.Remove(setAside));
            }
        }
    }
}
