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
    /// 食人魔帮王牌（WW_420，dbf 101551）：5 费 5/4 中立史诗随从。卡表文本「突袭。每当本随从攻击时，获得圣盾。（50%的几率改为获得 吸血。）」
    /// 规则出处（Hearthstone Wiki 的 Forgetful 页，2026-12-25 读过原页）：「Though forgetful effects don't always
    /// necessarily redirect the attack.」——卡表带的 FORGETFUL（tag 389）就是这次 50/50：每次攻击宣言后
    /// 50% 圣盾、50% 吸血（二选一，不会都拿）。触发在伤害结算之前发（ATTACK 的官方口径，粗暴的猢狲
    /// VAC_938 同一个点），所以圣盾能吃下对方的反击、吸血把打出去的伤害给英雄回回来。授予走
    /// ApplyEffectTask（变异生命体 GDB_321 的关键字授予同一条路），随机用 game.Random 记 OnRandomHappened。
    /// </summary>
    internal static class OgreGangAce
    {
        [LeagueCard("WW_420", 101551, Version = "5bc4a2690b4e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.ATTACK) {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (source is not Minion me || me.Zone.Type != Zone.PLAY) return;
                    game.OnRandomHappened(true);
                    bool lifesteal = game.Random.Next(2) == 0;
                    new ApplyEffectTask(EntityType.SOURCE, lifesteal
                        ? new Effect(GameTag.LIFESTEAL, EffectOperator.SET, 1)
                        : new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1))
                        .Process(game, controller, source, target, stack);
                })
            } };
        }
    }
}
