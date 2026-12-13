using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 治疗石（GDB_125，dbf 111177）：0 费的术士史诗法术，邪能学派，可交易。卡表文本「可交易 恢复你的英雄在本回合中受到的所有伤害。（恢复0点）」
    /// 规则出处（Hearthstone Wiki 的 Healthstone 页，2026-12-13 下载原页读过）：卡面「Restore all damage your hero has taken this turn.」；
    /// 页面的完整标签是「CLASS=9 COLLECTIBLE=1 RARITY=4 CARDTYPE=5 SPELL_SCHOOL=7 TRADEABLE=1 DECK_ACTION_COST=1 TRIGGER_VISUAL=1」
    /// （卡表这一版没带 DECK_ACTION_COST，交易价由 TradeCardTask 的默认值补上，同样是 1 点法力）；补丁记录只有一行
    /// 「Patch 31.0.0.210009 (2024-10-29): Added.」；页面没有备注一节，只有成就「Restore 8 Health with a single Healthstone」
    /// 「Restore 15 Health with a single Healthstone」。
    /// 恢复量是施放那一刻英雄在本回合已受到的伤害（Hero.DamageTakenThisTurn），治疗走引擎共用的 HealingRules.Heal：
    /// 生命值加上恢复量、不超过当前最大生命值（Healing 页 Advanced rules 的明文：「the character's current Health is increased by
    /// the Healing Event's proposed healing, up to but not beyond its current maximum Health」），满血时什么都不做（Healing 页
    /// Notes 的明文：「attempting to restore Health to a character already at their current maximum Health will have no effect and
    /// will not count as healing for game purposes」），治疗的翻倍与转化由共用路径管。
    /// 读法：护甲挡掉的伤害不算「受到的伤害」——Character.TakeDamage 只把穿过护甲、扣到生命值上的那一部分记进计数；页面没有明文，
    /// 按引擎计数器的语义走（成就写的是恢复多少「Health」，护甲吃掉的没有可以恢复的东西）。
    /// 读法：本回合受过伤、又被回上去的血也算「受到的所有伤害」——先受 10 点再回 4 点，打治疗石恢复的仍是 10 点（缺失只剩 6 点，
    /// 回到满血）。页面没有明文；依据是卡面说的是「受到的所有伤害」，不是「失去的生命值」。
    /// 「本回合」是当前这个回合：对手的回合里挨的伤害，到自己的回合不算，打了不恢复。引擎在每个回合结束时把两个英雄的计数
    /// 都清零（Model/Game.cs 的 MainEnd；2026-12-13 以前只清当前玩家的，对手回合里挨的伤会留到自己的下个回合，这一批改掉，
    /// card proof 钉住）。页面上没有明写，依据是卡面的「本回合」。
    /// 卡面括号里的「（恢复0点）」是客户端按计数显示的动态量，不是卡面上的固定数：引擎不实现这个显示。
    /// 可交易是引擎原有的动作（TradeCardTask 认 TRADEABLE 标签），不用写代码。
    /// </summary>
    internal static class Healthstone
    {
        [LeagueCard("GDB_125", 111177, Version = "7a524d63a990")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new FuncNumberTask(p => p.Controller.Hero.DamageTakenThisTurn),
                    new HealNumberTask(EntityType.HERO))
            };
        }
    }
}
