// 水晶海湾（TOY_512）在随从入场时设定身材，待用效果挂在玩家身上。
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class CrystalCove
    {
        [LeagueCard("TOY_512", 103346, Version = "65f45c4be442")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 末次激活会摧毁地标，独立的玩家附魔仍要等本回合的召唤。
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
            card.Power = new Power
            {
                LocationActivation = new LocationActivation
                {
                    Task = new CustomTask((game, controller, source, target, stack) =>
                        Generic.AddEnchantmentBlock(game, source.Card, (IPlayable)source, controller))
                }
            };
            StatGainRules.DeclareEntrySetter(card, (minion, actor) =>
            {
                actor.Remove();
                // 入场前覆盖手牌中的旧数值和临时身材层，避免回合末回滚成旧值。
                minion.Game.OneTurnEffects.RemoveAll(effect => effect.entityId == minion.Id
                    && (effect.effect.Tag == GameTag.ATK || effect.effect.Tag == GameTag.HEALTH));
                new Enchant(Effects.SetAttackHealth(4)).ActivateTo(minion);
            });
        }
    }
}
