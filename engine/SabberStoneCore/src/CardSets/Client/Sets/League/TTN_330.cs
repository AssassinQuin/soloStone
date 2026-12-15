using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 科隆加恩（TTN_330，dbf 100929）：8 费 6/10 的中立传说随从。卡表文本「突袭。每当本随从攻击随从时，将被攻击的随从放入你的手牌。
    /// 亡语：将还在你手牌的这些随从牌移至对手的手牌。」
    /// 规则出处（Hearthstone Wiki 的 Kologarn 页，2026-12-14 下载原页读过）：卡面「Rush. Whenever this attacks a minion, put it in
    /// your hand. Deathrattle: Move any in your hand to your opponent's.」；补丁记录里没有卡面改动。
    /// Notes：「If a minion stolen by Kologarn is played, then returned to your hand by a card such as Youthful Brewmaster or
    /// Ancient Brewmaster, Kologarn will remember that they are stolen, and return them to the opponent when he dies.」
    /// ——标记跟着实体走：攻到的随从挂上私有标签 Stolen（34816），标记不因打出、回手消失。
    /// 攻到随从：实体从对方场上离场、归属改成自己（照 Actions/Draw.cs 里换归属的写法），进自己的手牌最右；
    /// 亡语：把还在自己手里的带标记随从移到对手的手牌（归属改回对手）。近似：Notes 里「被它自己的亡语回手的不算」
    /// 那几个例外（死亡领主绍尔方、跳舞的康戈尔）都不在这批卡里，标记一律保留。
    /// </summary>
    internal static class Kologarn
    {
        internal const int DbfId = 100929;
        // 私有标签：被科隆加恩抢过的随从。跟着实体走（打出、回手不掉）。
        internal const GameTag Stolen = (GameTag)34816;

        [LeagueCard("TTN_330", DbfId, Version = "43dba436cbee")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.SELF,
                    // 攻击的「被打目标」不在 AFTER_ATTACK 的事件里（事件只有攻击者），走引擎的 AfterAttackRules：
                    // 注册的任务在攻击结算完之后跑，stack.Number1 是被打目标的实体号（TheLeviathan 同一条路）。
                    SingleTask = AfterAttackRules.Register(DbfId, new CustomTask((game, controller, source, target, stack) => {
                        if (game.IdEntityDic[stack.Number1] is not Minion taken) return;
                        if (taken.Zone != taken.Controller.BoardZone) return;
                        taken[Stolen] = 1;
                        Generic.RemoveFromZone(taken.Controller, taken);
                        taken.Controller = controller;
                        controller.HandZone.Add(taken, -1);
                    }))
                },
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    foreach (Minion taken in controller.HandZone.OfType<Minion>().Where(m => m[Stolen] == 1).ToArray())
                    {
                        taken[Stolen] = 0;
                        Generic.RemoveFromZone(controller, taken);
                        taken.Controller = controller.Opponent;
                        controller.Opponent.HandZone.Add(taken, -1);
                    }
                })
            };
        }
    }
}
