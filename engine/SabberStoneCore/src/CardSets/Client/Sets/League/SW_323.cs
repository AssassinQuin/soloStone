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
    /// 鼠王（SW_323，dbf 64970）：5 费 5/5 猎人传说随从。卡表文本「突袭，亡语：进入休眠状态。在5个友方随从死亡后复活。」
    /// 规则出处（Hearthstone Wiki 的 The Rat King 页，2026-12-25 读过原页 wikitext）：页面无 Rulings 裁定；
    /// 页面 hidden 标签「Triggered effect - after a friendly minion dies」确认计数是休眠期间挂着的触发。
    /// 读法（对初版 brief「经 CheckConditions 唤醒」的一处偏离）：卡面是死时才进休眠，不是上手就休眠，
    /// 所以卡上不挂 card.Dormant——挂了的话 DormantRules.Initialize 会在每次进场（BoardZone）把它直接睡掉。
    /// 休眠由亡语手动 DormantRules.Make(null,"SW_323e")（外部条件式），SW_323e 挂 DEATH/FRIENDLY 计数触发
    /// （Make 建的 helper 附魔持有它），数满 5 直接 DormantRules.Awaken——不走 CheckConditions（那个只读卡面
    /// Dormant 定义上的唤醒条件，本卡没有）。计数只数进休眠之后的友方死亡：触发在 Make 时才激活，鼠王自己
    /// 那次死亡不算。复活本体走引擎复活原语 ComplexTask.SummonRecordedDeath（帮派头领普德 WW_421 同一条路）：
    /// 死亡事实先于亡语结算（Game.GraveYard 先 Facts.Died 再 ActivateTask），按 source.Id 能找到自己这次死亡；
    /// 本体此刻还没进墓地（入墓在亡语之后），所以按死亡记录的定义新建（基值 5/5，死时身上的临时增益不保留）。
    /// 战场满格不复活（自己死了总空一格，只防别的结算先把格子填上）。计数存本体私有的 (GameTag)34830
    /// （≥1000 不进 power history；块与现有私用块不交叠）。
    /// </summary>
    internal static class TheRatKing
    {
        /// <summary>休眠计数：进休眠后死掉的友方随从数，数到 SlumberDeathsNeeded 唤醒。</summary>
        internal const GameTag SlumberDeaths = (GameTag)34830;
        internal const int SlumberDeathsNeeded = 5;

        [LeagueCard("SW_323", 64970, Version = "d1257cfb9b1a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡面是死时才进休眠：不设 card.Dormant，否则进场即睡（读法见类头）。
            card.Power = new Power { DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                var death = game.HistoryFacts.Query.FriendlyDeaths(controller.Id)
                    .LastOrDefault(d => d.EntityId == source.Id);
                if (death == null || controller.BoardZone.IsFull) return;
                Minion body = ComplexTask.SummonRecordedDeath(controller, source, death);
                DormantRules.Make(body, null, "SW_323e", source);
            }) };
        }

        [LeagueCard("SW_323e", 64982, Version = "5acc2f25fe1b")]
        internal static void ConfigureSlumber(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.DEATH) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    // 触发挂在 Make 建的 helper 附魔上：parent 是睡着的那只本体，计数随它走。
                    if (!(source is Enchantment helper) || !(helper.Target is Minion parent)
                        || parent.IsSilenced || !parent.IsDormant || parent.Controller != controller
                        || parent.Zone != controller.BoardZone || !controller.BoardZone.Slots.Contains(parent)
                        || parent.AppliedEnchantments?.Contains(helper) != true) return;
                    parent[SlumberDeaths] = parent[SlumberDeaths] + 1;
                    if (parent[SlumberDeaths] >= SlumberDeathsNeeded) DormantRules.Awaken(parent);
                })
            } };
        }
    }
}
