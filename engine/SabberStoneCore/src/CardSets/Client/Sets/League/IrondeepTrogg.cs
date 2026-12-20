using SabberStoneCore.Conditions;
using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 深铁穴居人（AV_137）：「在你的对手施放一个法术后，召唤另一个深铁穴居人。」
    /// 触发照前沿哨所的写法（事件源 ENEMY 只认对手施放的法术）；召唤的是同号卡的实例，
    /// 场上的每个穴居人都带着自己的这份触发。场满就不再召唤：SummonTask 场满会返回 STOP，
    /// 触发任务停在队列头上会把整条队列堵死（死亡结算就再也不跑了），所以先用条件挡住。
    /// </summary>
    internal static class IrondeepTrogg
    {
        internal const int DbfId = 70241;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 25f002397eed）。
        [LeagueCard("AV_137", 70241, Version = "25f002397eed")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.CAST_SPELL) {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = ComplexTask.Conditional(
                        new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                        new SummonTask("AV_137"))
                }
            };
        }
    }
}
