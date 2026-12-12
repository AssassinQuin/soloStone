using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 灭世泰坦萨格拉斯和他的衍生物（引擎文件 Sets/League/TTN_960.cs）：一张一张对数值和该有的行为；
// 泰坦规则本身的场景在 TitanProof。地狱火 TTN_960t5 在引擎自带的定义文件里、没有行为可写，也不在这里登记。
internal static class TTN_960Proof
{
    private const string Id = "TTN_960";

    [GroupProof("card-TTN_960")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "TTN_960t", "TTN_960t2", "TTN_960t3", "TTN_960t4", "TTN_960t4e", "TTN_960t4e2", "TTN_960t6");
        var card = Cards.FromId(Id);
        Check(card.Cost == 9 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 12 && card.Type == CardType.MINION
            && card.Class == CardClass.WARLOCK && card.Rarity == Rarity.LEGENDARY && card[GameTag.CARDRACE] == 15,
            "Sargeras, the Destroyer is a 9 mana 6/12 warlock legendary Demon");
        Check(card.TitanAbilities.SequenceEqual(new[] { "TTN_960t2", "TTN_960t3", "TTN_960t4" }),
            "his three abilities in card order are To the Void!, Inferno!, Legion Invasion!");
        Check(card.Power?.PowerTask != null && card.Power.Trigger == null && card.Power.Aura == null
            && card.Power.Enchant == null && card.Power.DeathrattleTask == null,
            "his only Power is the Battlecry that opens the portal");

        // 扭曲虚空（TTN_960t）：11 费 0/1 术士随从，不可选中，回合结束触发。
        var portal = Cards.FromId("TTN_960t");
        Check(portal.Cost == 11 && portal[GameTag.ATK] == 0 && portal[GameTag.HEALTH] == 1
            && portal.Type == CardType.MINION && portal.Class == CardClass.WARLOCK && portal[GameTag.UNTOUCHABLE] == 1,
            "The Twisting Nether is an 11 mana 0/1 untouchable warlock minion");
        Check(portal.Power?.Trigger != null && portal.Power.Trigger.Type == TriggerType.TURN_END
            && !portal.Power.Trigger.EitherTurn && portal.Power.PowerTask == null,
            "it has the end-of-turn trigger only, on its owner's turn");

        // 三个技能牌：0 费术士法术，各带一个任务，没有别的槽位。
        foreach (string ability in new[] { "TTN_960t2", "TTN_960t3", "TTN_960t4" })
        {
            var spell = Cards.FromId(ability);
            Check(spell.Cost == 0 && spell.Type == CardType.SPELL && spell.Class == CardClass.WARLOCK,
                ability + " is a 0-cost warlock spell");
            Check(spell.Power?.PowerTask != null && spell.Power.Trigger == null && spell.Power.Aura == null
                && spell.Power.Enchant == null && spell.Power.DeathrattleTask == null,
                ability + " carries its task and nothing else");
        }

        // 邪能灌注（TTN_960t4e）：+2 生命和嘲讽。
        var fel = Cards.FromId("TTN_960t4e");
        Check(fel.Type == CardType.ENCHANTMENT && fel.Power?.Enchant != null && fel.Power.Enchant.Effects.Length == 2,
            "Fel Fueled is an enchantment of two effects (+2 Health and Taunt)");

        // 邪能灌注（TTN_960t4e2）：挂在传送门上的那个，空附魔做锚。
        var felPortal = Cards.FromId("TTN_960t4e2");
        Check(felPortal.Type == CardType.ENCHANTMENT && felPortal.Power?.Enchant != null,
            "the portal's Fel Fueled is an enchantment with an anchor");

        // 地狱火（TTN_960t5）：引擎自带，6 费 6/6 恶魔，没有也不需要行为。
        var infernal = Cards.FromId("TTN_960t5");
        Check(infernal != null && infernal.Cost == 6 && infernal[GameTag.ATK] == 6 && infernal[GameTag.HEALTH] == 6
            && infernal.Type == CardType.MINION && infernal[GameTag.CARDRACE] == 15,
            "the Felblaze Infernal is a 6 mana 6/6 Demon from the engine's base file");
        Check(!EffectModules.LeagueVersions.Any(entry => entry.Id == "TTN_960t5"),
            "the Felblaze Infernal needs no league registration of its own");

        // 小鬼（TTN_960t6）：2 费 3/2 恶魔，白板。
        var imp = Cards.FromId("TTN_960t6");
        Check(imp.Cost == 2 && imp[GameTag.ATK] == 3 && imp[GameTag.HEALTH] == 2 && imp.Type == CardType.MINION
            && imp[GameTag.CARDRACE] == 15 && imp.Power == null,
            "the Felblaze Imp is a 2 mana 3/2 Demon with no Power");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
