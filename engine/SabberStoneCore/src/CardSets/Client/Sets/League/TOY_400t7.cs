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
    /// 埃辛诺斯战刃（TOY_400t7，dbf 102334）：5 费 3/4 武器，初版印刷，希希集初版池之一。
    /// 规则出处（Hearthstone Wiki 的 Warglaives of Azzinoth 页，2026-12-19 下载原页读过）：卡面
    /// 「After attacking a minion, your hero may attack again.」；补丁记录「Patch 17.0.0.44222
    /// (2020-03-26): Added.」（5 费）、「Patch 17.6.0.53261 (2020-07-14): Now costs 6 (Up from 5).」
    /// （这一刀只提费用——耐久还是初版的 4）、「Patch 20.0.0.77662 (2021-03-25): Now costs 5 (Down from 6).」
    /// + 「Now has 3 durability (Down from 4).」——3 攻 4 耐久是初版值，现代印制版 BT_430 是 3/3。
    /// 规则（页面 Notes 原句）：「The effect will persist even if the weapon is destroyed, allowing the hero
    /// to attack an additional time if they still has Attack and the condition was fulfilled.」——打的是随从
    /// 才给这一下；额外的一下是普通攻击（可以打脸）；英雄还有攻击力才攻击得动（引擎的 CanAttack 同一口径）。
    /// 读被打目标走 AGENTS 写明的 AFTER_ATTACK 路径：AfterAttackRules.Register 存下被打目标、步骤在攻击
    /// 结算完之后跑（stack.Number1 是被打目标的实体号），命中随从才给英雄一次额外攻击
    /// （ComplexTask.ExtraAttacksThisTurn(HERO)，TrollCardsGen 同一条路；连着的每次打随从都再给）。
    /// 近似：这一刀随攻击磨损、耐久在这一次正好归零时，武器在结算完之前就被摘走（Hero.ClearWeapon 摘触发），
    /// 这次攻击后的额外攻击给不出来——与上面引的 wiki 句子不符，引擎的清武器路径在轮换范围之外，
    /// 按数量上报（无卡号，本文件近似一节）。
    /// </summary>
    internal static class WarglaivesOfAzzinoth
    {
        internal const int DbfId = 102334;

        [LeagueCard("TOY_400t7", DbfId, Version = "4298f1aed4fe")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = AfterAttackRules.Register(DbfId, new CustomTask(ExtraAttack))
                }
            };
        }

        // 攻击结算完之后跑：被打的是随从，英雄多一次攻击机会。
        private static void ExtraAttack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!game.IdEntityDic.TryGetValue(stack.Number1, out var defender) || !(defender is Minion))
                return;
            ComplexTask.ExtraAttacksThisTurn(EntityType.HERO).Process(game, controller, source, target, stack);
        }
    }
}
